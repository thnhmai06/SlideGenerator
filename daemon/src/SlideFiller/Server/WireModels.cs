/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: WireModels.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Settings;
using SlideFiller.Protocol.Contract;
using LogLine = SlideFiller.Application.Logging.Models.LogLine;
using Settings = SlideFiller.Protocol.Contract.Settings;
using SystemLine = SlideFiller.Application.Logging.Models.SystemLine;
using UpdateState = SlideFiller.Protocol.Contract.UpdateState;

namespace SlideFiller.Server;

/// <summary>Gives the data of the daemon its form on the wire.</summary>
internal static class WireModels
{
	/// <summary>The content of each type of log content that is not a problem.</summary>
	private static readonly Dictionary<Type, Func<object, Protocol.Contract.LogContent>> Contents = [];

	static WireModels()
	{
		Add<WorkflowStarted>(c => new WorksheetsContent("Run.Started", c.Jobs));
		Add<WorkflowPaused>(_ => new PlainContent("Run.Paused"));
		Add<WorkflowResumed>(_ => new PlainContent("Run.Resumed"));
		Add<WorkflowStopped>(_ => new PlainContent("Run.Stopped"));
		Add<WorkflowFinished>(c => new SummaryContent("Run.Finished", c.Jobs, c.Warnings, c.Failed));
		Add<NetworkLost>(_ => new PlainContent("Run.NetworkLost"));
		Add<NetworkBack>(_ => new PlainContent("Run.NetworkBack"));
		Add<JobWaiting>(_ => new PlainContent("Worksheet.Waiting"));
		Add<JobStarted>(_ => new PlainContent("Worksheet.Started"));
		Add<JobResumed>(_ => new PlainContent("Worksheet.Resumed"));
		Add<JobPaused>(_ => new PlainContent("Worksheet.Paused"));
		Add<JobStopped>(_ => new PlainContent("Worksheet.Stopped"));
		Add<WorkbookOpened>(_ => new PlainContent("Workbook.Opened"));
		Add<WorksheetRead>(c => new RowsContent("Worksheet.Read", c.Rows));
		Add<WorksheetRowsChanged>(c => new ChangeContent("Worksheet.RowsChanged", c.Before, c.After));
		Add<WorksheetStartedOver>(_ => new PlainContent("Worksheet.StartedOver"));
		Add<WorksheetSlideLinksRemoved>(_ => new PlainContent("Worksheet.SlideLinksRemoved"));
		Add<WorksheetSaved>(c => new SavedContent("Worksheet.Saved", c.Path));
		Add<WorksheetNothingToCreate>(_ => new PlainContent("Worksheet.NothingToCreate"));
		Add<RowTextsFilled>(c => new FilledContent("Row.TextsFilled",
			[.. c.Texts.Select(text => new Protocol.Contract.FilledText(text.Placeholder, text.Column, SkippedOf(text.Skipped)))]));
		Add<RowTextsMissing>(c => new EmptyContent("Row.TextsMissing",
			[.. c.Texts.Select(text => new Protocol.Contract.MissingText(text.Placeholder, SkippedOf(text.Skipped)))]));
		Add<PicturePlaced>(c => new PlacedContent("Picture.Placed", c.Shape, c.Column, CropOf(c.Crop),
			[.. c.Skipped.Select(CropOf)]));
		Add<PictureRecovered>(c => new RecoveredContent("Picture.Recovered", c.Shape,
			[.. c.Causes.Select(ProblemNames.ToWire)]));
		Add<PictureMissing>(c => new MissingContent("Picture.Missing", c.Shape, c.UsedFallback,
			[.. c.Causes.Select(ProblemNames.ToWire)]));
		Add<RowDone>(c => new SlideContent("Row.Done", c.Slide));
	}

	/// <summary>Checks whether a type of log content has a wire form.</summary>
	public static bool Lists(Type content)
	{
		return Contents.ContainsKey(content);
	}

	/// <summary>The wire form of what a log line says: a problem, a listed content or nothing.</summary>
	public static Protocol.Contract.LogContent? Content(object? content)
	{
		return content switch
		{
			SlideFiller.Shared.Problem problem => ProblemNames.ToWire(problem),
			not null when Contents.TryGetValue(content.GetType(), out var convert) => convert(content),
			_ => null
		};
	}

	/// <summary>A line of the log of a run.</summary>
	/// <param name="line">The line.</param>
	/// <param name="run">The run of the log.</param>
	public static Protocol.Contract.LogLine Line(LogLine line, string run)
	{
		var at = line.At.ToDictionary(level => level.Key, level => level.Value);
		var worksheet = at.GetValueOrDefault("worksheet")?.ToString();
		var workbook = at.GetValueOrDefault("workbook")?.ToString();
		return new Protocol.Contract.LogLine(checked((int)line.Number), line.Timestamp, (LineLevel)line.Level,
			new At(run, workbook, worksheet, at.GetValueOrDefault("row") as int?), line.Attempt,
			Content(line.Content), line.Message, line.Error);
	}

	public static Protocol.Contract.SystemLine Line(SystemLine line)
	{
		return new Protocol.Contract.SystemLine(checked((int)line.Number), line.Timestamp, (LineLevel)line.Level,
			line.Message, line.Error);
	}

	public static Settings Of(Setting setting)
	{
		var network = setting.Network;
		var proxy = network.Proxy;
		var retry = network.Retry;
		return new Settings(new PerformanceSettings(setting.Performance.MaxConcurrentWorksheets),
			new NetworkSettings(
				new ProxySettings(proxy.UseProxy, proxy.ProxyAddress, proxy.Domain, proxy.Username, proxy.Password),
				new RetrySettings(retry.MaxRetries, retry.Timeout, retry.MaxRetryDelay), network.MaxDownloadBytes,
				network.MaxBytesPerSecond),
			new PreviewSettings(setting.Preview.FallbackFont), new UpdateSettings(setting.Update.AutoUpdate));
	}

	public static UpdateState Of(Domain.Updates.UpdateState state)
	{
		return new UpdateState(state.Status, state.LastChecked, state.Release, state.Downloaded,
			state.Error is null ? null : ProblemNames.ToWire(state.Error));
	}

	private static IReadOnlyList<Protocol.Contract.SkippedColumn> SkippedOf(
		IReadOnlyList<Application.Generation.Models.SkippedColumn> columns)
	{
		return [.. columns.Select(column => new Protocol.Contract.SkippedColumn(column.Column, column.Error))];
	}

	private static Crop CropOf(RoiOption crop)
	{
		return crop switch
		{
			AnchorOption anchor => new AnchorCrop(new Point(anchor.Ratio.X, anchor.Ratio.Y),
				new Point(anchor.Pivot.X, anchor.Pivot.Y), anchor.Type),
			InterestOption interest => new InterestCrop(interest.Type),
			_ => throw new ArgumentException("Unknown kind of crop.")
		};
	}

	private static void Add<T>(Func<T, Protocol.Contract.LogContent> convert) where T : Application.Logging.Models.LogContent
	{
		Contents.Add(typeof(T), content => convert((T)content));
	}
}
