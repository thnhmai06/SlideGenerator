/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents.Tests
 * File: TextComposerIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideGenerator.Application.Generation.Logic;
using SlideGenerator.Infrastructure.Documents.Adapters.Presentations;
using SlideGenerator.Infrastructure.Documents.Services;
using Syncfusion.Presentation;
using Xunit;

namespace SlideGenerator.Infrastructure.Documents.Tests.Integration;

/// <summary>Filling a real text box keeps how the template formats its paragraphs.</summary>
[Trait("Category", "Integration")]
public sealed class ParagraphFormatIntegrationTests
{
	/// <summary>Alignment, level, spacing and list format of a paragraph are the template's after a save.</summary>
	[Fact]
	public void Compose_FormattedParagraph_KeepsItsFormat()
	{
		var paragraph = FillAndReopen(body =>
		{
			var source = body.AddParagraph("Name: {{name}}");
			source.ListFormat.Type = ListType.Bulleted;
			source.ListFormat.BulletCharacter = '*';
			source.HorizontalAlignment = HorizontalAlignmentType.Center;
			source.IndentLevelNumber = 2;
			source.LeftIndent = 40;
			source.FirstLineIndent = -20;
			source.SpaceBefore = 6;
			source.SpaceAfter = 8;
		}).Single();

		paragraph.Text.Should().Be("Name: Alice");
		paragraph.HorizontalAlignment.Should().Be(HorizontalAlignmentType.Center);
		paragraph.IndentLevelNumber.Should().Be(2);
		paragraph.LeftIndent.Should().Be(40);
		paragraph.FirstLineIndent.Should().Be(-20);
		paragraph.SpaceBefore.Should().Be(6);
		paragraph.SpaceAfter.Should().Be(8);
		paragraph.ListFormat.Type.Should().Be(ListType.Bulleted);
		paragraph.ListFormat.BulletCharacter.Should().Be('*');
	}

	/// <summary>Every paragraph a section repeats is formatted like the one it repeats.</summary>
	[Fact]
	public void Compose_RepeatedParagraph_EachCopyKeepsItsFormat()
	{
		var paragraphs = FillAndReopen(body =>
		{
			body.AddParagraph("{{#items}}");
			body.AddParagraph("{{.}}").HorizontalAlignment = HorizontalAlignmentType.Right;
			body.AddParagraph("{{/items}}");
		});

		paragraphs.Select(p => p.Text).Should().Equal("a", "b");
		paragraphs.Should().OnlyContain(p => p.HorizontalAlignment == HorizontalAlignmentType.Right);
	}

	private static List<IParagraph> FillAndReopen(Action<ITextBody> arrange)
	{
		using var file = new MemoryStream();
		using (var presentation = Presentation.Create())
		{
			var box = presentation.Slides.Add(SlideLayoutType.Blank).AddTextBox(0, 0, 400, 200);
			arrange(box.TextBody);

			new TextComposer(new MustacheEngine()).Compose(new SfShape(box),
				new Dictionary<string, string> { ["name"] = "Alice", ["items"] = "a,b" });
			presentation.Save(file);
		}

		file.Position = 0;
		return [.. ((IShape)Presentation.Open(file).Slides[0].Shapes[0]).TextBody.Paragraphs];
	}
}
