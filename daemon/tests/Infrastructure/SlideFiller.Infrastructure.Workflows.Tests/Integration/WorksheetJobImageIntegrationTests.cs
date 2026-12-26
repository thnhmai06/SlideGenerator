/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: WorksheetJobImageIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideFiller.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using System.IO.Compression;
using FluentAssertions;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Workflows.Control;
using Xunit;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>What a slide shows, and what the client is told, when an image can or cannot be used.</summary>
[Trait("Category", "Integration")]
public sealed class WorksheetJobImageIntegrationTests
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
		workflow.Worksheets[0].Warnings.Should().Be(1);
		harness.ReadLog(workflow.Name).Should().Contain("broken.png");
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
		workflow.Worksheets[0].Warnings.Should().Be(1);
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
			using var picture = NetVips.Image.NewFromBuffer(image);
			((double)picture.Width / picture.Height).Should().BeApproximately(frame.Width / frame.Height, 0.02);
		}
	}

	/// <summary>A shape that shows no picture cannot take one: nothing is fetched for it, and it is told once.</summary>
	[Fact]
	public async Task Run_ShapeCannotTakeAPicture_IsToldAndFetchesNothing()
	{
		await using var harness = new WorkflowTestHarness();
		var broken = Path.Combine(harness.TempRoot, "broken.png");
		await File.WriteAllTextAsync(broken, "not an image", TestContext.Current.CancellationToken);

		var (workflow, _) = await RunAsync(harness, TemplatePath, [], broken, new ShapeIdentifier("TextBox 4"));

		workflow.Worksheets[0].Warnings.Should().Be(1, "the recipe names no picture of the slide");
		harness.ReadLog(workflow.Name).Should().NotContain("broken.png");
	}

	/// <summary>Pictures are prepared for several rows at once, and each slide still gets the one of its own row.</summary>
	[Theory]
	[InlineData(12, 0)]
	[InlineData(12, 5)]
	public async Task Run_PicturesArePreparedAhead_EachSlideGetsThatOfItsRow(int rows, int pauseAfter)
	{
		await using var harness = new WorkflowTestHarness();
		var lines = Enumerable.Range(1, rows).Select(row =>
		{
			var photo = Path.Combine(harness.TempRoot, $"photo{row}.png");
			// The first of each three is much larger, so the ones after it are ready before it.
			var side = row % 3 == 1 ? 2000 : 40;
			using var plain = NetVips.Image.Black(side, side, 3).NewFromImage(row * 20, 0, 0)
				.Cast(NetVips.Enums.BandFormat.Uchar);
			plain.WriteToFile(photo);
			return photo;
		});
		var book = Path.Combine(harness.TempRoot, "photos.csv");
		await File.WriteAllLinesAsync(book, lines.Prepend("Photo"), TestContext.Current.CancellationToken);
		var outputPath = Path.Combine(harness.TempRoot, "output.pptx");
		if (pauseAfter > 0) harness.PauseAfter(pauseAfter);

		var workflow = await harness.StartAsync([
			new PresentationPlan(
				new WorksheetSource(new WorkbookIdentifier(book), new WorksheetIdentifier("photos"), null, null),
				new PresentationSource(new PresentationIdentifier(TemplatePath), new SlideIdentifier(1)), [],
				[
					new ImageInstruction(new HashSet<ShapeIdentifier> { Picture }, [new ColumnIdentifier("Photo")],
						new ImageEditInstruction([new AnchorOption { Type = AnchorType.Image }]), null)
				],
				outputPath) { WorkbookName = "book", Name = "photos", AllowLocalPaths = true }
		]);
		await harness.IdleAsync();
		if (pauseAfter > 0)
		{
			workflow.Status.Should().Be(Status.Paused);
			harness.Runtime.Resume([workflow.Name]);
			await harness.IdleAsync();
		}

		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Name));
		using var output =
			await harness.OpenPresentationReadOnlyAsync(outputPath, TestContext.Current.CancellationToken);
		output.Slides.Select(slide =>
		{
			using var stream = slide.Shapes.Single(shape => shape.Identifier == Picture).OpenImage()!;
			using var image = NetVips.Image.NewFromStream(stream);
			return (int)image.Getpoint(0, 0)[0];
		}).Should().Equal(Enumerable.Range(1, rows).Select(row => row * 20));
	}

	private static void SkipWithoutFixtures()
	{
		if (!File.Exists(PhotoPath))
			Assert.Skip("faces fixtures not downloaded: run the SlideFiller.Image.Tests integration tests first");
	}

	private static async Task<(GenerationRun Workflow, List<(byte[] Image, SizeF Frame)> Pictures)> RunAsync(
		WorkflowTestHarness harness, string template, IReadOnlyList<ColumnIdentifier> columns, string fallback,
		ShapeIdentifier? shape = null)
	{
		var outputPath = Path.Combine(harness.TempRoot, "output.pptx");
		var workflow = await harness.StartAsync([
			new PresentationPlan(
				new WorksheetSource(new WorkbookIdentifier(WorkbookPath), new WorksheetIdentifier("Data"), null,
					new IndexRangeFilter(1, 1)),
				new PresentationSource(new PresentationIdentifier(template), new SlideIdentifier(1)), [],
				[
					new ImageInstruction(new HashSet<ShapeIdentifier> { shape ?? Picture }, columns,
						new ImageEditInstruction([new AnchorOption { Type = AnchorType.Image }]), fallback)
				],
				outputPath) { WorkbookName = "book", Name = "Data" }
		]);
		await harness.IdleAsync();
		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Name));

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