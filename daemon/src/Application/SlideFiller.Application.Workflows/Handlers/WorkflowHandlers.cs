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
using SlideFiller.Application.Workflows.Messages;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Workflows.Control;

namespace SlideFiller.Application.Workflows.Handlers;

/// <summary>Handles <see cref="ListWorkflows" />.</summary>
public sealed class ListWorkflowsHandler(Runtime runtime) : IRequestHandler<ListWorkflows, IReadOnlyList<WorkflowView>>
{
	/// <inheritdoc />
	public ValueTask<IReadOnlyList<WorkflowView>> Handle(ListWorkflows request, CancellationToken ct)
	{
		return ValueTask.FromResult(runtime.List());
	}
}

/// <summary>Handles <see cref="PauseWorkflows" />.</summary>
public sealed class PauseWorkflowsHandler(Runtime runtime) : IRequestHandler<PauseWorkflows, IReadOnlyList<Outcome>>
{
	/// <inheritdoc />
	public ValueTask<IReadOnlyList<Outcome>> Handle(PauseWorkflows request, CancellationToken ct)
	{
		return ValueTask.FromResult(runtime.Pause(request.Ids));
	}
}

/// <summary>Handles <see cref="ResumeWorkflows" />.</summary>
public sealed class ResumeWorkflowsHandler(Runtime runtime) : IRequestHandler<ResumeWorkflows, IReadOnlyList<Outcome>>
{
	/// <inheritdoc />
	public ValueTask<IReadOnlyList<Outcome>> Handle(ResumeWorkflows request, CancellationToken ct)
	{
		return ValueTask.FromResult(runtime.Resume(request.Ids));
	}
}

/// <summary>Handles <see cref="StopWorkflows" />.</summary>
public sealed class StopWorkflowsHandler(Runtime runtime) : IRequestHandler<StopWorkflows, IReadOnlyList<Outcome>>
{
	/// <inheritdoc />
	public ValueTask<IReadOnlyList<Outcome>> Handle(StopWorkflows request, CancellationToken ct)
	{
		return ValueTask.FromResult(runtime.Stop(request.Ids));
	}
}

/// <summary>Handles <see cref="DeleteWorkflows" />.</summary>
public sealed class DeleteWorkflowsHandler(Runtime runtime) : IRequestHandler<DeleteWorkflows, IReadOnlyList<Outcome>>
{
	/// <inheritdoc />
	public async ValueTask<IReadOnlyList<Outcome>> Handle(DeleteWorkflows request, CancellationToken ct)
	{
		return await runtime.DeleteAsync(request.Ids).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="ReorderWorkflows" />.</summary>
public sealed class ReorderWorkflowsHandler(Runtime runtime) : IRequestHandler<ReorderWorkflows, Outcome>
{
	/// <inheritdoc />
	public ValueTask<Outcome> Handle(ReorderWorkflows request, CancellationToken ct)
	{
		return ValueTask.FromResult(runtime.Reorder(request.Ids, request.Before));
	}
}

/// <summary>Handles <see cref="PauseJobs" />.</summary>
public sealed class PauseJobsHandler(Runtime runtime) : IRequestHandler<PauseJobs, IReadOnlyList<Outcome>>
{
	/// <inheritdoc />
	public ValueTask<IReadOnlyList<Outcome>> Handle(PauseJobs request, CancellationToken ct)
	{
		return ValueTask.FromResult(runtime.PauseJobs(request.Jobs));
	}
}

/// <summary>Handles <see cref="ResumeJobs" />.</summary>
public sealed class ResumeJobsHandler(Runtime runtime) : IRequestHandler<ResumeJobs, IReadOnlyList<Outcome>>
{
	/// <inheritdoc />
	public ValueTask<IReadOnlyList<Outcome>> Handle(ResumeJobs request, CancellationToken ct)
	{
		return ValueTask.FromResult(runtime.ResumeJobs(request.Jobs));
	}
}

/// <summary>Handles <see cref="StopJobs" />.</summary>
public sealed class StopJobsHandler(Runtime runtime) : IRequestHandler<StopJobs, IReadOnlyList<Outcome>>
{
	/// <inheritdoc />
	public ValueTask<IReadOnlyList<Outcome>> Handle(StopJobs request, CancellationToken ct)
	{
		return ValueTask.FromResult(runtime.StopJobs(request.Jobs));
	}
}

/// <summary>Handles <see cref="DeleteJobs" />.</summary>
public sealed class DeleteJobsHandler(Runtime runtime) : IRequestHandler<DeleteJobs, IReadOnlyList<Outcome>>
{
	/// <inheritdoc />
	public async ValueTask<IReadOnlyList<Outcome>> Handle(DeleteJobs request, CancellationToken ct)
	{
		return await runtime.DeleteJobsAsync(request.Jobs).ConfigureAwait(false);
	}
}

/// <summary>Handles <see cref="ReorderJobs" />.</summary>
public sealed class ReorderJobsHandler(Runtime runtime) : IRequestHandler<ReorderJobs, Outcome>
{
	/// <inheritdoc />
	public ValueTask<Outcome> Handle(ReorderJobs request, CancellationToken ct)
	{
		return ValueTask.FromResult(runtime.ReorderJobs(request.Workflow, request.Ids, request.Before));
	}
}
