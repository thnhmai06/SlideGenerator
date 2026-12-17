/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows.Tests
 * File: WorkflowTestHarness.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Concurrent;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Serilog;
using Serilog.Events;
using SlideGenerator.Application.Cloud;
using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Application.Generation;
using SlideGenerator.Application.Generation.Models;
using SlideGenerator.Application.Generation.Services;
using SlideGenerator.Application.Images;
using SlideGenerator.Application.Images.Ports;
using SlideGenerator.Application.Settings.Ports;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Application.Workflows;
using SlideGenerator.Application.Workflows.Messages;
using SlideGenerator.Application.Workflows.Ports;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Domain.Settings;
using SlideGenerator.Domain.Workflows.Workflows;
using SlideGenerator.Infrastructure.Cloud;
using SlideGenerator.Infrastructure.Documents;
using SlideGenerator.Infrastructure.Generation;
using SlideGenerator.Infrastructure.Images;
using SlideGenerator.Infrastructure.Logging;
using SlideGenerator.Infrastructure.Storage;
using Workflow = SlideGenerator.Application.Workflows.Services.Workflow;

namespace SlideGenerator.Infrastructure.Workflows.Tests.Integration;

/// <summary>
///     Shared fixture of the generation integration tests. Wires the real <see cref="Runtime" />,
///     <see cref="GenerationWorkflow" />, <see cref="SlideJob" />, <see cref="JobGate" />, the SQLite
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
	private const string LicenseVariable = "SYNCFUSION_LICENSE_KEY";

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
	public WorkflowTestHarness()
		: this(CreateFreshTempRoot(), true)
	{
	}

	private WorkflowTestHarness(string existingDbPath)
		: this(Path.GetDirectoryName(existingDbPath)!, false)
	{
	}

	private WorkflowTestHarness(string tempRoot, bool ownsTempRoot)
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

		Events = new RecordingEvents();
		Settings = new FakeSettingProvider();

		var services = new ServiceCollection();
		services.AddTransient<LoggerConfiguration>(_ => new LoggerConfiguration()
			.MinimumLevel.Is(LogEventLevel.Verbose)
			.Enrich.FromLogContext());
		services.AddLoggingServices();
		services.AddStorageServices();
		services.AddCloudServices();
		services.AddCloudApplication();
		services.AddDocumentServices();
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

		_provider = services.BuildServiceProvider();
	}

	/// <summary>Root temp directory this harness owns, deleted on <see cref="DisposeAsync" />.</summary>
	public string TempRoot { get; }

	/// <summary>Full path to the SQLite database file this harness is wired against.</summary>
	public string DbPath { get; }

	/// <summary>The runtime under test.</summary>
	public Runtime Runtime => _provider.GetRequiredService<Runtime>();

	/// <summary>The store the runtime writes to.</summary>
	public IWorkflowStore Store => _provider.GetRequiredService<IWorkflowStore>();

	/// <summary>The codec of workflow inputs and job states.</summary>
	public IStateCodec Codec => _provider.GetRequiredService<IStateCodec>();

	/// <summary>Every event the runtime published.</summary>
	public RecordingEvents Events { get; }

	/// <summary>Fake settings, so tests can flip <c>MaxConcurrentJobs</c> between calls.</summary>
	public FakeSettingProvider Settings { get; }

	/// <summary>The folder of a workflow's <c>.log</c> file.</summary>
	public string LogFolder => _provider.GetRequiredService<IWorkspace>().WorkflowLogFolder;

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
	public Task<ReadOnlyPresentation> OpenPresentationReadOnlyAsync(string path, CancellationToken ct = default)
	{
		return _provider.GetRequiredService<IPresentationService>()
			.OpenPresentationReadOnlyAsync(new PresentationIdentifier(path), ct);
	}

	/// <summary>The text of every slide of a presentation, in order: one string per slide.</summary>
	public async Task<List<string>> TextsOfAsync(string path, CancellationToken ct = default)
	{
		using var presentation = await OpenPresentationReadOnlyAsync(path, ct);
		return presentation.Slides.Select(slide => string.Join('|', slide.Shapes.Select(shape => shape.DisplayText))).ToList();
	}

	/// <summary>
	///     Builds a fresh harness over the same SQLite file as <paramref name="previous" />, which is not disposed:
	///     the new process of the crash-recovery scenario.
	/// </summary>
	public static WorkflowTestHarness OpenRecoveredOn(WorkflowTestHarness previous)
	{
		return new WorkflowTestHarness(previous.DbPath);
	}

	/// <summary>
	///     Whether a usable Syncfusion license key is present, either in the environment or in the repo-root
	///     <c>.env</c> file (the same sources the build reads). Integration tests that need the real
	///     <see cref="SlideJob" /> phases skip themselves when this returns <see langword="false" />.
	/// </summary>
	public static bool HasLicense()
	{
		var key = Environment.GetEnvironmentVariable(LicenseVariable) ?? ReadDotEnvKey();
		return !string.IsNullOrWhiteSpace(key) && key != "empty";
	}

	/// <summary>Reads <see cref="LicenseVariable" /> from the nearest <c>.env</c> above the test binaries, if any.</summary>
	private static string? ReadDotEnvKey()
	{
		for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
		{
			var file = Path.Combine(dir.FullName, ".env");
			if (!File.Exists(file)) continue;

			var prefix = LicenseVariable + "=";
			return File.ReadLines(file)
				.Select(line => line.Trim())
				.Where(line => line.StartsWith(prefix, StringComparison.Ordinal))
				.Select(line => line[prefix.Length..].Trim('"', '\''))
				.FirstOrDefault();
		}

		return null;
	}

	/// <summary>Builds the standard Data.xlsx + Template.pptx <see cref="OutputPlan" /> with the given row range.</summary>
	/// <param name="worksheetName">Worksheet name; <c>"NonExistent"</c> deliberately triggers a job-level failure.</param>
	/// <param name="rowRange">Optional inclusive 1-based row range; <see langword="null" /> means all rows.</param>
	/// <param name="outputPath">
	///     Output <c>.pptx</c> path. Defaults to a unique file under <see cref="TempRoot" /> so multiple jobs of
	///     one workflow can write to distinct files without colliding.
	/// </param>
	public OutputPlan BuildSpec(
		string worksheetName = "Data",
		IndexRangeFilter? rowRange = null,
		string? outputPath = null)
	{
		outputPath ??= Path.Combine(TempRoot, $"{Guid.NewGuid():N}.pptx");

		// Keep this OutputPlan aligned with SlideJobIntegrationTests: it is the minimum set of
		// TextInstructions that exercises Phase C's Mustache composition against the fixture's placeholders.
		return new OutputPlan(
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
			outputPath);
	}

	/// <summary>Starts a generation workflow of the given outputs through the real runtime.</summary>
	/// <returns>The running workflow.</returns>
	public async Task<GenerationWorkflow> StartAsync(IReadOnlyList<OutputPlan> specs, string? name = null)
	{
		var factory = _provider.GetRequiredService<GenerationWorkflowFactory>();
		var request = new Request(1, name ?? "test", PresentationType.Pptx, TempRoot);
		var workflow = factory.Create(new GenerationInput(request, specs));
		return (GenerationWorkflow)await Runtime.StartAsync(workflow).ConfigureAwait(false);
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
	public static Task WaitForStatusAsync(Workflow workflow, WorkflowStatus status, TimeSpan timeout,
		CancellationToken ct = default)
	{
		return WaitUntilAsync(() => workflow.Status == status, timeout,
			$"workflow {workflow.Id} reaches {status} (now {workflow.Status})", ct);
	}

	/// <summary>The contents of the workflow's <c>.log</c> file, or an empty text when there is none.</summary>
	public string ReadLog(WorkflowId id)
	{
		var path = Path.Combine(LogFolder, $"{id.Value}.log");
		if (!File.Exists(path)) return "";

		using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
		using var reader = new StreamReader(stream);
		return reader.ReadToEnd();
	}

	/// <summary>
	///     Sets every job and workflow row to <paramref name="status" /> straight in SQLite, to reproduce what a
	///     crash leaves behind (a graceful shutdown would have written Paused).
	/// </summary>
	public async Task ForceRunningRowsAsync(CancellationToken ct = default)
	{
		var connectionString = new SqliteConnectionStringBuilder { DataSource = DbPath }.ConnectionString;
		await using var conn = new SqliteConnection(connectionString);
		await conn.OpenAsync(ct).ConfigureAwait(false);
		await using var command = conn.CreateCommand();
		command.CommandText =
			"UPDATE Jobs SET Status = 'Running' WHERE Status = 'Paused'; " +
			"UPDATE Workflows SET Status = 'Running' WHERE Status = 'Paused';";
		await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
	}

	private static string CreateFreshTempRoot()
	{
		return Path.Combine(Path.GetTempPath(), $"slidegen-wf-{Guid.NewGuid():N}");
	}

	#region Test doubles

	/// <summary>An <see cref="ISettingProvider" /> whose <c>MaxConcurrentJobs</c> tests can flip between calls.</summary>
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

		/// <summary>The current cap used by <see cref="JobGate" /> — must be ≥ 1.</summary>
		public int MaxConcurrentJobs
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
			Performance = new Setting.PerformanceSetting { MaxConcurrentJobs = (uint)MaxConcurrentJobsValue }
		};
	}

	/// <summary>
	///     Records every event in publish order. It also paces the row loop: the fixture has only 18 rows and a
	///     fast runner would finish a job before a test could pause it, so each live row report of the generating
	///     phase takes at least <c>RowPace</c> regardless of machine speed.
	/// </summary>
	internal sealed class RecordingEvents : IEventPublisher
	{
		private static readonly TimeSpan RowPace = TimeSpan.FromMilliseconds(150);

		private readonly ConcurrentQueue<Event> _events = [];

		/// <summary>Picks the events whose publisher waits, and what it waits for; none by default.</summary>
		public Func<Event, ManualResetEventSlim?>? Holding { get; set; }

		/// <summary>Every event, in publish order (the timestamp is not an ordering: writers race).</summary>
		public IReadOnlyCollection<Event> All => _events;

		/// <inheritdoc />
		public void Publish(Event @event)
		{
			_events.Enqueue(@event);
			if (@event is JobProgressed { Phase: nameof(GenerationPhase.Generating) }) Thread.Sleep(RowPace);
			Holding?.Invoke(@event)?.Wait(TimeSpan.FromSeconds(30));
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
		TempRoot = Path.Combine(root, "cache");
		WorkflowLogFolder = Path.Combine(root, "logs");
		Directory.CreateDirectory(TempRoot);
		Directory.CreateDirectory(WorkflowLogFolder);
	}

	public string TempRoot { get; }

	public string WorkflowLogFolder { get; }

	public string ImportedWorkbooks => Path.Combine(TempRoot, "imported", "workbooks");

	public string ImportedPresentations => Path.Combine(TempRoot, "imported", "presentations");

	public string ImportedImages => Path.Combine(TempRoot, "imported", "images");
}