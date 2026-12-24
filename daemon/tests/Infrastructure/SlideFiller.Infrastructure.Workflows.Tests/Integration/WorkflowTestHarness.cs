/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: WorkflowTestHarness.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Xunit;
using SlideFiller.Infrastructure.Logging.Adapters;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Application.Generation.Messages;
using FluentAssertions;
using System.Text.Json;
using System.Collections.Concurrent;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SlideFiller.Application.Cloud;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Application.Generation;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Images;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Application.Workflows;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Settings;
using SlideFiller.Domain.Workflows.Workflows;
using SlideFiller.Infrastructure.Cloud;
using SlideFiller.Infrastructure.Documents;
using SlideFiller.Infrastructure.Documents.Services;
using SlideFiller.Infrastructure.Generation;
using SlideFiller.Infrastructure.Images;
using SlideFiller.Infrastructure.Logging;
using SlideFiller.Infrastructure.Storage;
using Workflow = SlideFiller.Application.Workflows.Services.Workflow;
using SlideFiller.Shared;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>
///     Shared fixture of the generation integration tests. Wires the real <see cref="Runtime" />,
///     <see cref="GenerationRun" />, <see cref="WorksheetJob" />, <see cref="PlaceLimit" />, the SQLite
///     <see cref="IWorkflowStore" /> and the state codec over a temp-file database; only the cloud client and the
///     face detector are stubbed (network and native models, see AGENTS.md "What NOT to unit test").
/// </summary>
/// <remarks>
///     <para>
///         Synchronization polls state with <see cref="WaitUntilAsync" /> (bounded by a timeout) instead of
///         sleeping a fixed time. The event sink paces the row loop, see <see cref="RecordingEvents" />.
///     </para>
///     <para>
///         A new harness owns a fresh SQLite file under <see cref="TempRoot" />. <see cref="OpenRecoveredOn" />
///         builds a second one over the same file to exercise crash recovery.
///     </para>
/// </remarks>
internal sealed class WorkflowTestHarness : IAsyncDisposable
{
	/// <summary>The two test fixtures are read-only and shared across every test.</summary>
	private static readonly string WorkbookPath =
		Path.GetFullPath(Path.Combine("fixtures", "data", "Data.xlsx"));

	private static readonly string TemplatePath =
		Path.GetFullPath(Path.Combine("fixtures", "data", "Template.pptx"));

	private readonly SqliteConnection _anchor;

	private readonly bool _ownsTempRoot;

	private readonly ServiceProvider _provider;

	private bool _disposed;

	/// <summary>Builds a fresh harness with its own temp SQLite file under the OS temp directory.</summary>
	public WorkflowTestHarness(Action<IServiceCollection>? configure = null)
		: this(CreateFreshTempRoot(), true, configure)
	{
	}

	private WorkflowTestHarness(string existingDbPath)
		: this(Path.GetDirectoryName(existingDbPath)!, false, null)
	{
	}

	private WorkflowTestHarness(string tempRoot, bool ownsTempRoot, Action<IServiceCollection>? configure)
	{
		TempRoot = tempRoot;
		DbPath = Path.Combine(tempRoot, "Data.db");
		_ownsTempRoot = ownsTempRoot;

		Directory.CreateDirectory(TempRoot);

		var builder = new SqliteConnectionStringBuilder { DataSource = DbPath };

		// The anchor keeps the file database available across the short-lived connections the store opens.
		_anchor = new SqliteConnection(builder.ConnectionString);
		_anchor.Open();

		Registration.MigrateDatabase(builder);

		Events = new RecordingEvents(Time);
		Settings = new FakeSettingProvider();

		var services = new ServiceCollection();
		services.AddSingleton<TimeProvider>(Time);
		services.AddLoggingServices();
		services.AddSingleton<ContentWriter>((writer, content) =>
			JsonSerializer.Serialize(writer, content, content.GetType()));
		services.AddStorageServices();
		services.AddCloudServices();
		services.AddCloudApplication();
		services.AddDocumentServices();
		// The real joiner, a picture to a chunk, so that a test can stop between two.
		Joiner = new SteppedJoiner(new ZipPictureJoiner(1), Time);
		services.AddSingleton<IPictureJoiner>(Joiner);
		services.AddGenerationServices();
		services.AddGenerationApplication();
		services.AddImageServices();
		services.AddImageApplication();
		// The only RoiOption used in these tests is AnchorType.Image (center crop), which never invokes the
		// face detector. Stubbing avoids paying for the YuNet pool just to satisfy DI.
		services.AddSingleton(Substitute.For<IFaceDetector>());
		services.AddSingleton(Settings);
		services.AddSingleton<ISettingProvider>(Settings);
		// The images of these tests are never downloaded: keep the OS network out of reach.
		services.AddSingleton(Substitute.For<IHttpClientFactory>());

		services.AddWorkflowServices();
		// The harness' own database replaces the one the registrations point at.
		services.AddSingleton(builder);
		services.AddSingleton<IWorkspace>(new HarnessWorkspace(TempRoot));
		services.AddSingleton<IEventPublisher>(Events);
		services.AddWorkflowRuntime();

		configure?.Invoke(services);
		_provider = services.BuildServiceProvider();
	}

	/// <summary>Root temp directory this harness owns, deleted on <see cref="DisposeAsync" />.</summary>
	public string TempRoot { get; }

	/// <summary>Full path to the SQLite database file this harness is wired against.</summary>
	public string DbPath { get; }

	/// <summary>Returns a registered service.</summary>
	public T Service<T>() where T : notnull
	{
		return _provider.GetRequiredService<T>();
	}

	/// <summary>The runtime under test.</summary>
	public Runtime Runtime => _provider.GetRequiredService<Runtime>();

	/// <summary>The store the runtime writes to.</summary>
	public IWorkflowStore Store => _provider.GetRequiredService<IWorkflowStore>();

	/// <summary>The codec of workflow inputs and job states.</summary>
	public IStateCodec Codec => _provider.GetRequiredService<IStateCodec>();

	/// <summary>Every event the runtime published.</summary>
	public RecordingEvents Events { get; }

	/// <summary>The joiner of the pictures, with a hook after each chunk.</summary>
	public SteppedJoiner Joiner { get; private set; } = null!;

	/// <summary>The clock of the daemon; its timestamps stand still unless advanced.</summary>
	public StepTime Time { get; } = new();

	/// <summary>Fake settings, so tests can flip <c>MaxConcurrentWorksheets</c> between calls.</summary>
	public FakeSettingProvider Settings { get; }

	/// <summary>The folder of a workflow's <c>.log</c> file.</summary>
	public string LogFolder => _provider.GetRequiredService<IWorkspace>().RunLogFolder;

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		if (_disposed) return;
		_disposed = true;

		try
		{
			await Runtime.ShutdownAsync().ConfigureAwait(false);
		}
		catch
		{
			// Best-effort cleanup.
		}

		await _provider.DisposeAsync().ConfigureAwait(false);

		_anchor.Dispose();

		if (_ownsTempRoot)
			try
			{
				if (Directory.Exists(TempRoot)) Directory.Delete(TempRoot, true);
			}
			catch (IOException)
			{
				// Log files can be held briefly by the file sink; ignore cleanup races.
			}
	}

	/// <summary>
	///     Opens a presentation read-only through the Document module, to inspect a working (<c>.partial</c>)
	///     file.
	/// </summary>
	public async Task<ReadOnlyPresentation> OpenPresentationReadOnlyAsync(string path, CancellationToken ct = default)
	{
		var opened = await _provider.GetRequiredService<IPresentationService>()
			.OpenPresentationReadOnlyAsync(new PresentationIdentifier(path), ct);
		return opened.Require();
	}

	/// <summary>The text of every slide of a presentation, in order: one string per slide.</summary>
	public async Task<Presentation> OpenForEditAsync(string path)
	{
		var opened = await _provider.GetRequiredService<IPresentationService>()
			.OpenPresentationAsync(new PresentationIdentifier(path));
		return opened.Require();
	}

	public async Task<List<string>> TextsOfAsync(string path, CancellationToken ct = default)
	{
		using var presentation = await OpenPresentationReadOnlyAsync(path, ct);
		return presentation.Slides.Select(slide => string.Join('|', slide.TextBoxes.Select(box => box.DisplayText)))
			.ToList();
	}

	/// <summary>
	///     Builds a fresh harness over the same SQLite file as <paramref name="previous" />, which is not disposed:
	///     the new process of the crash-recovery scenario.
	/// </summary>
	public static WorkflowTestHarness OpenRecoveredOn(WorkflowTestHarness previous)
	{
		return new WorkflowTestHarness(previous.DbPath);
	}

	/// <summary>Builds the standard Data.xlsx + Template.pptx <see cref="PresentationPlan" /> with the given row range.</summary>
	/// <param name="worksheetName">Worksheet name; <c>"NonExistent"</c> deliberately triggers a job-level failure.</param>
	/// <param name="rowRange">Optional inclusive 1-based row range; <see langword="null" /> means all rows.</param>
	/// <param name="outputPath">
	///     Output <c>.pptx</c> path. Defaults to a unique file under <see cref="TempRoot" /> so multiple jobs of
	///     one workflow can write to distinct files without colliding.
	/// </param>
	public PresentationPlan BuildSpec(
		string worksheetName = "Data",
		IndexRangeFilter? rowRange = null,
		string? outputPath = null)
	{
		outputPath ??= Path.Combine(TempRoot, $"{Guid.NewGuid():N}.pptx");

		// Keep this PresentationPlan aligned with WorksheetJobIntegrationTests: it is the minimum set of
		// TextInstructions that exercises Phase C's Mustache composition against the fixture's placeholders.
		return new PresentationPlan(
			new WorksheetSource(new WorkbookIdentifier(WorkbookPath), new WorksheetIdentifier(worksheetName),
				null, rowRange),
			new PresentationSource(new PresentationIdentifier(TemplatePath), new SlideIdentifier(1)),
			[
				new TextInstruction(new HashSet<string> { "Provider" }, [new ColumnIdentifier("Provider")]),
				new TextInstruction(new HashSet<string> { "Type" }, [new ColumnIdentifier("Type")]),
				new TextInstruction(
					new HashSet<string> { "ShouldDownload" },
					[new ColumnIdentifier("ShouldDownload")]),
				new TextInstruction(new HashSet<string> { "Url" }, [new ColumnIdentifier("Url")])
			],
			[],
			outputPath) { WorkbookName = "book", Name = Path.GetFileNameWithoutExtension(outputPath) };
	}

	/// <summary>Starts a generation workflow of the given outputs through the real runtime.</summary>
	/// <returns>The running workflow.</returns>
	public async Task<GenerationRun> StartAsync(IReadOnlyList<PresentationPlan> specs, string? name = null)
	{
		var factory = _provider.GetRequiredService<GenerationRunFactory>();
		var request = new GenerationRequest(name ?? (Runtime.IsTaken("test") ? $"test-{Guid.NewGuid():N}" : "test"), TempRoot, ResultType.Pptx, false, false, new Recipe([]));
		var workflow = factory.Create(new GenerationInput(request, specs));
		return (GenerationRun)await Runtime.StartAsync(workflow).ConfigureAwait(false);
	}

	/// <summary>Polls <paramref name="condition" /> until it is true, or throws after <paramref name="timeout" />.</summary>
	public static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout, string what,
		CancellationToken ct = default)
	{
		var deadline = DateTimeOffset.UtcNow + timeout;
		while (DateTimeOffset.UtcNow < deadline)
		{
			if (condition()) return;
			await Task.Delay(20, ct).ConfigureAwait(false);
		}

		throw new TimeoutException($"Condition not met within {timeout}: {what}.");
	}

	/// <summary>Waits until the workflow has the given status.</summary>
	public static Task WaitForStatusAsync(Workflow workflow, Status status, TimeSpan timeout,
		CancellationToken ct = default)
	{
		return WaitUntilAsync(() => workflow.Status == status, timeout,
			$"workflow {workflow.Name} reaches {status} (now {workflow.Status})", ct);
	}

	/// <summary>Waits until no job is at work.</summary>
	public Task IdleAsync()
	{
		return Runtime.WaitIdleAsync().WaitAsync(TimeSpan.FromSeconds(120), TestContext.Current.CancellationToken);
	}

	/// <summary>
	///     Has the next workflow paused from inside the job that finishes this slide, so that it still has slides to
	///     make however slow the machine is. Wait with <see cref="IdleAsync" />.
	/// </summary>
	public void PauseAfter(int slide)
	{
		Events.On = @event =>
		{
			if (@event is not RowProgressed { Status: RowStatus.Done } done || done.Slide != slide) return;
			Events.On = null;
			Runtime.Pause([done.Run]).Should().Equal(Outcome.Accepted);
		};
	}

	/// <summary>
	///     Has the workflow that joins paused from inside the job as it has appended this many chunks, the last of them
	///     not durable yet. Wait with <see cref="IdleAsync" />.
	/// </summary>
	public void PauseAtChunk(int chunk)
	{
		Joiner.AfterChunk = appended =>
		{
			if (appended != chunk) return;
			Joiner.AfterChunk = null;
			Runtime.Pause([Runtime.All.Single().Name]).Should().Equal(Outcome.Accepted);
		};
	}

	/// <summary>The live workflow of a name, or <see langword="null" />.</summary>
	public Workflow? Find(string name)
	{
		return Runtime.All.SingleOrDefault(workflow => workflow.Name == name);
	}

	/// <summary>The contents of the workflow's <c>.log</c> file, or an empty text when there is none.</summary>
	public string ReadLog(string name)
	{
		var path = Path.Combine(LogFolder, $"{Naming.FolderName(name)}.log");
		if (!File.Exists(path)) return "";

		using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
		using var reader = new StreamReader(stream);
		return reader.ReadToEnd();
	}

	/// <summary>The lines announced for the workflow's log, in publish order.</summary>
	public IReadOnlyList<LogLine> Announced(string name)
	{
		return [.. Events.All.OfType<WorkflowLogWritten>().Where(e => e.Workflow == name).Select(e => e.Line)];
	}

	/// <summary>
	///     Sets every paused job row to <paramref name="status" /> straight in SQLite, to reproduce what a
	///     crash leaves behind (a graceful shutdown would have written Paused).
	/// </summary>
	public async Task ForceRunningRowsAsync(CancellationToken ct = default)
	{
		var connectionString = new SqliteConnectionStringBuilder { DataSource = DbPath }.ConnectionString;
		await using var conn = new SqliteConnection(connectionString);
		await conn.OpenAsync(ct).ConfigureAwait(false);
		await using var command = conn.CreateCommand();
		command.CommandText =
			"UPDATE Jobs SET Status = 'Running' WHERE Status = 'Paused';";
		await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
	}

	private static string CreateFreshTempRoot()
	{
		return Path.Combine(Path.GetTempPath(), $"slidegen-wf-{Guid.NewGuid():N}");
	}

	#region Test doubles

	/// <summary>An <see cref="ISettingProvider" /> whose <c>MaxConcurrentWorksheets</c> tests can flip between calls.</summary>
	internal sealed class FakeSettingProvider : ISettingProvider
	{
		private readonly Lock _lock = new();
		private int _maxConcurrentJobs = 5;

		private int MaxConcurrentJobsValue
		{
			get
			{
				lock (_lock)
				{
					return _maxConcurrentJobs;
				}
			}
		}

		/// <summary>The current cap used by <see cref="PlaceLimit" /> — must be ≥ 1.</summary>
		public int MaxConcurrentWorksheets
		{
			get
			{
				lock (_lock)
				{
					return _maxConcurrentJobs;
				}
			}
			set
			{
				lock (_lock)
				{
					_maxConcurrentJobs = Math.Max(1, value);
				}
			}
		}

		/// <inheritdoc />
		public Setting Current => new()
		{
			Performance = new Setting.PerformanceSetting { MaxConcurrentWorksheets = (uint)MaxConcurrentJobsValue }
		};
	}

	/// <summary>
	///     Records every event in publish order. It also paces the row loop: the fixture has only 18 rows and a
	///     fast runner would finish a job before a test could pause it, so each live row report of the generating
	///     phase takes at least <c>SlidePace</c> regardless of machine speed.
	/// </summary>
	internal sealed class RecordingEvents(StepTime time) : IEventPublisher
	{
		/// <summary>The pace of the slide loop, so that a pause or stop can be issued while a job is underway.</summary>
		private static readonly TimeSpan SlidePace = TimeSpan.FromMilliseconds(150);

		private readonly ConcurrentQueue<Event> _events = [];

		public Func<Event, ManualResetEventSlim?>? Holding { get; set; }

		/// <summary>Whether the working file is saved after the slide of this number; after every slide by default.</summary>
		public Func<int, bool> SavesAfter { get; set; } = _ => true;

		/// <summary>Whether a finished slide takes a moment.</summary>
		public bool Paced { get; set; } = true;

		/// <summary>Runs inside the job as it tells of something.</summary>
		public Action<Event>? On { get; set; }

		public IReadOnlyCollection<Event> All => _events;

		public void Publish(Event @event)
		{
			_events.Enqueue(@event);
			// Told before the slide is made, so the save that follows it is due.
			if (@event is RowProgressed { Status: RowStatus.Processing, Stage: RowStage.None } started &&
			    SavesAfter(started.Row))
				time.Advance(TimeSpan.FromMinutes(5));
			// Slide reports are published outside the runtime's lock, so pacing them blocks only their own job.
			if (Paced && @event is RowProgressed { Status: RowStatus.Done }) Thread.Sleep(SlidePace);
			On?.Invoke(@event);
			Holding?.Invoke(@event)?.Wait(TimeSpan.FromSeconds(30));
		}
	}

	/// <summary>A joiner that tells of every chunk it has appended.</summary>
	internal sealed class SteppedJoiner(IPictureJoiner real, StepTime time) : IPictureJoiner
	{
		private int _appended;

		/// <summary>Runs inside the job after a chunk, with the number of chunks so far.</summary>
		public Action<int>? AfterChunk { get; set; }

		/// <summary>Whether a save is due after every chunk.</summary>
		public bool SavesEveryChunk { get; set; }

		/// <summary>How often a join was opened.</summary>
		public int Opened { get; private set; }

		public IPictureJoin? Open(PictureJoinPaths paths)
		{
			Opened++;
			return real.Open(paths) is { } join ? new Stepped(join, this, time) : null;
		}

		public bool TakeBack(PictureJoinPaths paths)
		{
			return real.TakeBack(paths);
		}

		private sealed class Stepped(IPictureJoin real, SteppedJoiner owner, StepTime time) : IPictureJoin
		{
			public bool AddChunk()
			{
				if (!real.AddChunk()) return false;
				if (owner.SavesEveryChunk) time.Advance(TimeSpan.FromMinutes(5));
				owner.AfterChunk?.Invoke(++owner._appended);
				return true;
			}

			public void MakeDurable()
			{
				real.MakeDurable();
			}
		}
	}

	internal sealed class StepTime : TimeProvider
	{
		private long _now;

		public override long TimestampFrequency => TimeSpan.TicksPerSecond;

		public override long GetTimestamp()
		{
			return Interlocked.Read(ref _now);
		}

		public void Advance(TimeSpan by)
		{
			Interlocked.Add(ref _now, by.Ticks);
		}
	}

	#endregion
}

/// <summary>Folders under the harness' temp root, so no test touches the real per-user folders.</summary>
internal sealed class HarnessWorkspace : IWorkspace
{
	/// <summary>Creates the folders.</summary>
	/// <param name="root">The harness' temp root.</param>
	public HarnessWorkspace(string root)
	{
		CacheRoot = Path.Combine(root, "cache");
		WorkingRoot = Path.Combine(root, "working");
		RunLogFolder = Path.Combine(root, "logs");
		Directory.CreateDirectory(CacheRoot);
		Directory.CreateDirectory(RunLogFolder);
	}

	public string CacheRoot { get; }

	public string WorkingRoot { get; }

	public string RunLogFolder { get; }
}