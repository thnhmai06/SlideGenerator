/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: GenerationStateCodecTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Numerics;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Infrastructure.Generation;
using SlideFiller.Infrastructure.Workflows.Services;
using Xunit;
using System.Text.Json.Nodes;

namespace SlideFiller.Infrastructure.Workflows.Tests.Unit;

/// <summary>
///     The workflow state codec, wired with the converters <c>Infrastructure.Generation</c> registers, stores a whole
///     <see cref="GenerationInput" /> and a <see cref="WorksheetState" /> and reads them back.
/// </summary>
public sealed class GenerationStateCodecTests
{
	private static readonly string FallbackPath = Path.GetFullPath("fallback.png");

	private static IStateCodec CreateCodec()
	{
		var services = new ServiceCollection();
		services.AddGenerationServices();
		services.AddSingleton<IStateCodec, StateCodec>();
		return services.BuildServiceProvider().GetRequiredService<IStateCodec>();
	}

	/// <summary>A generation input with every kind of converted value survives a round trip unchanged.</summary>
	[Fact]
	public void Read_AfterWriteOfGenerationInput_ReturnsTheSameInput()
	{
		var codec = CreateCodec();
		var plan = new PresentationPlan(
			new WorksheetSource(new WorkbookIdentifier(Path.GetFullPath("data.xlsx")),
				new WorksheetIdentifier("Sheet1"),
				new HashSet<ColumnIdentifier> { new("Name") }, new PartitionBlockFilter(1, 3)),
			new PresentationSource(new PresentationIdentifier(Path.GetFullPath("template.pptx")),
				new SlideIdentifier(2)),
			[new TextInstruction(new HashSet<string> { "{{Name}}" }, [new ColumnIdentifier("Name")])],
			[
				new ImageInstruction(
					new HashSet<ShapeIdentifier> { new("Photo") },
					[new ColumnIdentifier("Image")],
					new ImageEditInstruction(
					[
						new AnchorOption { Type = AnchorType.Eyes, Ratio = new Vector2(0.25f, 0.5f) },
						new InterestOption { Type = InterestType.High }
					]),
					FallbackPath)
			],
			Path.GetFullPath("out.pptx"),
			true)
		{
			WorkbookName = "data", Name = "Sheet1"
		};
		var input = new GenerationInput(new GenerationRequest("run", Path.GetFullPath("out"), ResultType.Ppsx, true, true,
				new Recipe([new Mapping([plan.Source], plan.Template, plan.TextInstructions, plan.ImageInstructions)])),
			[plan]);

		var json = codec.Write(input);
		var back = codec.Read<GenerationInput>(json);

		codec.Write(back).Should().Be(json);
		back.Request.Name.Should().Be(input.Request.Name);
		back.Request.PresentationType.Should().Be(ResultType.Ppsx);
		back.Request.FillNotes.Should().BeTrue();
		back.Request.Recipe.Mappings.Should().ContainSingle();
		var output = back.Presentations.Should().ContainSingle().Subject;
		output.PresentationPath.Should().Be(plan.PresentationPath);
		(output.WorkbookName, output.Name).Should().Be(("data", "Sheet1"));
		output.AllowLocalPaths.Should().BeTrue();
		output.Source.RowFilter.Should().Be(new PartitionBlockFilter(1, 3));
		output.Source.UsedColumns.Should().BeEquivalentTo(plan.Source.UsedColumns);
		output.Template.Slide.Index.Should().Be(2);
		output.ImageInstructions.Single().Edit.RoiOptions.Should().HaveCount(2);
		output.ImageInstructions.Single().Edit.RoiOptions[0].Should().BeOfType<AnchorOption>();
		output.ImageInstructions.Single().FallbackImagePath.Should().Be(FallbackPath);
	}

	/// <summary>The <see langword="null" /> lists of a stored input are read as empty ones.</summary>
	[Fact]
	public void Read_InputWithNullLists_ReturnsEmptyLists()
	{
		var codec = CreateCodec();
		var template = new PresentationSource(new PresentationIdentifier(Path.GetFullPath("template.pptx")),
			new SlideIdentifier(1));
		var stored = JsonNode.Parse(codec.Write(new GenerationInput(new GenerationRequest("run",
			Path.GetFullPath("out"), ResultType.Pptx, false, false, new Recipe([new Mapping([], template, [], [])])),
			[])))!;
		var mapping = stored["Request"]!["Recipe"]!["Mappings"]![0]!;
		mapping["Sources"] = mapping["Texts"] = mapping["Images"] = null;

		var read = codec.Read<GenerationInput>(stored.ToJsonString()).Request.Recipe.Mappings.Single();

		read.Sources.Should().BeEmpty();
		read.Texts.Should().BeEmpty();
		read.Images.Should().BeEmpty();
	}

	/// <summary>A slide job state keeps its position and the slide of each warning.</summary>
	[Fact]
	public void Read_AfterWriteOfWorksheetState_ReturnsTheSameState()
	{
		var codec = CreateCodec();

		var back = codec.Read<WorksheetState>(codec.Write(new WorksheetState(10, 18, true, [0, 3, 3], ["Column:Url"])));

		back.Should().BeEquivalentTo(new WorksheetState(10, 18, true, [0, 3, 3], ["Column:Url"]));
	}

	/// <summary>A state with a field of an earlier build is read, and does not claim the file.</summary>
	[Fact]
	public void Read_WorksheetStateOfAnEarlierBuild_LeavesTheFieldOut()
	{
		CreateCodec().Read<WorksheetState>("""{"Saved":9,"Total":32,"Replacing":"AB","Warned":[3],"Missing":[]}""")
			.Should().BeEquivalentTo(new WorksheetState(9, 32, false, [3], []));
	}
}
