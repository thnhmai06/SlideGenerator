/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Generation.Tests
 * File: RecipeGoldenTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using FluentAssertions;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Infrastructure.Generation.Serialization;
using Xunit;

namespace SlideFiller.Infrastructure.Generation.Tests.Unit;

/// <summary>
///     Pins the stored JSON shape of a recipe  to a
///     golden file, so moving or renaming the recipe types cannot change what is already stored.
/// </summary>
public sealed class RecipeGoldenTests
{
	private const string GoldenName = "recipe.json";

	private static readonly string WorkbookPath = Path.GetFullPath("golden-data.xlsx");
	private static readonly string PresentationPath = Path.GetFullPath("golden-template.pptx");
	private static readonly string FallbackPath = Path.GetFullPath("golden-fallback.png");

	/// <summary>Returns a recipe that uses every row filter and every ROI option variant.</summary>
	private static Recipe Sample()
	{
		var workbook = new WorkbookIdentifier(WorkbookPath);
		var presentation = new PresentationIdentifier(PresentationPath);
		ImageInstruction image = new(
			new HashSet<ShapeIdentifier> { new("Photo") },
			[new ColumnIdentifier("Image")],
			new ImageEditInstruction(
			[
				new AnchorOption
					{ Type = AnchorType.Face, Ratio = new Vector2(0.25f, 0.5f), Pivot = new Vector2(0.5f, 0.4f) },
				new InterestOption { Type = InterestType.Entropy }
			]),
			FallbackPath);
		return new Recipe(
		[
			new Mapping(
				[
					new WorksheetSource(workbook, new WorksheetIdentifier("All")),
					new WorksheetSource(workbook, new WorksheetIdentifier("Range"),
						new HashSet<ColumnIdentifier> { new("Name") }, new IndexRangeFilter(2, 5)),
					new WorksheetSource(workbook, new WorksheetIdentifier("Block"), null,
						new PartitionBlockFilter(1, 3)),
					new WorksheetSource(workbook, new WorksheetIdentifier("Explicit"), null, new AllRowFilter())
				],
				new PresentationSource(presentation, new SlideIdentifier(2)),
				[new TextInstruction(new HashSet<string> { "{{Name}}" }, [new ColumnIdentifier("Name")])],
				[image],
				true)
		]);
	}

	/// <summary>Serializing the sample recipe produces exactly the golden JSON.</summary>
	[Fact]
	public void Serialize_SampleRecipe_MatchesGolden()
	{
		var json = Golden.Tokenize(
			JsonSerializer.Serialize(Sample(), RecipeJson.Options),
			(WorkbookPath, "{WORKBOOK}"), (PresentationPath, "{PRESENTATION}"), (FallbackPath, "{FALLBACK}"));

		json.Should().Be(Golden.Read(GoldenName, json));
	}

	/// <summary>The golden JSON deserializes to a recipe that serializes back to the same JSON.</summary>
	[Fact]
	public void Deserialize_Golden_RoundTrips()
	{
		var golden = Golden.Read(GoldenName, null);
		var json = Golden.Detokenize(golden,
			(WorkbookPath, "{WORKBOOK}"), (PresentationPath, "{PRESENTATION}"), (FallbackPath, "{FALLBACK}"));

		var recipe = JsonSerializer.Deserialize<Recipe>(json, RecipeJson.Options);

		Golden.Tokenize(JsonSerializer.Serialize(recipe, RecipeJson.Options),
				(WorkbookPath, "{WORKBOOK}"), (PresentationPath, "{PRESENTATION}"), (FallbackPath, "{FALLBACK}"))
			.Should().Be(golden);
	}

	/// <summary>
	///     A ROI option in the lossy legacy shape (written before ROI options had a converter) reads as the option
	///     with its default values instead of failing the whole recipe.
	/// </summary>
	[Fact]
	public void Deserialize_LegacyRoiOption_ReadsDefaults()
	{
		var options = JsonSerializer.Deserialize<List<RoiOption>>(
			"""[{"mode":"Anchor"},{"mode":"Interest"}]""", RecipeJson.Options);

		options.Should().Equal(new AnchorOption(), new InterestOption());
	}

	/// <summary>A row filter with a missing member reads it as 0, and one with a mistyped member is rejected as invalid JSON.</summary>
	[Fact]
	public void Deserialize_RowFilterWithMissingOrMistypedMember_DefaultsOrThrowsJsonException()
	{
		var missing =
			JsonSerializer.Deserialize<RowFilter>("""{"mode":"IndexRange"}""", RecipeJson.Options);
		var act = () => JsonSerializer.Deserialize<RowFilter>("""{"mode":"IndexRange","start":"x"}""",
			RecipeJson.Options);

		missing.Should().Be(new IndexRangeFilter(0, 0));
		act.Should().Throw<JsonException>();
	}
}

/// <summary>Reads (and, with <c>UPDATE_GOLDEN=1</c>, writes) golden files under <c>tests/fixtures/golden</c>.</summary>
internal static class RecipeJson
{
	public static readonly JsonSerializerOptions Options = new()
	{
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
		Converters =
		{
			new JsonStringEnumConverter(), new ReadOnlySetJsonConverterFactory(), new RoiOptionJsonConverter(),
			new RowFilterJsonConverter(), new ImageEditInstructionJsonConverter()
		},
		TypeInfoResolver = new DefaultJsonTypeInfoResolver
			{ Modifiers = { ImageEditInstructionJsonConverter.ConfigureModel } }
	};
}

internal static class Golden
{
	/// <summary>Gets the golden file content; writes <paramref name="actual" /> first when updating.</summary>
	public static string Read(string name, string? actual)
	{
		var dir = Path.Combine(RepositoryRoot(), "tests", "fixtures", "golden");
		var path = Path.Combine(dir, name);
		if (actual is not null && Environment.GetEnvironmentVariable("UPDATE_GOLDEN") == "1")
		{
			Directory.CreateDirectory(dir);
			File.WriteAllText(path, actual);
		}

		return JsonNode.Parse(File.ReadAllText(path))!
			.ToJsonString(); // whitespace-insensitive: fixtures may be indented
	}

	/// <summary>Replaces machine-specific values (JSON-escaped) with tokens.</summary>
	public static string Tokenize(string json, params (string Value, string Token)[] map)
	{
		foreach (var (value, token) in map) json = json.Replace(Escape(value), token, StringComparison.Ordinal);
		return json;
	}

	/// <summary>Replaces tokens with machine-specific values (JSON-escaped).</summary>
	public static string Detokenize(string json, params (string Value, string Token)[] map)
	{
		foreach (var (value, token) in map) json = json.Replace(token, Escape(value), StringComparison.Ordinal);
		return json;
	}

	private static string Escape(string value)
	{
		return JsonSerializer.Serialize(value)[1..^1];
	}

	private static string RepositoryRoot()
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SlideFiller.slnx"))) dir = dir.Parent;
		return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
	}
}