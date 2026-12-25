/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: WorksheetFallbackTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Shared;
using Xunit;
using Image = SlideFiller.Domain.Images.Image;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>What the log of a run says, and what counts as a warning, when a source gives way to the next one.</summary>
[Trait("Category", "Integration")]
public sealed class WorksheetFallbackTests : IDisposable
{
	private readonly JobFiles _files = new();

	/// <inheritdoc />
	public void Dispose()
	{
		_files.Dispose();
	}

	#region Pictures

	/// <summary>A row without any picture source is a warning of its own, and says so.</summary>
	[Fact]
	public async Task Run_PictureColumnsBlank_WarnsOncePerRow()
	{
		_files.Cells(["Provider", "Photo", "Old"], ["rec-1", "", ""], ["rec-2", " ", ""]);
		await using var harness = new WorkflowTestHarness();

		var job = await RunAsync(harness, "Photo", "Old");

		job.Warnings.Should().Be(2);
		Contents(harness, LogLevel.Warning).Should().AllBeOfType<PictureMissing>()
			.Which.Should().OnlyContain(content => !content.UsedFallback && content.Causes.Count == 0);
	}

	/// <summary>A column the worksheet does not have is told once, and not again for every row.</summary>
	[Fact]
	public async Task Run_PictureColumnIsNotInTheWorksheet_WarnsOnce()
	{
		_files.Records(3);
		await using var harness = new WorkflowTestHarness();

		var job = await RunAsync(harness, "Photo");

		job.Warnings.Should().Be(1);
		Contents(harness, LogLevel.Warning).Should().ContainSingle().Which.Should().BeOfType<WorksheetProblem.ColumnNotFound>();
	}

	/// <summary>A source that a later column makes good is told without a warning.</summary>
	[Fact]
	public async Task Run_LaterColumnGivesThePicture_IsToldWithoutAWarning()
	{
		_files.Cells(["Provider", "Photo", "Old"], ["rec-1", "abc", Picture()]);
		await using var harness = new WorkflowTestHarness();

		var job = await RunAsync(harness, "Photo", "Old");

		job.Warnings.Should().Be(0);
		Contents(harness, LogLevel.Information).Should().Contain(new PictureProblem.NotAPicture("Photo", "abc"))
			.And.ContainSingle(content => content is PicturePlaced).Which.Should().BeOfType<PicturePlaced>()
			.Which.Column.Should().Be("Old");
	}

	/// <summary>Without a face the next crop is used, and the log names the one that found none.</summary>
	[Fact]
	public async Task Run_NoFace_UsesTheNextCropWithoutAWarning()
	{
		_files.Cells(["Provider", "Photo"], ["rec-1", Picture()]);
		await using var harness = new WorkflowTestHarness(services => services.AddSingleton(Faces()));

		var job = await RunAsync(harness, "Photo");

		job.Warnings.Should().Be(0);
		Contents(harness, LogLevel.Information).OfType<PicturePlaced>().Should().ContainSingle()
			.Which.Skipped.Should().Equal(Face);
	}

	/// <summary>A face detector that does not work leaves the picture to the next crop, with one warning.</summary>
	[Fact]
	public async Task Run_FaceDetectorIsBroken_UsesTheNextCropAndWarns()
	{
		var picture = Picture();
		_files.Cells(["Provider", "Photo"], ["rec-1", picture]);
		var faces = Faces();
		faces.DetectAsync(Arg.Any<Image>()).ThrowsAsyncForAnyArgs(new TypeInitializationException("OpenCv", null));
		await using var harness = new WorkflowTestHarness(services => services.AddSingleton(faces));

		var job = await RunAsync(harness, "Photo");

		job.Warnings.Should().Be(1);
		Contents(harness, LogLevel.Warning).Should().ContainSingle().Which.Should().BeOfType<PictureRecovered>()
			.Which.Causes.Should().Equal(new PictureProblem.ProcessingFailed("Photo", picture));
		Contents(harness, LogLevel.Information).OfType<PicturePlaced>().Should().ContainSingle();
	}

	#endregion

	private static readonly RoiOption Face = new AnchorOption { Type = AnchorType.Face };
	private static readonly RoiOption Middle = new AnchorOption { Type = AnchorType.Image };

	private static IFaceDetector Faces()
	{
		var faces = Substitute.For<IFaceDetector>();
		faces.DetectAsync(Arg.Any<Image>()).ReturnsForAnyArgs([]);
		return faces;
	}

	private string Picture()
	{
		var path = Path.Combine(_files.Root, "photo.png");
		using var image = NetVips.Image.Black(900, 40, 3).Copy(interpretation: NetVips.Enums.Interpretation.Srgb);
		image.WriteToFile(path);
		return path;
	}

	private async Task<WorksheetJob> RunAsync(WorkflowTestHarness harness, params string[] pictures)
	{
		var plan = _files.Plan(images: pictures.Length == 0
			? []
			:
			[
				new ImageInstruction(new HashSet<ShapeIdentifier> { new("Picture 7") },
					[.. pictures.Select(name => new ColumnIdentifier(name))], new ImageEditInstruction([Face, Middle]))
			]);
		var workflow = await harness.StartAsync([plan with { AllowLocalPaths = true }], "fallback");
		await harness.IdleAsync();
		workflow.Status.Should().Be(Status.Complete, harness.ReadLog(workflow.Name));
		return workflow.Worksheets[0];
	}

	private static List<object> Contents(WorkflowTestHarness harness, LogLevel level)
	{
		return [.. harness.Announced("fallback").Where(line => line.Level == level).Select(line => line.Content).OfType<object>()];
	}
}
