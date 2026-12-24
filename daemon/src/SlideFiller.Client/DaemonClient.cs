/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Client
 * File: DaemonClient.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Pipes;
using System.Text.Json;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Settings;
using SlideFiller.Domain.Workflows.Control;
using SlideFiller.Protocol;
using SlideFiller.Protocol.Contract;
using StreamJsonRpc;
using StreamJsonRpc.Protocol;
using Settings = SlideFiller.Protocol.Contract.Settings;

namespace SlideFiller.Client;

/// <summary>A connection to the daemon: sends requests and receives its events.</summary>
public sealed class DaemonClient : IAsyncDisposable
{
	private readonly EventStream _events = new();
	private readonly JsonRpc _rpc;

	private DaemonClient(Stream stream)
	{
		_rpc = new DaemonRpc(new LengthHeaderMessageHandler(stream, stream, new SystemTextJsonFormatter()));
		_rpc.AddLocalRpcTarget(new Receiver(this));
		_rpc.Disconnected += (_, _) => Disconnected?.Invoke();
		_rpc.StartListening();
	}

	/// <summary>Every event the daemon pushes: the records of <see cref="MessageCatalog.Events" />, in their order.</summary>
	public IObservable<object> Events => _events;

	/// <inheritdoc />
	public ValueTask DisposeAsync()
	{
		_rpc.Dispose();
		return ValueTask.CompletedTask;
	}

	/// <summary>Raised once when the connection ends, whoever ended it.</summary>
	public event Action? Disconnected;

	/// <summary>Connects to the daemon, retrying with backoff until <paramref name="timeout" />.</summary>
	/// <param name="pipeName">The pipe; the current user's by default.</param>
	/// <param name="timeout">How long to keep trying; 5 seconds by default.</param>
	/// <param name="ct">Cancels the attempt.</param>
	public static async Task<DaemonClient> ConnectAsync(string? pipeName = null, TimeSpan? timeout = null,
		CancellationToken ct = default)
	{
		var name = pipeName ?? PipeName.Current;
		var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
		var delay = TimeSpan.FromMilliseconds(50);
		while (true)
		{
			var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut,
				PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
			try
			{
				await pipe.ConnectAsync(250, ct).ConfigureAwait(false);
				return new DaemonClient(pipe);
			}
			catch (Exception exception) when (exception is TimeoutException or IOException)
			{
				await pipe.DisposeAsync().ConfigureAwait(false);
				if (DateTime.UtcNow + delay > deadline)
					throw new TimeoutException($"The daemon is not listening on '{name}'.", exception);
				await Task.Delay(delay, ct).ConfigureAwait(false);
				delay = TimeSpan.FromMilliseconds(Math.Min(delay.TotalMilliseconds * 2, 500));
			}
			catch
			{
				await pipe.DisposeAsync().ConfigureAwait(false);
				throw;
			}
		}
	}

	/// <summary>Connects; when nothing listens, calls <paramref name="start" /> once and keeps trying for 10 seconds.</summary>
	/// <param name="start">Starts the daemon, detached. The caller knows how.</param>
	/// <param name="pipeName">The pipe; the current user's by default.</param>
	/// <param name="ct">Cancels the attempt.</param>
	public static async Task<DaemonClient> ConnectOrStartAsync(Action start, string? pipeName = null,
		CancellationToken ct = default)
	{
		try
		{
			return await ConnectAsync(pipeName, TimeSpan.FromMilliseconds(300), ct).ConfigureAwait(false);
		}
		catch (TimeoutException)
		{
			start();
			return await ConnectAsync(pipeName, TimeSpan.FromSeconds(10), ct).ConfigureAwait(false);
		}
	}

	/// <summary>Gets every run with its tree.</summary>
	public Task<WorkflowList> ListWorkflowsAsync(CancellationToken ct = default)
	{
		return SendAsync<WorkflowList>("workflow.list", new Empty(), ct);
	}

	/// <summary>Pauses runs.</summary>
	public Task<IReadOnlyList<WorkflowOutcome>> PauseWorkflowsAsync(IReadOnlyList<string> workflows, CancellationToken ct = default)
	{
		return SendAsync<IReadOnlyList<WorkflowOutcome>>("workflow.pause", new WorkflowIds(workflows), ct);
	}

	/// <summary>Resumes runs.</summary>
	public Task<IReadOnlyList<WorkflowOutcome>> ResumeWorkflowsAsync(IReadOnlyList<string> workflows, CancellationToken ct = default)
	{
		return SendAsync<IReadOnlyList<WorkflowOutcome>>("workflow.resume", new WorkflowIds(workflows), ct);
	}

	/// <summary>Stops runs.</summary>
	public Task<IReadOnlyList<WorkflowOutcome>> StopWorkflowsAsync(IReadOnlyList<string> workflows, CancellationToken ct = default)
	{
		return SendAsync<IReadOnlyList<WorkflowOutcome>>("workflow.stop", new WorkflowIds(workflows), ct);
	}

	/// <summary>Deletes runs.</summary>
	public Task<IReadOnlyList<WorkflowOutcome>> DeleteWorkflowsAsync(IReadOnlyList<string> workflows, CancellationToken ct = default)
	{
		return SendAsync<IReadOnlyList<WorkflowOutcome>>("workflow.delete", new WorkflowIds(workflows), ct);
	}

	/// <summary>Moves runs to just before another one; <c>null</c> for the end.</summary>
	public Task<Outcome> ReorderWorkflowsAsync(IReadOnlyList<string> workflows, string? before, CancellationToken ct = default)
	{
		return SendAsync<Outcome>("workflow.reorder", new WorkflowMove(workflows, before), ct);
	}

	/// <summary>Pauses files.</summary>
	public Task<IReadOnlyList<JobOutcome>> PauseJobsAsync(IReadOnlyList<JobRef> jobs, CancellationToken ct = default)
	{
		return SendAsync<IReadOnlyList<JobOutcome>>("workflow.job.pause", new JobRefs(jobs), ct);
	}

	/// <summary>Resumes files.</summary>
	public Task<IReadOnlyList<JobOutcome>> ResumeJobsAsync(IReadOnlyList<JobRef> jobs, CancellationToken ct = default)
	{
		return SendAsync<IReadOnlyList<JobOutcome>>("workflow.job.resume", new JobRefs(jobs), ct);
	}

	/// <summary>Stops files.</summary>
	public Task<IReadOnlyList<JobOutcome>> StopJobsAsync(IReadOnlyList<JobRef> jobs, CancellationToken ct = default)
	{
		return SendAsync<IReadOnlyList<JobOutcome>>("workflow.job.stop", new JobRefs(jobs), ct);
	}

	/// <summary>Deletes files.</summary>
	public Task<IReadOnlyList<JobOutcome>> DeleteJobsAsync(IReadOnlyList<JobRef> jobs, CancellationToken ct = default)
	{
		return SendAsync<IReadOnlyList<JobOutcome>>("workflow.job.delete", new JobRefs(jobs), ct);
	}

	/// <summary>Moves files of a run to just before another one; <c>null</c> for the end.</summary>
	public Task<Outcome> ReorderJobsAsync(string workflow, IReadOnlyList<string> jobs, string? before, CancellationToken ct = default)
	{
		return SendAsync<Outcome>("workflow.job.reorder", new JobMove(workflow, jobs, before), ct);
	}

	/// <summary>Lists the files a request would make and what is in their way.</summary>
	public Task<IReadOnlyList<CompiledJob>> CompileAsync(GenerationRequest request, CancellationToken ct = default)
	{
		return SendAsync<IReadOnlyList<CompiledJob>>("generation.compile", request, ct);
	}

	/// <summary>Starts a run.</summary>
	public Task<RunStarted> RunAsync(GenerationRequest request, CancellationToken ct = default)
	{
		return SendAsync<RunStarted>("generation.run", request, ct);
	}

	/// <summary>Reads the worksheets of a workbook.</summary>
	public Task<WorkbookSummary> SummarizeWorkbookAsync(WorkbookFile workbook, CancellationToken ct = default)
	{
		return SendAsync<WorkbookSummary>("document.workbook.summarize", workbook, ct);
	}

	/// <summary>Gets rows of a worksheet.</summary>
	public Task<RowPreview> PreviewRowsAsync(RowsQuery query, CancellationToken ct = default)
	{
		return SendAsync<RowPreview>("document.workbook.previewRows", query, ct);
	}

	/// <summary>Reads the slides of a template.</summary>
	public Task<PresentationSummary> SummarizePresentationAsync(string path, CancellationToken ct = default)
	{
		return SendAsync<PresentationSummary>("document.presentation.summarize", new PresentationPath(path), ct);
	}

	/// <summary>Draws slides of a presentation.</summary>
	public Task<IReadOnlyList<SlidePreview>> PreviewSlidesAsync(string path, IReadOnlyList<int> slides, CancellationToken ct = default)
	{
		return SendAsync<IReadOnlyList<SlidePreview>>("document.presentation.previewSlides", new SlidesQuery(path, slides), ct);
	}

	/// <summary>Gets the settings.</summary>
	public Task<SettingsSnapshot> GetSettingsAsync(CancellationToken ct = default)
	{
		return SendAsync<SettingsSnapshot>("settings.get", new Empty(), ct);
	}

	/// <summary>Gets the default settings.</summary>
	public Task<Settings> GetDefaultSettingsAsync(CancellationToken ct = default)
	{
		return SendAsync<Settings>("settings.getDefaults", new Empty(), ct);
	}

	/// <summary>Changes the settings that the patch names.</summary>
	public Task UpdateSettingsAsync(SettingPatch patch, CancellationToken ct = default)
	{
		return SendAsync<Empty>("settings.update", patch, ct);
	}

	/// <summary>Gets where the update of the app stands.</summary>
	public Task<UpdateSnapshot> GetUpdateAsync(CancellationToken ct = default)
	{
		return SendAsync<UpdateSnapshot>("update.get", new Empty(), ct);
	}

	/// <summary>Asks for a look for a new version.</summary>
	public Task CheckUpdateAsync(CancellationToken ct = default)
	{
		return SendAsync<Empty>("update.check", new Empty(), ct);
	}

	/// <summary>Asks for the new version to be downloaded.</summary>
	public Task DownloadUpdateAsync(CancellationToken ct = default)
	{
		return SendAsync<Empty>("update.download", new Empty(), ct);
	}

	/// <summary>Gets what the daemon is and where it keeps things.</summary>
	public Task<DaemonInfo> GetInfoAsync(CancellationToken ct = default)
	{
		return SendAsync<DaemonInfo>("daemon.getInfo", new Empty(), ct);
	}

	/// <summary>
	///     Asks the daemon to stop. The daemon may close the pipe before its reply arrives, so a closed pipe counts as
	///     success.
	///     The process may still be pausing its workflows when this returns.
	/// </summary>
	/// <param name="ct">Cancels the wait.</param>
	/// <exception cref="DaemonException">The daemon rejected or failed the request.</exception>
	public async Task ShutdownAsync(CancellationToken ct = default)
	{
		try
		{
			await SendAsync<Empty>("daemon.shutdown", new Empty(), ct).ConfigureAwait(false);
		}
		catch (Exception exception) when
			(exception is ConnectionLostException or ObjectDisposedException or IOException)
		{
		}
	}

	private async Task<T> SendAsync<T>(string name, object request, CancellationToken ct)
	{
		var body = JsonSerializer.SerializeToElement(request, request.GetType(), ProtocolJson.Options);
		try
		{
			var result = await _rpc.InvokeWithCancellationAsync<JsonElement>(RpcContract.SendMethod, [name, body], ct)
				.ConfigureAwait(false);
			return result.Deserialize<T>(ProtocolJson.Options)!;
		}
		catch (RemoteInvocationException exception)
		{
			throw new DaemonException(exception.ErrorCode, exception.DeserializedErrorData is JsonElement data
				? data.Deserialize<Problem>(ProtocolJson.Options)!
				: new PlainProblem("Daemon.Failed", exception.Message));
		}
	}

	private void Receive(string type, JsonElement body)
	{
		if (!MessageCatalog.Events.TryGetValue(type, out var eventType))
			return;

		try
		{
			if (body.Deserialize(eventType, ProtocolJson.Options) is { } @event) _events.Publish(@event);
		}
		catch (Exception exception) when (exception is JsonException or NotSupportedException)
		{
			// A client ignores what it cannot read.
		}
	}

	// By default the data of an error is read as the description of a .NET exception.
	private sealed class DaemonRpc(IJsonRpcMessageHandler handler) : JsonRpc(handler)
	{
		protected override Type GetErrorDetailsDataType(JsonRpcError error)
		{
			return typeof(JsonElement);
		}
	}

	/// <summary>The RPC target that takes the daemon's notifications.</summary>
	private sealed class Receiver(DaemonClient client)
	{
		[JsonRpcMethod(RpcContract.EventMethod)]
		public void Event(string type, JsonElement body)
		{
			client.Receive(type, body);
		}
	}
}
