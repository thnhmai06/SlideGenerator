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
using SlideFiller.Application.Logging.Models;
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
		Add<WorkflowStarted>(c => new FilesContent("Workflow.Started", c.Jobs));
		Add<WorkflowPaused>(_ => new PlainContent("Workflow.Paused"));
		Add<WorkflowResumed>(_ => new PlainContent("Workflow.Resumed"));
		Add<WorkflowStopped>(_ => new PlainContent("Workflow.Stopped"));
		Add<WorkflowFinished>(c => new SummaryContent("Workflow.Finished", c.Jobs, c.Warnings, c.Failed));
		Add<JobWaiting>(_ => new PlainContent("Job.Waiting"));
		Add<JobStarted>(_ => new PlainContent("Job.Started"));
		Add<JobResumed>(_ => new PlainContent("Job.Resumed"));
		Add<JobPaused>(_ => new PlainContent("Job.Paused"));
		Add<JobStopped>(_ => new PlainContent("Job.Stopped"));
		Add<WorkbookOpened>(_ => new PlainContent("Workbook.Opened"));
		Add<JobRead>(c => new RecordsContent("Job.Read", c.Records));
		Add<JobRecordsChanged>(c => new ChangeContent("Job.RecordsChanged", c.Before, c.After));
		Add<JobStartedOver>(_ => new PlainContent("Job.StartedOver"));
		Add<JobSlideLinksRemoved>(_ => new PlainContent("Job.SlideLinksRemoved"));
		Add<JobSaved>(c => new SavedContent("Job.Saved", c.Path));
		Add<JobNothingToCreate>(_ => new PlainContent("Job.NothingToCreate"));
		Add<SlideTextsFilled>(c => new CountContent("Slide.TextsFilled", c.Count));
		Add<PicturePlaced>(c => new PlacedContent("Picture.Placed", c.Shape, c.Column, CropOf(c.Crop)));
		Add<PictureMissing>(c => new MissingContent("Picture.Missing", c.Shape, c.UsedFallback,
			[.. c.Causes.Select(ProblemNames.ToWire)]));
		Add<SlideDone>(_ => new PlainContent("Slide.Done"));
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
	/// <param name="workflow">The run of the log.</param>
	/// <param name="workbookOf">Finds the workbook of a file, for a line that names only the file.</param>
	public static Protocol.Contract.LogLine Line(LogLine line, string workflow, Func<string, string?> workbookOf)
	{
		var at = line.At.ToDictionary(level => level.Key, level => level.Value);
		var job = at.GetValueOrDefault("job")?.ToString();
		var workbook = at.GetValueOrDefault("workbook")?.ToString() ?? (job is null ? null : workbookOf(job));
		return new Protocol.Contract.LogLine(checked((int)line.Number), line.Timestamp, (LineLevel)line.Level,
			new At(workflow, workbook, job, at.GetValueOrDefault("slide") as int?), line.Attempt,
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
		return new Settings(new PerformanceSettings(setting.Performance.MaxConcurrentJobs),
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
