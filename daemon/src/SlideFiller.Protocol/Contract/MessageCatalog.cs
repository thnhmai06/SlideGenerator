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

using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Settings;
using SlideFiller.Domain.Workflows.Control;

namespace SlideFiller.Protocol.Contract;

/// <summary>What a request takes and what it answers.</summary>
public sealed record RequestTypes(Type Request, Type Reply);

/// <summary>Every message of the contract by its wire name.</summary>
public static class MessageCatalog
{
	/// <summary>The requests.</summary>
	public static IReadOnlyDictionary<string, RequestTypes> Requests { get; } = new Dictionary<string, RequestTypes>
	{
		["workflow.list"] = Of<Empty, WorkflowList>(),
		["workflow.pause"] = Of<WorkflowIds, IReadOnlyList<WorkflowOutcome>>(),
		["workflow.resume"] = Of<WorkflowIds, IReadOnlyList<WorkflowOutcome>>(),
		["workflow.stop"] = Of<WorkflowIds, IReadOnlyList<WorkflowOutcome>>(),
		["workflow.delete"] = Of<WorkflowIds, IReadOnlyList<WorkflowOutcome>>(),
		["workflow.reorder"] = Of<WorkflowMove, Outcome>(),
		["workflow.job.pause"] = Of<JobRefs, IReadOnlyList<JobOutcome>>(),
		["workflow.job.resume"] = Of<JobRefs, IReadOnlyList<JobOutcome>>(),
		["workflow.job.stop"] = Of<JobRefs, IReadOnlyList<JobOutcome>>(),
		["workflow.job.delete"] = Of<JobRefs, IReadOnlyList<JobOutcome>>(),
		["workflow.job.reorder"] = Of<JobMove, Outcome>(),
		["generation.compile"] = Of<GenerationRequest, IReadOnlyList<CompiledJob>>(),
		["generation.run"] = Of<GenerationRequest, RunStarted>(),
		["document.workbook.summarize"] = Of<WorkbookFile, WorkbookSummary>(),
		["document.workbook.previewRows"] = Of<RowsQuery, RowPreview>(),
		["document.presentation.summarize"] = Of<PresentationPath, PresentationSummary>(),
		["document.presentation.previewSlides"] = Of<SlidesQuery, IReadOnlyList<SlidePreview>>(),
		["settings.get"] = Of<Empty, SettingsSnapshot>(),
		["settings.getDefaults"] = Of<Empty, Settings>(),
		["settings.update"] = Of<SettingPatch, Empty>(),
		["update.get"] = Of<Empty, UpdateSnapshot>(),
		["update.check"] = Of<Empty, Empty>(),
		["update.download"] = Of<Empty, Empty>(),
		["daemon.getInfo"] = Of<Empty, DaemonInfo>(),
		["daemon.shutdown"] = Of<Empty, Empty>()
	};

	/// <summary>The events.</summary>
	public static IReadOnlyDictionary<string, Type> Events { get; } = new Dictionary<string, Type>
	{
		["workflow.added"] = typeof(WorkflowAdded),
		["workflow.changed"] = typeof(WorkflowChanged),
		["workflow.deleted"] = typeof(WorkflowDeleted),
		["workflow.reordered"] = typeof(WorkflowsReordered),
		["workflow.logWritten"] = typeof(WorkflowLogWritten),
		["workflow.workbook.changed"] = typeof(WorkbookChanged),
		["workflow.workbook.deleted"] = typeof(WorkbookDeleted),
		["workflow.job.changed"] = typeof(JobChanged),
		["workflow.job.deleted"] = typeof(JobDeleted),
		["workflow.job.reordered"] = typeof(JobsReordered),
		["workflow.slide.progressed"] = typeof(SlideProgressed),
		["settings.changed"] = typeof(SettingsChanged),
		["update.changed"] = typeof(UpdateChanged),
		["daemon.logWritten"] = typeof(DaemonLogWritten)
	};

	private static RequestTypes Of<TRequest, TReply>()
	{
		return new RequestTypes(typeof(TRequest), typeof(TReply));
	}
}
