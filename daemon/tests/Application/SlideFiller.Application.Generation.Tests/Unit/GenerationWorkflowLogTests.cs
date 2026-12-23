/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation.Tests
 * File: GenerationWorkflowLogTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SlideFiller.Application.Cloud.Ports;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Generation.Models;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Application.Images.Services;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Application.Workflows.Models;
using SlideFiller.Application.Workflows.Ports;
using SlideFiller.Application.Workflows.Services;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Documents.Presentations;
using Xunit;

namespace SlideFiller.Application.Generation.Tests.Unit;

/// <summary>What a generation workflow writes to the log of its own run.</summary>
public sealed class GenerationWorkflowLogTests
{
	/// <summary>
	///     The cache folder that cannot be removed is reported in the workflow's log, which is where a client reads it;
	///     the cache has no system logger to send it to.
	/// </summary>
	[Fact]
	public async Task OnFinished_CacheFolderCannotBeRemoved_WarnsInTheWorkflowLog()
	{
		var files = Substitute.For<IFileStore>();
		files.DirectoryExists(Arg.Any<string>()).Returns(true);
		files.When(f => f.DeleteDirectory(Arg.Any<string>(), Arg.Any<bool>())).Do(_ => throw new IOException("busy"));
		var workspace = Substitute.For<IWorkspace>();
		workspace.TempRoot.Returns(Path.Combine(Path.GetTempPath(), "sg-workflow-log-tests"));
		var caches = new ImageCacheFactory(files, Substitute.For<ICloudClient>(), Substitute.For<IImageLoader>(),
			Substitute.For<IHttpClientFactory>(), Substitute.For<ISettingProvider>(), workspace);
		var services = new SlideServices(Substitute.For<IWorkbookService>(), Substitute.For<IPresentationService>(),
			files, new TextComposer(Substitute.For<ITemplateEngine>()), Substitute.For<ICropper>(),
			Substitute.For<IImageLoader>(), Substitute.For<IEventPublisher>());
		var codec = Substitute.For<IStateCodec>();
		codec.Write(Arg.Any<GenerationInput>()).Returns("{}");
		var factory = new GenerationWorkflowFactory(codec, services, caches);
		var log = new RecordingLoggerFactory();
		var context = new WorkflowContext(TimeProvider.System, Substitute.For<IWorkflowStore>(), codec,
			Substitute.For<IEventPublisher>(), new JobGate(() => 5), _ => log, _ => { });
		var runtime = new Runtime(context, [factory], NullLogger<Runtime>.Instance);

		var workflow = await runtime.StartAsync(
			factory.Create(new GenerationInput(new Request(new Recipe([]), "t", PresentationType.Pptx, Path.GetTempPath()), [])));
		await workflow.WaitIdleAsync().WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

		log.Warnings.Should().ContainSingle().Which.Should().Contain("Failed to remove image cache folder");
	}

	/// <summary>A logger factory that keeps the warnings.</summary>
	private sealed class RecordingLoggerFactory : ILoggerFactory
	{
		private readonly List<string> _warnings = [];

		public IReadOnlyList<string> Warnings
		{
			get
			{
				lock (_warnings)
				{
					return [.. _warnings];
				}
			}
		}

		public void Dispose()
		{
		}

		public void AddProvider(ILoggerProvider provider)
		{
		}

		public ILogger CreateLogger(string categoryName)
		{
			return new Recorder(_warnings);
		}

		private sealed class Recorder(List<string> warnings) : ILogger
		{
			public IDisposable? BeginScope<TState>(TState state) where TState : notnull
			{
				return null;
			}

			public bool IsEnabled(LogLevel logLevel)
			{
				return true;
			}

			public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
				Func<TState, Exception?, string> formatter)
			{
				if (logLevel != LogLevel.Warning) return;

				lock (warnings)
				{
					warnings.Add(formatter(state, exception));
				}
			}
		}
	}
}