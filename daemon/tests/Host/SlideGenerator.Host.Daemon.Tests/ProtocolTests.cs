/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Daemon.Tests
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
using SlideGenerator.Application.Documents.Messages;
using SlideGenerator.Application.Generation.Messages;
using SlideGenerator.Application.Settings.Messages;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Domain.Settings;
using SlideGenerator.Domain.Workflows.Control;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using SlideGenerator.Protocol;
using Xunit;

namespace SlideGenerator.Host.Daemon.Tests;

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
	[InlineData("SlideGenerator.Application.Workflows.Messages.PauseWorkflow, SlideGenerator.Application.Workflows")]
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
		PipeName.For("mai thanh/..\\x").Should().Be("SlideGenerator-mai_thanh____x");
		PipeName.Current.Should().StartWith("SlideGenerator-").And.MatchRegex("^[A-Za-z0-9_-]+$");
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
}