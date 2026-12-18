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
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Settings;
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
		.Request<PauseWorkflow, ControlOutcome>("workflow.pause")
		.Request<ResumeWorkflow, ControlOutcome>("workflow.resume")
		.Request<StopWorkflow, ControlOutcome>("workflow.stop")
		.Request<PauseJob, ControlOutcome>("job.pause")
		.Request<ResumeJob, ControlOutcome>("job.resume")
		.Request<StopJob, ControlOutcome>("job.stop")
		.Request<PauseAll, int>("workflow.pauseAll")
		.Request<StopAll, int>("workflow.stopAll")
		.Request<DeleteWorkflow, bool>("workflow.delete")
		.Request<DeleteFinished, int>("workflow.deleteFinished")
		.Request<ListWorkflows, IReadOnlyList<WorkflowView>>("workflow.list")
		.Request<GetWorkflow, WorkflowView?>("workflow.get")
		.Request<GetWorkflowLogs, IReadOnlyList<LogEntry>?>("workflow.getLogs")
		.Request<PreviewGeneration, IReadOnlyList<PlannedJob>>("generation.preview")
		.Request<StartGeneration, StartResult>("generation.start")
		.Request<ListRecipes, IReadOnlyList<RecipeInfo>>("recipe.list")
		.Request<GetRecipe, RecipeEntry?>("recipe.get")
		.Request<AddRecipe, RecipeInfo>("recipe.add")
		.Request<UpdateRecipe, RecipeInfo>("recipe.update")
		.Request<DeleteRecipe, bool>("recipe.delete")
		.Request<ExportRecipe, Unit>("recipe.export")
		.Request<ImportRecipe, RecipeInfo>("recipe.import")
		.Request<GetSettings, Setting>("settings.get")
		.Request<UpdateSettings, Unit>("settings.update")
		.Request<ResetSettings, Setting>("settings.reset")
		.Request<ShutdownDaemon, Unit>("daemon.shutdown")
		.Request<GetDaemonLogs, IReadOnlyList<LogEntry>>("daemon.getLogs")
		.Request<SummarizeWorkbook, WorkbookSummary>("document.summarizeWorkbook")
		.Request<SummarizePresentation, PresentationSummary>("document.summarizePresentation")
		.Request<RenderSlidePreviews, IReadOnlyList<SlidePreview>>("document.getPreviews")
		.Event<WorkflowAdded>("workflow.added")
		.Event<WorkflowStatusChanged>("workflow.statusChanged")
		.Event<WorkflowDeleted>("workflow.deleted")
		.Event<WorkflowLogWritten>("workflow.logWritten")
		.Event<JobStatusChanged>("job.statusChanged")
		.Event<JobProgressed>("job.progressed")
		.Event<RowProgressed>("generation.rowProgressed")
		.Event<RecipeChanged>("recipe.changed")
		.Event<RecipeDeleted>("recipe.deleted")
		.Event<SettingsChanged>("settings.changed")
		.Event<DaemonLogWritten>("daemon.logWritten");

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