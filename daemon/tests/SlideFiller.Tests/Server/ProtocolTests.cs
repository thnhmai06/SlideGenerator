/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Tests
 * File: ProtocolTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using FluentAssertions;
using Mediator;
using SlideFiller.Shared;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Documents.Messages;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Settings.Messages;
using SlideFiller.Application.Updates.Messages;
using SlideFiller.Domain.Updates;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Settings;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Protocol;
using Xunit;

namespace SlideFiller.Tests.Server;

/// <summary>Tests of the message catalog, the pipe name and the JSON options.</summary>
public sealed class ProtocolTests
{
	private static readonly Assembly[] MessageAssemblies =
	[
		typeof(PauseWorkflows).Assembly, typeof(StartGeneration).Assembly, typeof(GetSettings).Assembly,
		typeof(SummarizeWorkbook).Assembly, typeof(MessageCatalog).Assembly, typeof(GetUpdate).Assembly
	];

	/// <summary>Every request and event type of the Application modules is in the catalog.</summary>
	[Fact]
	public void Catalog_AllMessageTypes_AreListed()
	{
		var messages = MessageAssemblies.SelectMany(a => a.GetExportedTypes())
			.Where(t => t is { IsAbstract: false, IsInterface: false } && (typeof(Event).IsAssignableFrom(t) ||
			                                                               t.GetInterfaces().Any(i =>
				                                                               i.IsGenericType &&
				                                                               i.GetGenericTypeDefinition() ==
				                                                               typeof(IRequest<>))))
			.ToList();

		messages.Should().NotBeEmpty();
		messages.Where(t => MessageCatalog.NameOf(t) is null).Should().BeEmpty();
		MessageCatalog.Types.Should().BeEquivalentTo(messages);
	}

	/// <summary>A listed name finds its type again.</summary>
	[Fact]
	public void Catalog_ListedName_ResolvesToItsType()
	{
		MessageCatalog.TryGetRequest("workflow.pause", out var request).Should().BeTrue();
		request.Message.Should().Be<PauseWorkflows>();
		request.Result.Should().Be<IReadOnlyList<Outcome>>();
		MessageCatalog.TryGetEvent("workflow.added", out var type).Should().BeTrue();
		type.Should().Be<WorkflowAdded>();
		MessageCatalog.NameOf(typeof(JobChanged)).Should().Be("workflow.job.changed");
	}

	/// <summary>A type name is not a way in: only the listed wire names resolve, spelled exactly.</summary>
	[Theory]
	[InlineData("System.IO.File")]
	[InlineData("SlideFiller.Application.Workflows.Messages.PauseWorkflows, SlideFiller.Application.Workflows")]
	[InlineData("PauseWorkflows")]
	[InlineData("WORKFLOW.PAUSE")]
	[InlineData("")]
	public void Catalog_UnlistedName_IsNotFound(string name)
	{
		MessageCatalog.TryGetRequest(name, out _).Should().BeFalse();
		MessageCatalog.TryGetEvent(name, out _).Should().BeFalse();
	}

	/// <summary>The pipe name is a fixed-length hash of the user name, so names that differ never collide.</summary>
	[Fact]
	public void PipeName_UserName_IsHashed()
	{
		PipeName.For("mai").Should().Be("SlideFiller-" + Convert.ToHexStringLower(SHA256.HashData("mai"u8))[..16]);
		PipeName.For("mai thanh/..\\x").Should().MatchRegex("^SlideFiller-[0-9a-f]{16}$");
		PipeName.For("a b").Should().NotBe(PipeName.For("a_b"));
		PipeName.Current.Should().MatchRegex("^SlideFiller-[0-9a-f]{16}$");
	}

	/// <summary>Events and settings survive the protocol JSON, enums as strings.</summary>
	[Fact]
	public void ProtocolJson_EventAndSetting_RoundTrip()
	{
		var changed = new JobChanged(WorkflowId.New(), new JobView(JobId.New(), "test.job", Status.Failed, null, null, 1,
			0, new PictureProblem.LinkUnreachable("Photo", "https://example.com/a.png", 404), 1, 2));
		var json = JsonSerializer.Serialize(changed, ProtocolJson.Options);
		json.Should().Contain("\"Failed\"").And.Contain("\"type\":\"Picture.LinkUnreachable\"");
		JsonSerializer.Deserialize<JobChanged>(json, ProtocolJson.Options).Should().Be(changed);

		var setting = new Setting();
		JsonSerializer.Deserialize<Setting>(JsonSerializer.Serialize(setting, ProtocolJson.Options),
			ProtocolJson.Options).Should().BeEquivalentTo(setting);
	}

	/// <summary>A failed update keeps the type of its problem through the protocol JSON.</summary>
	[Fact]
	public void ProtocolJson_FailedUpdate_RoundTrips()
	{
		var state = new UpdateState(UpdateStatus.Failed, Error: new UpdateProblem.DownloadFailed("disk full"));

		var json = JsonSerializer.Serialize(state, ProtocolJson.Options);

		json.Should().Contain("\"Update.DownloadFailed\"");
		JsonSerializer.Deserialize<UpdateState>(json, ProtocolJson.Options).Should().Be(state);
	}

	/// <summary>A started generation keeps its case and its workflow id through the protocol JSON.</summary>
	[Fact]
	public void ProtocolJson_StartedResult_RoundTripsAsStarted()
	{
		StartResult started = new StartResult.Started(WorkflowId.New());

		var json = JsonSerializer.Serialize(started, ProtocolJson.Options);

		json.Should().Contain("\"Started\"");
		JsonSerializer.Deserialize<StartResult>(json, ProtocolJson.Options).Should().Be(started);
	}

	/// <summary>A blocked generation keeps its case and its plan through the protocol JSON.</summary>
	[Fact]
	public void ProtocolJson_BlockedResult_RoundTripsAsBlocked()
	{
		var job = new PlannedJob("/out/a.pptx", new WorkbookIdentifier(Path.GetFullPath("/in/a.xlsx")),
			new WorksheetIdentifier("Sheet1"),
			ConflictKind.ConflictsWithActiveRequest, JobProblem.WorkbookNotFound);
		StartResult blocked = new StartResult.Blocked([job]);

		var json = JsonSerializer.Serialize(blocked, ProtocolJson.Options);

		json.Should().Contain("\"Blocked\"");
		var back = JsonSerializer.Deserialize<StartResult>(json, ProtocolJson.Options);
		back.Should().BeOfType<StartResult.Blocked>().Which.Jobs.Should().BeEquivalentTo([job]);
	}

	/// <summary>A result naming a case that does not exist is refused.</summary>
	[Fact]
	public void ProtocolJson_UnknownResultCase_Throws()
	{
		var act = () => JsonSerializer.Deserialize<StartResult>("{\"type\":\"Other\"}", ProtocolJson.Options);

		act.Should().Throw<JsonException>();
	}

	/// <summary>The complete list of wire names; a rename or an addition must change this list on purpose.</summary>
	[Fact]
	public void Catalog_WireNames_AreExactlyThePublishedList()
	{
		string[] expected =
		[
			"daemon.getLogs", "daemon.logWritten", "daemon.shutdown", "document.getPreviews",
			"document.summarizePresentation", "document.summarizeWorkbook", "document.workbook.previewRows",
			"generation.preview", "generation.rowProgressed", "generation.start",
			"settings.changed", "settings.get", "settings.getDefaults", "settings.update",
			"update.changed", "update.check", "update.download", "update.get",
			"workflow.added", "workflow.changed", "workflow.delete", "workflow.deleted", "workflow.job.changed",
			"workflow.job.delete", "workflow.job.deleted", "workflow.job.pause", "workflow.job.reorder",
			"workflow.job.reordered", "workflow.job.resume", "workflow.job.stop", "workflow.list",
			"workflow.logWritten", "workflow.pause", "workflow.reorder", "workflow.reordered", "workflow.resume",
			"workflow.stop"
		];

		MessageCatalog.Types.Select(t => MessageCatalog.NameOf(t)!).Order(StringComparer.Ordinal)
			.Should().Equal(expected);
	}

	/// <summary>Property names go out in camelCase, enum values stay PascalCase, and a recipe survives the trip.</summary>
	[Fact]
	public void ProtocolJson_RecipeWithFilterAndRoi_UsesCamelCaseAndRoundTrips()
	{
		var image = new ImageInstruction(new HashSet<ShapeIdentifier> { new("Photo") },
			[new ColumnIdentifier("Link")],
			new ImageEditInstruction([new AnchorOption { Type = AnchorType.Image }, new InterestOption()]),
			Path.GetFullPath("fallback.png"));
		var source = new WorksheetSource(new WorkbookIdentifier(Path.GetFullPath("/in/a.xlsx")),
			new WorksheetIdentifier("Sheet1"),
			RowFilter: new IndexRangeFilter(2, 5));
		var mapping = new Mapping([source], new PresentationSource(
				new PresentationIdentifier(Path.GetFullPath("/in/t.pptx")),
				new SlideIdentifier(1)),
			[new TextInstruction(new HashSet<string> { "Name" }, [new ColumnIdentifier("Name")])],
			[image]);
		var input = new Recipe([mapping]);

		var json = JsonSerializer.Serialize(input, ProtocolJson.Options);

		json.Should().Contain("\"mappings\"").And.Contain("\"rowFilter\"").And.Contain("\"roiOptions\"")
			.And.Contain("\"fallbackImagePath\"").And.Contain("\"anchorType\":\"Image\"")
			.And.Contain("\"mode\":\"IndexRange\"").And.Contain("\"usedColumns\"");
		json.Should().NotContain("\"Mappings\"").And.NotContain("\"RoiOptions\"").And.NotContain("\"Path\"");
		JsonSerializer.Deserialize<Recipe>(json, ProtocolJson.Options).Should().BeEquivalentTo(input);
	}

	/// <summary>A recipe from a client with null or missing lists arrives with empty lists.</summary>
	[Fact]
	public void ProtocolJson_RecipeWithNullLists_ReadsEmptyLists()
	{
		var recipe = JsonSerializer.Deserialize<Recipe>("""{"mappings":[{"sources":null,"texts":[null]}]}""",
			ProtocolJson.Options)!;

		var mapping = recipe.Mappings.Should().ContainSingle().Subject;
		mapping.Sources.Should().BeEmpty();
		mapping.Texts.Should().BeEmpty();
		mapping.Images.Should().BeEmpty();
		JsonSerializer.Deserialize<Recipe>("{}", ProtocolJson.Options)!.Mappings.Should().BeEmpty();
	}
}
