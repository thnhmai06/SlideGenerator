/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Workflows.Tests
 * File: SlideJobResumeIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Data.Sqlite;
using SlideGenerator.Application.Generation.Logic;
using SlideGenerator.Application.Generation.Services;
using SlideGenerator.Application.Workflows.Services;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Workflows.Control;
using SlideGenerator.Domain.Workflows.Jobs;
using SlideGenerator.Domain.Workflows.Workflows;
using Xunit;

namespace SlideGenerator.Infrastructure.Workflows.Tests.Integration;

/// <summary>
///     How a resumed <see cref="SlideJob" /> treats its working file, its output file and a changed source. Each test
///     runs a job part-way, pauses it, rewrites the persisted state, then recovers and resumes it in a new runtime.
/// </summary>
public sealed class SlideJobResumeIntegrationTests
{
	private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(90);

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>A Generating job whose working file is gone fails and leaves the existing output file alone.</summary>
	[Fact(DisplayName = "INTEGRATION: Resume_GeneratingWithoutPartial_FailsAndKeepsOldOutput")]
	public async Task Resume_GeneratingWithoutPartial_FailsAndKeepsOldOutput()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var first = new WorkflowTestHarness();
		var (id, output, partial, _) = await PauseAfterFirstRowAsync(first);
		File.Delete(partial);
		await File.WriteAllTextAsync(output, "old result", Ct);

		await using var second = await RecoverAsync(first);
		var recovered = Find(second, id);
		(await recovered.ResumeAsync()).Should().Be(ControlOutcome.Done);
		await WorkflowTestHarness.WaitForStatusAsync(recovered, WorkflowStatus.Failed, TestTimeout, Ct);

		recovered.Slides[0].Status.Should().Be(JobStatus.Failed);
		(await File.ReadAllTextAsync(output, Ct)).Should().Be("old result");
	}

	/// <summary>A job restored in Committing moves its working file onto the output and completes.</summary>
	[Fact(DisplayName = "INTEGRATION: Resume_CommittingWithPartial_ReplacesOutputAndCompletes")]
	public async Task Resume_CommittingWithPartial_ReplacesOutputAndCompletes()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var first = new WorkflowTestHarness();
		var (id, output, partial, state) = await PauseAfterFirstRowAsync(first);
		var savedRows = await first.TextsOfAsync(partial, Ct);
		await File.WriteAllTextAsync(output, "old result", Ct);
		await SetStateAsync(first, state with { Phase = GenerationPhase.Committing });

		await using var second = await RecoverAsync(first);
		var recovered = Find(second, id);
		(await recovered.ResumeAsync()).Should().Be(ControlOutcome.Done);
		await WorkflowTestHarness.WaitForStatusAsync(recovered, WorkflowStatus.Complete, TestTimeout, Ct);

		recovered.Slides[0].State.Phase.Should().Be(GenerationPhase.Done);
		File.Exists(partial).Should().BeFalse();
		var committed = await second.TextsOfAsync(output, Ct);
		committed.Should().HaveCount(state.CurrentRow).And.Equal(savedRows);
		var uninterrupted = second.BuildSpec();
		var reference = await second.StartAsync([uninterrupted], "reference");
		await reference.WaitIdleAsync().WaitAsync(TestTimeout, Ct);
		committed.Should().Equal((await second.TextsOfAsync(uninterrupted.OutputPath, Ct)).Take(committed.Count));
	}

	/// <summary>A source whose row count differs from the one the job started with fails the job.</summary>
	[Fact(DisplayName = "INTEGRATION: Resume_SourceRowCountChanged_FailsWithMessage")]
	public async Task Resume_SourceRowCountChanged_FailsWithMessage()
	{
		if (!WorkflowTestHarness.HasLicense())
			Assert.Skip("SYNCFUSION_LICENSE_KEY not set: add the secret to run this integration test");

		await using var first = new WorkflowTestHarness();
		var (id, _, _, state) = await PauseAfterFirstRowAsync(first);
		await SetStateAsync(first, state with { TotalRows = 999 });

		await using var second = await RecoverAsync(first);
		var recovered = Find(second, id);
		(await recovered.ResumeAsync()).Should().Be(ControlOutcome.Done);
		await WorkflowTestHarness.WaitForStatusAsync(recovered, WorkflowStatus.Failed, TestTimeout, Ct);

		recovered.Slides[0].Status.Should().Be(JobStatus.Failed);
		second.ReadLog(id).Should().Contain("stop this job and start the recipe again");
	}

	/// <summary>Runs a job until it saved a row, then shuts the runtime down (pausing it).</summary>
	private static async Task<(WorkflowId Id, string Output, string Partial, SlideJobState State)>
		PauseAfterFirstRowAsync(WorkflowTestHarness harness)
	{
		var workflow = await harness.StartAsync([harness.BuildSpec()], "resume");
		var output = workflow.Slides[0].Output.OutputPath;
		await WorkflowTestHarness.WaitUntilAsync(() => workflow.Slides[0].State.CurrentRow >= 1, TestTimeout,
			"the job saved a row", Ct);
		await harness.Runtime.ShutdownAsync();

		var all = await harness.Store.LoadAllAsync();
		var state = harness.Codec.Read<SlideJobState>(all.Single().Jobs.Single().State);
		return (workflow.Id, output, JobOutput.GetPartialPath(output), state);
	}

	/// <summary>Replaces the persisted job state, as a crash at that point would have left it.</summary>
	private static async Task SetStateAsync(WorkflowTestHarness harness, SlideJobState state)
	{
		var connectionString = new SqliteConnectionStringBuilder { DataSource = harness.DbPath }.ConnectionString;
		await using var conn = new SqliteConnection(connectionString);
		await conn.OpenAsync(Ct);
		await using var command = conn.CreateCommand();
		command.CommandText = "UPDATE Jobs SET State = $state";
		command.Parameters.AddWithValue("$state", harness.Codec.Write(state));
		await command.ExecuteNonQueryAsync(Ct);
	}

	private static async Task<WorkflowTestHarness> RecoverAsync(WorkflowTestHarness previous)
	{
		await previous.ForceRunningRowsAsync(Ct);
		var second = WorkflowTestHarness.OpenRecoveredOn(previous);
		await second.Runtime.RecoverAsync(Ct);
		return second;
	}

	private static GenerationWorkflow Find(WorkflowTestHarness harness, WorkflowId id)
	{
		return harness.Runtime.Find(id).Should().BeOfType<GenerationWorkflow>().Subject;
	}
}