/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Host.Daemon.Tests
 * File: ProtocolTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using Mediator;
using SlideFiller.Application.Documents.Messages;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Settings.Messages;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Settings;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Domain.Workflows.Jobs;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Protocol;
using Xunit;

namespace SlideFiller.Host.Daemon.Tests;

/// <summary>Tests of the message catalog, the pipe name and the JSON options.</summary>
public sealed class ProtocolTests
{
	private static readonly Assembly[] MessageAssemblies =
	[
		typeof(PauseWorkflow).Assembly, typeof(StartGeneration).Assembly, typeof(GetSettings).Assembly,
		typeof(SummarizeWorkbook).Assembly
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
		MessageCatalog.TryGetRequest("PauseWorkflow", out var request).Should().BeTrue();
		request.Message.Should().Be<PauseWorkflow>();
		request.Result.Should().Be<ControlOutcome>();
		MessageCatalog.TryGetEvent("WorkflowAdded", out var type).Should().BeTrue();
		type.Should().Be<WorkflowAdded>();
		MessageCatalog.NameOf(typeof(JobProgressed)).Should().Be("JobProgressed");
	}

	/// <summary>A type name is not a way in: only listed short names resolve.</summary>
	[Theory]
	[InlineData("System.IO.File")]
	[InlineData("SlideFiller.Application.Workflows.Messages.PauseWorkflow, SlideFiller.Application.Workflows")]
	[InlineData("pauseworkflow")]
	[InlineData("")]
	public void Catalog_UnlistedName_IsNotFound(string name)
	{
		MessageCatalog.TryGetRequest(name, out _).Should().BeFalse();
		MessageCatalog.TryGetEvent(name, out _).Should().BeFalse();
	}

	/// <summary>The pipe name keeps only safe characters of the user name.</summary>
	[Fact]
	public void PipeName_UserWithOddCharacters_IsSanitized()
	{
		PipeName.For("mai thanh/..\\x").Should().Be("SlideFiller-mai_thanh____x");
		PipeName.Current.Should().StartWith("SlideFiller-").And.MatchRegex("^[A-Za-z0-9_-]+$");
	}

	/// <summary>Events and settings survive the protocol JSON, enums as strings.</summary>
	[Fact]
	public void ProtocolJson_EventAndSetting_RoundTrip()
	{
		var changed = new WorkflowStatusChanged(WorkflowId.New(), WorkflowStatus.Paused);
		var json = JsonSerializer.Serialize(changed, ProtocolJson.Options);
		json.Should().Contain("\"Paused\"");
		JsonSerializer.Deserialize<WorkflowStatusChanged>(json, ProtocolJson.Options).Should().Be(changed);

		var job = new JobStatusChanged(WorkflowId.New(), 3, JobStatus.Running);
		JsonSerializer.Deserialize<JobStatusChanged>(JsonSerializer.Serialize(job, ProtocolJson.Options),
			ProtocolJson.Options).Should().Be(job);

		var setting = new Setting();
		JsonSerializer.Deserialize<Setting>(JsonSerializer.Serialize(setting, ProtocolJson.Options),
			ProtocolJson.Options).Should().BeEquivalentTo(setting);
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
		var job = new PlannedJob("/out/a.pptx", new WorkbookIdentifier("/in/a.xlsx"), new WorksheetIdentifier("Sheet1"),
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
}
