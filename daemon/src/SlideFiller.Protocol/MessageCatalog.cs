/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: MessageCatalog.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Documents.Messages;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Settings.Messages;
using SlideFiller.Application.Updates.Messages;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Updates;
using SlideFiller.Domain.Settings;
using SlideFiller.Shared;
using SlideFiller.Domain.Workflows.Control;

namespace SlideFiller.Protocol;

/// <summary>
///     The allow-list of messages that may cross the pipe: an explicit, stable name for every request and event (
///     <c>module.action</c>, camelCase). A name
///     that is not listed is rejected; wire text is never turned into a type any other way.
/// </summary>
public static class MessageCatalog
{
	private static readonly Table Table = new Table()
		.Request<ListWorkflows, IReadOnlyList<WorkflowView>>("workflow.list")
		.Request<PauseWorkflows, IReadOnlyList<Outcome>>("workflow.pause")
		.Request<ResumeWorkflows, IReadOnlyList<Outcome>>("workflow.resume")
		.Request<StopWorkflows, IReadOnlyList<Outcome>>("workflow.stop")
		.Request<DeleteWorkflows, IReadOnlyList<Outcome>>("workflow.delete")
		.Request<ReorderWorkflows, Outcome>("workflow.reorder")
		.Request<PauseJobs, IReadOnlyList<Outcome>>("workflow.job.pause")
		.Request<ResumeJobs, IReadOnlyList<Outcome>>("workflow.job.resume")
		.Request<StopJobs, IReadOnlyList<Outcome>>("workflow.job.stop")
		.Request<DeleteJobs, IReadOnlyList<Outcome>>("workflow.job.delete")
		.Request<ReorderJobs, Outcome>("workflow.job.reorder")
		.Request<PreviewGeneration, IReadOnlyList<PlannedJob>>("generation.preview")
		.Request<StartGeneration, StartResult>("generation.start")
		.Request<GetSettings, Setting>("settings.get")
		.Request<UpdateSettings, Result<Setting>>("settings.update")
		.Request<GetDefaultSettings, Setting>("settings.getDefaults")
		.Request<GetUpdate, UpdateState>("update.get")
		.Request<CheckUpdate, Unit>("update.check")
		.Request<DownloadUpdate, Unit>("update.download")
		.Request<ShutdownDaemon, Unit>("daemon.shutdown")
		.Request<GetDaemonLogs, IReadOnlyList<SystemLine>>("daemon.getLogs")
		.Request<SummarizeWorkbook, WorkbookSummary>("document.summarizeWorkbook")
		.Request<PreviewRows, RowPreview>("document.workbook.previewRows")
		.Request<SummarizePresentation, PresentationSummary>("document.summarizePresentation")
		.Request<RenderSlidePreviews, IReadOnlyList<SlidePreview>>("document.getPreviews")
		.Event<WorkflowAdded>("workflow.added")
		.Event<WorkflowChanged>("workflow.changed")
		.Event<WorkflowDeleted>("workflow.deleted")
		.Event<WorkflowsReordered>("workflow.reordered")
		.Event<WorkflowLogWritten>("workflow.logWritten")
		.Event<JobChanged>("workflow.job.changed")
		.Event<JobDeleted>("workflow.job.deleted")
		.Event<JobsReordered>("workflow.job.reordered")
		.Event<RowProgressed>("generation.rowProgressed")
		.Event<SettingsChanged>("settings.changed")
		.Event<DaemonLogWritten>("daemon.logWritten")
		.Event<UpdateChanged>("update.changed");

	/// <summary>Every listed request and event type.</summary>
	public static IReadOnlyCollection<Type> Types => Table.Names.Keys;

	/// <summary>Finds a request by its wire name.</summary>
	/// <param name="name">The wire name.</param>
	/// <param name="request">The request type and its result type.</param>
	public static bool TryGetRequest(string name, out RequestType request)
	{
		return Table.Requests.TryGetValue(name, out request);
	}

	/// <summary>Finds an event type by its wire name.</summary>
	/// <param name="name">The wire name.</param>
	/// <param name="type">The event type.</param>
	public static bool TryGetEvent(string name, out Type type)
	{
		return Table.Events.TryGetValue(name, out type!);
	}

	/// <summary>The wire name of a listed request or event type, or <see langword="null" />.</summary>
	/// <param name="type">The message type.</param>
	public static string? NameOf(Type type)
	{
		return Table.Names.GetValueOrDefault(type);
	}

	/// <summary>A listed request: its type and the type of its result.</summary>
	/// <param name="Message">The request type.</param>
	/// <param name="Result">The result type.</param>
	public readonly record struct RequestType(Type Message, Type Result);
}

internal sealed class Table
{
	public Dictionary<string, MessageCatalog.RequestType> Requests { get; } = [];

	public Dictionary<string, Type> Events { get; } = [];

	public Dictionary<Type, string> Names { get; } = [];

	public Table Request<TRequest, TResult>(string name) where TRequest : IRequest<TResult>
	{
		Requests.Add(name, new MessageCatalog.RequestType(typeof(TRequest), typeof(TResult)));
		Names.Add(typeof(TRequest), name);
		return this;
	}

	public Table Event<TEvent>(string name) where TEvent : Event
	{
		Events.Add(name, typeof(TEvent));
		Names.Add(typeof(TEvent), name);
		return this;
	}
}