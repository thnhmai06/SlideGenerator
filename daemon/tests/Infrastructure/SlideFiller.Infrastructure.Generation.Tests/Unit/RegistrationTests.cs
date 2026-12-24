/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Generation.Tests
 * File: RegistrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Concurrent;
using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Generation.Logic;
using Xunit;

namespace SlideFiller.Infrastructure.Generation.Tests.Unit;

/// <summary>Tests the services <see cref="Registration" /> adds.</summary>
public sealed class RegistrationTests
{
	/// <summary>A download address may hold a token, so a request of the download client writes nothing to the log.</summary>
	[Fact]
	public async Task DownloadClient_Request_LogsNothing()
	{
		var log = new CapturingProvider();
		var services = new ServiceCollection();
		services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(log));
		services.AddGenerationServices();
		// Answers without a network, and without the settings the real handler reads.
		services.Configure<HttpClientFactoryOptions>(HttpClients.Download, options =>
		{
			options.HttpMessageHandlerBuilderActions.Clear();
			options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = new OkHandler());
		});
		await using var provider = services.BuildServiceProvider();

		using var http = provider.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClients.Download);
		using var response = await http.GetAsync("https://example.test/file?token=secret",
			TestContext.Current.CancellationToken);

		log.Lines.Should().BeEmpty();
	}

	private sealed class OkHandler : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
			CancellationToken cancellationToken)
		{
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
		}
	}

	private sealed class CapturingProvider : ILoggerProvider, ILogger
	{
		public ConcurrentQueue<string> Lines { get; } = new();

		public ILogger CreateLogger(string categoryName)
		{
			return this;
		}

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
			Lines.Enqueue(formatter(state, exception));
		}

		public void Dispose()
		{
		}
	}
}
