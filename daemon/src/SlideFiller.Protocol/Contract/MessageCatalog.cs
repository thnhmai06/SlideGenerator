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
		["run.list"] = Of<Empty, RunList>(),
		["run.pause"] = Of<RunIds, IReadOnlyList<RunOutcome>>(),
		["run.resume"] = Of<RunIds, IReadOnlyList<RunOutcome>>(),
		["run.stop"] = Of<RunIds, IReadOnlyList<RunOutcome>>(),
		["run.delete"] = Of<RunIds, IReadOnlyList<RunOutcome>>(),
		["run.reorder"] = Of<RunMove, Outcome>(),
		["run.worksheet.pause"] = Of<WorksheetRefs, IReadOnlyList<WorksheetOutcome>>(),
		["run.worksheet.resume"] = Of<WorksheetRefs, IReadOnlyList<WorksheetOutcome>>(),
		["run.worksheet.stop"] = Of<WorksheetRefs, IReadOnlyList<WorksheetOutcome>>(),
		["run.worksheet.delete"] = Of<WorksheetRefs, IReadOnlyList<WorksheetOutcome>>(),
		["run.worksheet.reorder"] = Of<WorksheetMove, Outcome>(),
		["generation.compile"] = Of<GenerationRequest, IReadOnlyList<CompiledWorksheet>>(),
		["generation.run"] = Of<GenerationRequest, RunStarted>(),
		["document.workbook.summarize"] = Of<WorkbookFile, WorkbookSummary>(),
		["document.workbook.previewRows"] = Of<RowsQuery, RowPreview>(),
		["document.template.summarize"] = Of<TemplatePath, PresentationSummary>(),
		["document.template.previewSlides"] = Of<SlidesQuery, IReadOnlyList<SlidePreview>>(),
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
		["run.added"] = typeof(RunAdded),
		["run.changed"] = typeof(RunChanged),
		["run.deleted"] = typeof(RunDeleted),
		["run.reordered"] = typeof(RunsReordered),
		["run.logged"] = typeof(RunLogged),
		["run.workbook.changed"] = typeof(WorkbookChanged),
		["run.workbook.deleted"] = typeof(WorkbookDeleted),
		["run.worksheet.changed"] = typeof(WorksheetChanged),
		["run.worksheet.deleted"] = typeof(WorksheetDeleted),
		["run.worksheet.reordered"] = typeof(WorksheetsReordered),
		["run.row.progressed"] = typeof(RowProgressed),
		["settings.changed"] = typeof(SettingsChanged),
		["update.changed"] = typeof(UpdateChanged),
		["daemon.logged"] = typeof(DaemonLogged)
	};

	private static RequestTypes Of<TRequest, TReply>()
	{
		return new RequestTypes(typeof(TRequest), typeof(TReply));
	}
}
