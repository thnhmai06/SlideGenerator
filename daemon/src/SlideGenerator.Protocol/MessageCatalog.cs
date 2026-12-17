/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Protocol
 * File: MessageCatalog.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideGenerator.Application.Documents.Messages;
using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Application.Generation.Messages;
using SlideGenerator.Application.Generation.Models;
using SlideGenerator.Application.Settings.Messages;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Models;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Domain.Settings;
using SlideGenerator.Domain.Workflows.Control;

namespace SlideGenerator.Protocol;

/// <summary>
///     The allow-list of messages that may cross the pipe: a short, stable name for every request and event. A name
///     that is not listed is rejected; wire text is never turned into a type any other way.
/// </summary>
public static class MessageCatalog
{
	private static readonly Table Table = new Table()
		.Request<PauseWorkflow, ControlOutcome>()
		.Request<ResumeWorkflow, ControlOutcome>()
		.Request<StopWorkflow, ControlOutcome>()
		.Request<PauseJob, ControlOutcome>()
		.Request<ResumeJob, ControlOutcome>()
		.Request<StopJob, ControlOutcome>()
		.Request<PauseAll, int>()
		.Request<StopAll, int>()
		.Request<DeleteWorkflow, bool>()
		.Request<DeleteFinished, int>()
		.Request<ListWorkflows, IReadOnlyList<WorkflowView>>()
		.Request<GetWorkflow, WorkflowDetail?>()
		.Request<PreviewGeneration, IReadOnlyList<PlannedJob>>()
		.Request<StartGeneration, StartResult>()
		.Request<ListRecipes, IReadOnlyList<RecipeInfo>>()
		.Request<GetRecipe, RecipeEntry?>()
		.Request<AddRecipe, RecipeInfo>()
		.Request<UpdateRecipe, RecipeInfo>()
		.Request<DeleteRecipe, bool>()
		.Request<ExportRecipe, Unit>()
		.Request<ImportRecipe, RecipeInfo>()
		.Request<GetSettings, Setting>()
		.Request<UpdateSettings, Unit>()
		.Request<ResetSettings, Setting>()
		.Request<SummarizeWorkbook, WorkbookSummary>()
		.Request<SummarizePresentation, PresentationSummary>()
		.Request<RenderSlidePreviews, IReadOnlyList<SlidePreview>>()
		.Event<WorkflowAdded>()
		.Event<WorkflowStatusChanged>()
		.Event<WorkflowDeleted>()
		.Event<JobStatusChanged>()
		.Event<JobProgressed>()
		.Event<RowProgressed>()
		.Event<RecipeChanged>()
		.Event<RecipeDeleted>()
		.Event<SettingsChanged>();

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

	public Table Request<TRequest, TResult>() where TRequest : IRequest<TResult>
	{
		Requests.Add(typeof(TRequest).Name, new MessageCatalog.RequestType(typeof(TRequest), typeof(TResult)));
		Names.Add(typeof(TRequest), typeof(TRequest).Name);
		return this;
	}

	public Table Event<TEvent>() where TEvent : Event
	{
		Events.Add(typeof(TEvent).Name, typeof(TEvent));
		Names.Add(typeof(TEvent), typeof(TEvent).Name);
		return this;
	}
}