/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Generator.Tests
 * File: JobExecutorIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

using Xunit;

using SlideGenerator.Application.Cloud;
using SlideGenerator.Application.Documents.Presentations;
using SlideGenerator.Application.Documents.Templates;
using SlideGenerator.Application.Documents.Workbooks;
using SlideGenerator.Application.Generation;
using SlideGenerator.Application.Generation.Jobs;
using SlideGenerator.Application.Generation.Progress;
using SlideGenerator.Application.Images.Cropping;
using SlideGenerator.Application.Images.FaceDetection;
using SlideGenerator.Application.Images.Loading;
using SlideGenerator.Application.Settings;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Jobs;
using SlideGenerator.Domain.Generation.Requests;
using SlideGenerator.Domain.Images.Cropping;
using SlideGenerator.Domain.Recipes;
using SlideGenerator.Domain.Settings;
using SlideGenerator.Infrastructure.Cloud;
using SlideGenerator.Infrastructure.Documents;
using SlideGenerator.Infrastructure.Documents.Presentations;
using SlideGenerator.Infrastructure.Documents.Templates;
using SlideGenerator.Infrastructure.Documents.Workbooks;
using SlideGenerator.Infrastructure.Generation.Progress;
using SlideGenerator.Infrastructure.Images;
using SlideGenerator.Infrastructure.Images.Cropping;
using SlideGenerator.Infrastructure.Images.FaceDetection;
using SlideGenerator.Infrastructure.Images.Loading;
using SlideGenerator.Infrastructure.Settings;

namespace SlideGenerator.Infrastructure.Generation.Tests.Integration;

/// <summary>
///     Runs the real <see cref="JobExecutor" /> pipeline end to end against the
///     <c>Data.xlsx</c> / <c>Template.pptx</c> fixtures — real Syncfusion workbook/presentation I/O, no
///     mocked domain logic. Per AGENTS.md's "What NOT to unit test", the per-row pipeline requires a Syncfusion
///     license and real files, so this belongs here rather than in <c>Unit/</c>.
/// </summary>
/// <remarks>
///     Requires <c>SYNCFUSION_LICENSE_KEY</c> or a populated <c>.env</c> file — an unlicensed/trial
///     Syncfusion registration stamps a <c>"SyncfusionLicense"</c>-named watermark shape onto slide 1 on
///     every <c>output.Save()</c> call, which (since this job saves several times) eventually crashes
///     <c>Shapes.ToDictionary(...)</c> in <see cref="JobExecutor" /> with a duplicate-key
///     <see cref="ArgumentException" />. <c>SlideGenerator.Document.csproj</c> pins the
///     Syncfusion package versions rather than floating <c>"*"</c> for exactly this reason — verify the
///     pinned version still validates before bumping it.
/// </remarks>
[Trait("Category", "Integration")]
public sealed class JobExecutorIntegrationTests : IDisposable
{
    private static readonly string WorkbookPath =
        Path.GetFullPath(Path.Combine("fixtures", "data", "Data.xlsx"));

    private static readonly string TemplatePath =
        Path.GetFullPath(Path.Combine("fixtures", "data", "Template.pptx"));

    private static readonly string FallbackImagePath =
        Path.GetFullPath(Path.Combine("fixtures", "faces", "single", "f_0.jpg"));

    private readonly string _tempDir;

    /// <summary>Prepares a scratch output directory for the generated presentation.</summary>
    public JobExecutorIntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"slidegen-job-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
    }

    /// <summary>
    ///     Runs the full pipeline (create output → one pipeline per row: slide, text, images) against 3 real rows
    ///     of <c>Data.xlsx</c>, mapped onto <c>Template.pptx</c>'s <c>{{Provider}}</c>/<c>{{Type}}</c>/
    ///     <c>{{ShouldDownload}}</c>/<c>{{Url}}</c> placeholders (all nested inside PowerPoint groups) and
    ///     its grouped <c>Picture 7</c> image shape (filled from a local fallback image, so no
    ///     network/OpenCV involved). Asserts the job reaches <see cref="JobStatus.Complete" /> and the
    ///     output <c>.pptx</c> genuinely contains composed text and a real (non-degenerate) cropped image.
    /// </summary>
    /// <remarks>
    ///     Skips when <c>faces/single/f_0.jpg</c> hasn't been downloaded yet (it is not committed; the Image
    ///     tests' <c>FaceDatasetFixture</c> downloads it into <c>tests/fixtures/faces</c>), so the build can
    ///     succeed before any download has happened. Also skips when <c>SYNCFUSION_LICENSE_KEY</c> is unset —
    ///     unlicensed Syncfusion stamps a watermark shape that crashes the job executor, so the test cannot run
    ///     meaningfully (CI sets the env var to <c>'empty'</c> when the secret is absent).
    /// </remarks>
    [Fact(DisplayName = "INTEGRATION: full pipeline job generation against real fixtures")]
    public async Task RunAsync_RealFixtures_ProducesCompletedOutputWithComposedTextAndImage()
    {
        if (!File.Exists(FallbackImagePath))
            Assert.Skip("faces fixtures not downloaded — run the SlideGenerator.Image.Tests integration tests first");

        var licenseKey = Environment.GetEnvironmentVariable("SYNCFUSION_LICENSE_KEY");
        if (string.IsNullOrWhiteSpace(licenseKey) || licenseKey == "empty")
            Assert.Skip("SYNCFUSION_LICENSE_KEY not set — add the secret to run this integration test");

        var services = new ServiceCollection();
        services.AddDocumentServices();
        services.AddImageServices();
        // ponytail: the only RoiOption below is AnchorType.Image (center-crop), which never calls the face
        // detector, so a fake avoids paying for a real YuNet pool (native model load) just to satisfy DI.
        services.AddSingleton(Substitute.For<IFaceDetector>());
        await using var provider = services.BuildServiceProvider();

        // Wire up an ImageCache through the real factory (against a fresh temp folder), so the job's
        // FakeJobContext has a real cache to share even though this test only uses local fallback paths.
        var cacheFolder = Path.Combine(_tempDir, "cache");
        Directory.CreateDirectory(cacheFolder);
        var cache = new ImageCache(
            cacheFolder,
            Substitute.For<ICloudClient>(),
            provider.GetRequiredService<IImageLoader>(),
            Substitute.For<IHttpClientFactory>(),
            FakeSettingProvider(),
            NullLogger<ImageCache>.Instance);

        var executor = new JobExecutor(
            provider.GetRequiredService<IWorkbookOpener>(),
            provider.GetRequiredService<IPresentationOpener>(),
            provider.GetRequiredService<TextComposer>(),
            provider.GetRequiredService<ISmartCropper>(),
            provider.GetRequiredService<IImageLoader>(),
            Substitute.For<IEventBus>(),
            NullLogger<JobExecutor>.Instance);

        var outputPath = Path.Combine(_tempDir, "output.pptx");
        var spec = new JobSpecification(
            WorkbookPath,
            "Data",
            null,
            new IndexRangeFilter(1, 3),
            TemplatePath,
            1,
            [
                new TextInstruction(new HashSet<string> { "Provider" }, [new ColumnIdentifier("Provider")]),
                new TextInstruction(new HashSet<string> { "Type" }, [new ColumnIdentifier("Type")]),
                new TextInstruction(new HashSet<string> { "ShouldDownload" }, [new ColumnIdentifier("ShouldDownload")]),
                new TextInstruction(new HashSet<string> { "Url" }, [new ColumnIdentifier("Url")])
            ],
            [
                new ImageInstruction(
                    new HashSet<ShapeIdentifier> { new("Picture 7") },
                    [],
                    new ImageEditInstruction([new AnchorOption { Type = AnchorType.Image }]),
                    FallbackImagePath)
            ],
            outputPath);
        var initial = new JobSnapshot("req-1", 0, JobStatus.Pending, JobPhase.CreatingOutput, 0, spec,
            DateTimeOffset.UtcNow);

        var result = await executor.RunAsync(initial, new FakeJobContext(cache), TestContext.Current.CancellationToken);

        result.JobStatus.Should().Be(JobStatus.Complete);
        result.Phase.Should().Be(JobPhase.Done);
        result.CurrentIndex.Should().Be(3);
        File.Exists(outputPath).Should().BeTrue();

        using var output = await provider.GetRequiredService<IPresentationOpener>()
            .OpenPresentationReadOnlyAsync(new PresentationIdentifier(outputPath),
                TestContext.Current.CancellationToken);
        output.SlidesCount.Should().Be(3);

        var firstSlide = output.Slides.First();
        var shapes = firstSlide.Shapes.ToList();
        var allText = string.Concat(shapes.Select(s => s.DisplayText));
        allText.Should().NotContain("{{", "every Mustache placeholder must have been resolved");
        allText.Should().Contain("Google Drive", "row 1's Provider column must have been composed in");

        var pictureShape = shapes.FirstOrDefault(s => s.Identifier == new ShapeIdentifier("Picture 7"));
        pictureShape.Should().NotBeNull("the grouped image shape must be reachable by identifier");
        pictureShape.ImageData.Should().NotBeNullOrEmpty("the fallback image must have been cropped and assigned");
        pictureShape.Bounds.Width.Should().BeGreaterThan(50,
            "Bounds must report real pixel dimensions, not the near-zero value from the old EMU/points unit bug");
    }

    private static ISettingProvider FakeSettingProvider()
    {
        var provider = Substitute.For<ISettingProvider>();
        provider.Current.Returns(new Setting());
        return provider;
    }

    /// <summary>Minimal <see cref="IJobContext" /> — never resuming, never paused, records nothing.</summary>
    private sealed class FakeJobContext(ImageCache images) : IJobContext
    {
        public bool IsResume => false;

        public ILogger? Logger => null;

        public ImageCache Images => images;

        public Task ReportAsync(JobSnapshot state, bool durable = false, CancellationToken ct = default)
        {
            return Task.CompletedTask;
        }

        public void Publish(JobSnapshot state)
        {
        }

        public Task CheckpointAsync(CancellationToken ct)
        {
            return Task.CompletedTask;
        }
    }
}
