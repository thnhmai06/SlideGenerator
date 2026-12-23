/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol.Tests
 * File: GoldenTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using SlideFiller.Protocol.Contract;
using Xunit;

namespace SlideFiller.Protocol.Tests;

/// <summary>Pins the JSON of everything on the wire against the examples under <c>fixtures/protocol</c>.</summary>
public sealed class GoldenTests
{
	/// <summary>Every example file reads into its types and writes back as the same text.</summary>
	[Theory]
	[InlineData("requests")]
	[InlineData("replies")]
	[InlineData("events")]
	[InlineData("problems")]
	[InlineData("contents")]
	[InlineData("log-lines")]
	[InlineData("row-filters")]
	[InlineData("crops")]
	public void Json_ReadAndWritten_IsTheExample(string file)
	{
		var text = Read(file);
		var written = new JsonObject();
		foreach (var (key, example) in JsonNode.Parse(text)!.AsObject())
		{
			var type = TypeOf(file, Name(key));
			var value = JsonSerializer.Deserialize(example!.ToJsonString(), type, WireJson.Options);
			written[key] = JsonSerializer.SerializeToNode(value, type, WireJson.Options);
		}

		var indented = new JsonSerializerOptions(WireJson.Options) { WriteIndented = true, NewLine = "\n" };
		(written.ToJsonString(indented) + "\n").Should().Be(text);
	}

	/// <summary>Every name of the catalog and of the tables has an example, and no example is left over.</summary>
	[Fact]
	public void Examples_CoverEveryName()
	{
		Names("requests").Should().BeEquivalentTo(WireCatalog.Requests.Keys);
		Names("replies").Should().BeEquivalentTo(WireCatalog.Requests.Keys);
		Names("events").Should().BeEquivalentTo(WireCatalog.Events.Keys);
		Names("problems").Should().BeEquivalentTo(WireNames.Problems.Keys);
		Names("contents").Should().BeEquivalentTo(WireNames.Contents.Keys);
	}

	/// <summary>The catalog holds the whole contract.</summary>
	[Fact]
	public void Catalog_HoldsEveryMessage()
	{
		WireCatalog.Requests.Should().HaveCount(25);
		WireCatalog.Events.Should().HaveCount(14);
	}

	internal static string Read(string file)
	{
		return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "protocol", $"{file}.json"))
			.ReplaceLineEndings("\n");
	}

	private static IEnumerable<string> Names(string file)
	{
		return JsonNode.Parse(Read(file))!.AsObject().Select(entry => Name(entry.Key)).Distinct();
	}

	private static string Name(string key)
	{
		return key.Split(" (")[0];
	}

	private static Type TypeOf(string file, string name)
	{
		return file switch
		{
			"requests" => WireCatalog.Requests[name].Request,
			"replies" => WireCatalog.Requests[name].Reply,
			"events" => WireCatalog.Events[name],
			"problems" => typeof(Problem),
			"contents" => typeof(LogContent),
			"log-lines" => name == nameof(LogLine) ? typeof(LogLine) : typeof(SystemLine),
			"row-filters" => typeof(RowFilter),
			_ => typeof(Crop)
		};
	}
}
