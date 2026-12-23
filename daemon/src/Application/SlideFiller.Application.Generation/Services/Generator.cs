/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: Generator.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Shared;

namespace SlideFiller.Application.Generation.Services;

/// <summary>Starts the run of a request that nothing blocks.</summary>
public interface IGenerator
{
	/// <summary>Compiles a request again and starts its run.</summary>
	/// <param name="request">What the user asks for.</param>
	/// <returns>The new run, or <see cref="CompileFailed" /> with what is in the way.</returns>
	Task<Result<GenerationRun>> RunAsync(GenerationRequest request);
}

/// <inheritdoc cref="IGenerator" />
internal sealed class Generator(
	ICompiler compiler,
	Runtime runtime,
	GenerationWorkflowFactory factory,
	ILogger<Generator> logger) : IGenerator
{
	private readonly SemaphoreSlim _runLock = new(1, 1);

	/// <inheritdoc />
	public async Task<Result<GenerationRun>> RunAsync(GenerationRequest request)
	{
		// From the check of the output names until the run owns them, no other run may be checked.
		await _runLock.WaitAsync().ConfigureAwait(false);
		try
		{
			var compiled = await compiler.CompileAsync(request).ConfigureAwait(false);
			if (compiled.Count == 0 || compiled.Any(job => job.Problems.Count > 0))
				return new CompileFailed(compiled);

			var outputs = PlanOutputs(request, compiled);
			var workflow = await runtime.StartAsync(factory.Create(new GenerationInput(request, outputs)))
				.ConfigureAwait(false);
			logger.LogInformation("Request started | WorkflowId: {WorkflowId} | Jobs: {Count}", workflow.Id,
				outputs.Count);
			return new GenerationRun(workflow.Id);
		}
		finally
		{
			_runLock.Release();
		}
	}

	private static IReadOnlyList<OutputPlan> PlanOutputs(GenerationRequest request,
		IReadOnlyList<CompiledJob> compiled)
	{
		var chosen = request.Recipe.Mappings
			.SelectMany(mapping => mapping.Sources.Select(source => (Mapping: mapping, Source: source)));
		var workbooks = new Dictionary<(string, string?), Guid>();

		return
		[
			.. chosen.Zip(compiled).Where(pair => pair.Second.Records != 0).Select(pair =>
			{
				var ((mapping, source), job) = pair;
				var key = (source.Workbook.Path.ToUpperInvariant(), source.Workbook.Password);
				if (!workbooks.TryGetValue(key, out var workbook)) workbooks[key] = workbook = Guid.CreateVersion7();

				return new OutputPlan(source, mapping.Template, mapping.Texts, mapping.Images, job.Output,
					request.AllowLocalPaths) { WorkbookId = workbook, FillComments = request.FillComments };
			})
		];
	}
}
