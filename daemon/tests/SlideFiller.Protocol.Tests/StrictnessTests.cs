/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol.Tests
 * File: StrictnessTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using FluentAssertions;
using SlideFiller.Domain.Settings;
using SlideFiller.Protocol.Contract;
using Xunit;

namespace SlideFiller.Protocol.Tests;

/// <summary>What the daemon refuses to read, and what it lets pass.</summary>
public sealed class StrictnessTests
{
	/// <summary>A body that lacks a required field, or holds a value of the wrong kind, is not read.</summary>
	[Theory]
	[InlineData("run.pause", "{}")]
	[InlineData("run.pause", """{"runs": null}""")]
	[InlineData("run.reorder", """{"runs": []}""")]
	[InlineData("run.worksheet.pause", """{"worksheets": [{"run": "w", "worksheet": "j"}]}""")]
	[InlineData("document.workbook.summarize", """{"password": "p"}""")]
	[InlineData("document.workbook.previewRows", """{"workbook": {"path": "/a"}, "worksheet": "a"}""")]
	[InlineData("document.workbook.previewRows",
		"""{"workbook": {"path": "/a"}, "worksheet": "a", "rowFilter": {"mode": "IndexRange", "start": 1}}""")]
	[InlineData("document.workbook.previewRows",
		"""{"workbook": {"path": "/a"}, "worksheet": "a", "rowFilter": {"mode": "Some"}}""")]
	[InlineData("document.workbook.previewRows",
		"""{"workbook": {"path": "/a"}, "worksheet": "a", "rowFilter": {}}""")]
	[InlineData("generation.run",
		"""{"name": "n", "saveFolder": "/o", "presentationType": 1, "allowLocalPaths": true, "recipe": {"mappings": []}}""")]
	[InlineData("generation.run",
		"""{"name": "n", "saveFolder": "/o", "presentationType": "Pptx", "allowLocalPaths": true, "recipe": {"mappings": [{"sources": [], "template": {"path": "/a", "slide": 1}, "texts": [], "images": []}]}}""")]
	public void Request_Broken_IsRefused(string message, string body)
	{
		var read = () => JsonSerializer.Deserialize(body, MessageCatalog.Requests[message].Request, ProtocolJson.Options);

		read.Should().Throw<Exception>().Which.Should().Match(e => e is JsonException || e is NotSupportedException);
	}

	/// <summary>An unknown field of a settings change is refused on every level.</summary>
	[Theory]
	[InlineData("""{"theme": "dark"}""")]
	[InlineData("""{"network": {"proxy": {"port": 1}}}""")]
	public void SettingsUpdate_UnknownField_IsRefused(string body)
	{
		var read = () => JsonSerializer.Deserialize<SettingPatch>(body, ProtocolJson.Options);

		read.Should().Throw<JsonException>();
	}

	/// <summary>Elsewhere an unknown field is ignored.</summary>
	[Fact]
	public void Request_UnknownField_IsIgnored()
	{
		var read = JsonSerializer.Deserialize<TemplatePath>("""{"path": "/a", "extra": 1}""", ProtocolJson.Options);

		read.Should().Be(new TemplatePath("/a"));
	}

	/// <summary>A discriminator may stand after the fields it tells apart.</summary>
	[Fact]
	public void RowFilter_ModeLast_IsRead()
	{
		var read = JsonSerializer.Deserialize<RowFilter>("""{"start": 2, "end": 3, "mode": "IndexRange"}""",
			ProtocolJson.Options);

		read.Should().Be(new IndexRangeFilter(2, 3));
	}

	/// <summary>A client reads a problem it does not know as its type and its sentence.</summary>
	[Fact]
	public void Problem_OfUnknownType_KeepsTypeAndMessage()
	{
		var read = JsonSerializer.Deserialize<Problem>("""{"type": "Disk.Full", "message": "Full.", "free": 0}""",
			ProtocolJson.Options);

		read.Should().Be(new PlainProblem("Disk.Full", "Full."));
	}
}
