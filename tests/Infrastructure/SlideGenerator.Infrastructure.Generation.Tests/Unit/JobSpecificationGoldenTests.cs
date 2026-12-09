/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Generator.Tests
 * File: JobSpecificationGoldenTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Numerics;
using System.Text.Json;
using FluentAssertions;

using Xunit;

using SlideGenerator.Application.Generation;
using SlideGenerator.Application.Generation.Persistence;
using SlideGenerator.Application.Images.Cropping;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Requests;
using SlideGenerator.Domain.Images.Cropping;
using SlideGenerator.Domain.Recipes;
using SlideGenerator.Infrastructure.Generation.Persistence;
using SlideGenerator.Infrastructure.Images.Cropping;

namespace SlideGenerator.Infrastructure.Generation.Tests.Unit;

/// <summary>
///     Pins the stored JSON shape of the <c>Jobs</c> JSON columns (<c>UsedColumnsJson</c>,
///     <c>TextInstructionsJson</c>, <c>ImageInstructionsJson</c>) to golden files, so moving or renaming the job
///     types cannot change what crash-resume reads back.
/// </summary>
public sealed class JobSpecificationGoldenTests
{
    private static readonly string FallbackPath = Path.GetFullPath("golden-fallback.png");

    private static readonly IReadOnlySet<ColumnIdentifier> UsedColumns =
        new HashSet<ColumnIdentifier> { new("Name") };

    private static readonly IReadOnlyList<TextInstruction> TextInstructions =
        [new TextInstruction(new HashSet<string> { "{{Name}}" }, [new ColumnIdentifier("Name")])];

    private static readonly IReadOnlyList<ImageInstruction> ImageInstructions =
    [
        new ImageInstruction(
            new HashSet<ShapeIdentifier> { new("Photo") },
            [new ColumnIdentifier("Image")],
            new ImageEditInstruction(
            [
                new AnchorOption { Type = AnchorType.Eyes, Ratio = new Vector2(0.25f, 0.5f), Pivot = new Vector2(0.5f, 0.4f) },
                new InterestOption { Type = InterestType.High }
            ]),
            FallbackPath)
    ];

    /// <summary>Each JSON column serializes exactly to its golden file and reads back to the same JSON.</summary>
    [Fact]
    public void Serialize_JobColumns_MatchGoldenAndRoundTrip()
    {
        Check("job-used-columns.json", UsedColumns);
        Check("job-text-instructions.json", TextInstructions);
        Check("job-image-instructions.json", ImageInstructions);
    }

    private static void Check<T>(string name, T value)
    {
        var json = JsonSerializer.Serialize(value, JobSpecificationJson.Options)
            .Replace(JsonSerializer.Serialize(FallbackPath)[1..^1], "{FALLBACK}", StringComparison.Ordinal);
        var golden = ReadGolden(name, json);
        json.Should().Be(golden);

        var back = JsonSerializer.Deserialize<T>(
            golden.Replace("{FALLBACK}", JsonSerializer.Serialize(FallbackPath)[1..^1], StringComparison.Ordinal),
            JobSpecificationJson.Options);
        JsonSerializer.Serialize(back, JobSpecificationJson.Options)
            .Replace(JsonSerializer.Serialize(FallbackPath)[1..^1], "{FALLBACK}", StringComparison.Ordinal)
            .Should().Be(golden);
    }

    private static string ReadGolden(string name, string actual)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SlideGenerator.slnx"))) dir = dir.Parent;
        var path = Path.Combine(dir!.FullName, "tests", "fixtures", "golden", name);
        if (Environment.GetEnvironmentVariable("UPDATE_GOLDEN") == "1") File.WriteAllText(path, actual);
        return File.ReadAllText(path);
    }
}
