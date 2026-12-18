/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Workflows
 * File: WorkflowHandlers.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Workflows.Control;

namespace SlideFiller.Application.Workflows.Handlers;

/// <summary>Handles <see cref="PauseWorkflow" />.</summary>
public sealed class PauseWorkflowHandler(Runtime runtime) : IRequestHandler<PauseWorkflow, ControlOutcome>
{
	/// <inheritdoc />
	public async ValueTask<ControlOutcome> Handle(PauseWorkflow request, CancellationToken ct)
	{
		return await runtime.PauseAsync(request.Id).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="ResumeWorkflow" />.</summary>
public sealed class ResumeWorkflowHandler(Runtime runtime) : IRequestHandler<ResumeWorkflow, ControlOutcome>
{
	/// <inheritdoc />
	public async ValueTask<ControlOutcome> Handle(ResumeWorkflow request, CancellationToken ct)
	{
		return await runtime.ResumeAsync(request.Id).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="StopWorkflow" />.</summary>
public sealed class StopWorkflowHandler(Runtime runtime) : IRequestHandler<StopWorkflow, ControlOutcome>
{
	/// <inheritdoc />
	public async ValueTask<ControlOutcome> Handle(StopWorkflow request, CancellationToken ct)
	{
		return await runtime.StopAsync(request.Id).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="PauseJob" />.</summary>
public sealed class PauseJobHandler(Runtime runtime) : IRequestHandler<PauseJob, ControlOutcome>
{
	/// <inheritdoc />
	public async ValueTask<ControlOutcome> Handle(PauseJob request, CancellationToken ct)
	{
		return await runtime.PauseJobAsync(request.Id, request.Job).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="ResumeJob" />.</summary>
public sealed class ResumeJobHandler(Runtime runtime) : IRequestHandler<ResumeJob, ControlOutcome>
{
	/// <inheritdoc />
	public async ValueTask<ControlOutcome> Handle(ResumeJob request, CancellationToken ct)
	{
		return await runtime.ResumeJobAsync(request.Id, request.Job).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="StopJob" />.</summary>
public sealed class StopJobHandler(Runtime runtime) : IRequestHandler<StopJob, ControlOutcome>
{
	/// <inheritdoc />
	public async ValueTask<ControlOutcome> Handle(StopJob request, CancellationToken ct)
	{
		return await runtime.StopJobAsync(request.Id, request.Job).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="PauseAll" />.</summary>
public sealed class PauseAllHandler(Runtime runtime) : IRequestHandler<PauseAll, int>
{
	/// <inheritdoc />
	public async ValueTask<int> Handle(PauseAll request, CancellationToken ct)
	{
		return await runtime.PauseAllAsync().ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="StopAll" />.</summary>
public sealed class StopAllHandler(Runtime runtime) : IRequestHandler<StopAll, int>
{
	/// <inheritdoc />
	public async ValueTask<int> Handle(StopAll request, CancellationToken ct)
	{
		return await runtime.StopAllAsync().ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="DeleteWorkflow" />.</summary>
public sealed class DeleteWorkflowHandler(Runtime runtime) : IRequestHandler<DeleteWorkflow, bool>
{
	/// <inheritdoc />
	public async ValueTask<bool> Handle(DeleteWorkflow request, CancellationToken ct)
	{
		return await runtime.DeleteAsync(request.Id).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="DeleteFinished" />.</summary>
public sealed class DeleteFinishedHandler(Runtime runtime) : IRequestHandler<DeleteFinished, int>
{
	/// <inheritdoc />
	public async ValueTask<int> Handle(DeleteFinished request, CancellationToken ct)
	{
		return await runtime.DeleteFinishedAsync().ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="ListWorkflows" />.</summary>
public sealed class ListWorkflowsHandler(Runtime runtime) : IRequestHandler<ListWorkflows, IReadOnlyList<WorkflowView>>
{
	/// <inheritdoc />
	public ValueTask<IReadOnlyList<WorkflowView>> Handle(ListWorkflows request, CancellationToken ct)
	{
		return ValueTask.FromResult(runtime.List(request.Filter));
	}
}

/// <summary>Handles <see cref="GetWorkflow" />.</summary>
public sealed class GetWorkflowHandler(Runtime runtime) : IRequestHandler<GetWorkflow, WorkflowView?>
{
	/// <inheritdoc />
	public ValueTask<WorkflowView?> Handle(GetWorkflow request, CancellationToken ct)
	{
		return ValueTask.FromResult(runtime.Find(request.Id)?.ToView());
	}
}

/// <summary>Handles <see cref="GetWorkflowLogs" />.</summary>
public sealed class GetWorkflowLogsHandler(Runtime runtime, IWorkspace workspace, ILogFileReader logs)
	: IRequestHandler<GetWorkflowLogs, IReadOnlyList<LogEntry>?>
{
	/// <inheritdoc />
	public ValueTask<IReadOnlyList<LogEntry>?> Handle(GetWorkflowLogs request, CancellationToken ct)
	{
		if (runtime.Find(request.Id) is null) return ValueTask.FromResult<IReadOnlyList<LogEntry>?>(null);

		var entries = logs.ReadAll(WorkflowLog.PathOf(workspace.WorkflowLogFolder, request.Id));
		return ValueTask.FromResult<IReadOnlyList<LogEntry>?>([
			.. entries.Where(entry => entry.Number > request.After)
		]);
	}
}