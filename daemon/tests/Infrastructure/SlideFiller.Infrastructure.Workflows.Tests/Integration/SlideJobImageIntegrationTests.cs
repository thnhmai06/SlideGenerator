/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: SlideJobImageIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Buffers.Binary;
using System.Drawing;
using System.IO.Compression;
using FluentAssertions;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Workflows;
using Xunit;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>What a slide shows, and what the client is told, when an image can or cannot be used.</summary>
[Trait("Category", "Integration")]
public sealed class SlideJobImageIntegrationTests
{
	private static readonly ShapeIdentifier Picture = new("Picture 7");

	private static readonly string WorkbookPath = Path.GetFullPath(Path.Combine("fixtures", "data", "Data.xlsx"));
	private static readonly string TemplatePath = Path.GetFullPath(Path.Combine("fixtures", "data", "Template.pptx"));

	private static readonly string PhotoPath =
		Path.GetFullPath(Path.Combine("fixtures", "faces", "single", "f_0.jpg"));

	/// <summary>Without a usable image the template's picture stays, the job completes, and the row says why.</summary>
	[Fact]
	public async Task Run_FallbackIsNotAnImage_KeepsTemplatePictureAndWarns()
	{
		SkipWithoutFixtures();
		await using var harness = new WorkflowTestHarness();
		var broken = Path.Combine(harness.TempRoot, "broken.png");
		await File.WriteAllTextAsync(broken, "not an image", TestContext.Current.CancellationToken);

		var (workflow, pictures) = await RunAsync(harness, TemplatePath, [], broken);

		using var template =
			await harness.OpenPresentationReadOnlyAsync(TemplatePath, TestContext.Current.CancellationToken);
		pictures.Should().ContainSingle().Which.Image.Should().Equal(ReadPictures(template).Single().Image);
		workflow.Slides[0].Warnings.Should().Be(1);
		harness.ReadLog(workflow.Id).Should().Contain("broken.png");
	}

	/// <summary>A cell that holds no image gives way to the fallback, and the row needs no warning.</summary>
	[Fact]
	public async Task Run_CellIsNotAnImage_UsesFallback()
	{
		SkipWithoutFixtures();
		await using var harness = new WorkflowTestHarness();

		var (workflow, pictures) = await RunAsync(harness, TemplatePath, [new ColumnIdentifier("Provider")], PhotoPath);

		using var template =
			await harness.OpenPresentationReadOnlyAsync(TemplatePath, TestContext.Current.CancellationToken);
		pictures.Should().ContainSingle().Which.Image.Should().NotEqual(ReadPictures(template).Single().Image);
		// The cell was not blank, so the fallback taking its place is still told.
		workflow.Slides[0].Warnings.Should().Be(1);
	}

	/// <summary>Every shape with the instruction's name gets the image, in the proportions of its own frame.</summary>
	[Fact]
	public async Task Run_ShapesShareAName_EachGetsTheImageInItsOwnProportions()
	{
		SkipWithoutFixtures();
		await using var harness = new WorkflowTestHarness();
		var template = Path.Combine(harness.TempRoot, "twins.pptx");
		File.Copy(TemplatePath, template);
		await using (var archive = await ZipFile.OpenAsync(template, ZipArchiveMode.Update,
			             TestContext.Current.CancellationToken))
		{
			var entry = archive.GetEntry("ppt/slides/slide1.xml")!;
			string xml;
			using (var reader = new StreamReader(await entry.OpenAsync(TestContext.Current.CancellationToken)))
			{
				xml = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
			}

			entry.Delete();
			await using var writer = new StreamWriter(await archive.CreateEntry("ppt/slides/slide1.xml").OpenAsync(TestContext.Current.CancellationToken));
			await writer.WriteAsync(xml.Replace("name=\"Rectangle 3\"", "name=\"Picture 7\""));
		}

		var (_, pictures) = await RunAsync(harness, template, [], PhotoPath);

		pictures.Should().HaveCount(2);
		foreach (var (image, frame) in pictures)
		{
			// A PNG holds its width and height, big-endian, at bytes 16 and 20.
			var width = BinaryPrimitives.ReadInt32BigEndian(image.AsSpan(16));
			var height = BinaryPrimitives.ReadInt32BigEndian(image.AsSpan(20));
			((double)width / height).Should().BeApproximately(frame.Width / frame.Height, 0.02);
		}
	}

	/// <summary>A shape that shows no picture cannot take one, so nothing is fetched for it and nothing is told.</summary>
	[Fact]
	public async Task Run_ShapeCannotTakeAPicture_TellsNothing()
	{
		await using var harness = new WorkflowTestHarness();
		var broken = Path.Combine(harness.TempRoot, "broken.png");
		await File.WriteAllTextAsync(broken, "not an image", TestContext.Current.CancellationToken);

		var (workflow, _) = await RunAsync(harness, TemplatePath, [], broken, new ShapeIdentifier("TextBox 4"));

		workflow.Slides[0].Warnings.Should().Be(0);
		harness.ReadLog(workflow.Id).Should().NotContain("broken.png");
	}

	private static void SkipWithoutFixtures()
	{
		if (!File.Exists(PhotoPath))
			Assert.Skip("faces fixtures not downloaded: run the SlideFiller.Image.Tests integration tests first");
	}

	private static async Task<(GenerationWorkflow Workflow, List<(byte[] Image, SizeF Frame)> Pictures)> RunAsync(
		WorkflowTestHarness harness, string template, IReadOnlyList<ColumnIdentifier> columns, string fallback,
		ShapeIdentifier? shape = null)
	{
		var outputPath = Path.Combine(harness.TempRoot, "output.pptx");
		var workflow = await harness.StartAsync([
			new OutputPlan(
				new WorksheetSource(new WorkbookIdentifier(WorkbookPath), new WorksheetIdentifier("Data"), null,
					new IndexRangeFilter(1, 1)),
				new PresentationSource(new PresentationIdentifier(template), new SlideIdentifier(1)), [],
				[
					new ImageInstruction(new HashSet<ShapeIdentifier> { shape ?? Picture }, columns,
						new ImageEditInstruction([new AnchorOption { Type = AnchorType.Image }]), fallback)
				],
				outputPath)
		]);
		await harness.IdleAsync();
		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Id));

		using var output =
			await harness.OpenPresentationReadOnlyAsync(outputPath, TestContext.Current.CancellationToken);
		return (workflow, ReadPictures(output));
	}

	private static List<(byte[] Image, SizeF Frame)> ReadPictures(ReadOnlyPresentation presentation)
	{
		var pictures = new List<(byte[], SizeF)>();
		foreach (var shape in presentation.Slides.First().Shapes.Where(s => s.Identifier == Picture))
		{
			using var buffer = new MemoryStream();
			using var image = shape.OpenImage()!;
			image.CopyTo(buffer);
			pictures.Add((buffer.ToArray(), shape.Bounds.Size));
		}

		return pictures;
	}
}