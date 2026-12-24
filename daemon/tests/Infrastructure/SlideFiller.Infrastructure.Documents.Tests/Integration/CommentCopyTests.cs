/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: CommentCopyTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using FluentAssertions;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Infrastructure.Documents.Services;
using Xunit;

namespace SlideFiller.Infrastructure.Documents.Tests.Integration;

/// <summary>Comments are notes among the authors of a template: the slides made from it have none.</summary>
[Trait("Category", "Integration")]
public sealed class CommentCopyTests : IDisposable
{
	private readonly string _folder = Directory.CreateTempSubdirectory("sg-comments-").FullName;
	private readonly MustacheEngine _engine = new();
	private readonly OpenXmlPresentationService _service;

	/// <summary>Creates the service under test.</summary>
	public CommentCopyTests()
	{
		_service = new OpenXmlPresentationService(_engine);
	}

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <inheritdoc />
	public void Dispose()
	{
		Directory.Delete(_folder, true);
	}

	/// <summary>A copy has no comment, nothing that points to one, and the file no longer names who wrote them.</summary>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task AddSlide_CommentedSlide_LeavesTheCommentsOut(bool modern)
	{
		var template = Template(modern ? CommentedTemplate.AddModern : CommentedTemplate.AddClassic);

		var output = await Generate(template);

		using var file = PresentationDocument.Open(output, false);
		var slides = CommentedTemplate.Slides(file);
		slides.Should().HaveCount(3);
		foreach (var (_, slide) in slides)
		{
			slide.Parts.Should().NotContain(pair => pair.OpenXmlPart is SlideCommentsPart
				|| pair.OpenXmlPart is PowerPointCommentPart);
			slide.Slide!.Descendants().Should().NotContain(element => element.LocalName == "commentRel");
		}

		file.PresentationPart!.Parts.Should().NotContain(pair => pair.OpenXmlPart is CommentAuthorsPart
			|| pair.OpenXmlPart is PowerPointAuthorsPart);
		Errors(file).Should().BeSubsetOf(Errors(template));
	}

	/// <summary>Placeholders in comments are not offered: nothing would fill them.</summary>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task SummarizePresentationAsync_CommentedSlide_IgnoresTheComments(bool modern)
	{
		var template = Template(modern ? CommentedTemplate.AddModern : CommentedTemplate.AddClassic);

		var summary = (await _service.SummarizePresentationAsync(new PresentationIdentifier(template), Ct)).Require();

		summary.Slides[0].Placeholders.Concat(summary.Slides[0].NotePlaceholders).Should().NotContain("unbound");
	}

	/// <summary>On the slide and in its notes, only the placeholders that have a value are replaced.</summary>
	[Fact]
	public async Task Compose_SlideAndNotes_KeepsUnboundPlaceholders()
	{
		var composer = new TextComposer(_engine);
		var values = new Dictionary<string, string> { ["Type"] = "Photo", ["speech"] = "" };
		var texts = new List<(string Before, string After)>();

		foreach (var (file, _) in new[] { ("Template.pptx", 0), ("Layouts.pptx", 0) })
		{
			using var presentation = (await _service.OpenPresentationAsync(
				new PresentationIdentifier(Path.Combine("fixtures", "data", file)), Ct)).Require();
			var slide = presentation.Slides.First();
			foreach (var box in slide.Notes is { } notes ? slide.TextBoxes.Append(notes) : slide.TextBoxes)
			{
				var before = box.DisplayText;
				composer.Compose(box, values);
				texts.Add((before, box.DisplayText));
			}
		}

		texts.Should().Contain(text => text.Before.Contains("{{{Provider}}}") && text.After.Contains("{{{Provider}}}")
			&& text.After.Contains("Photo") && !text.After.Contains("{{{Type}}}"));
		texts.Should().Contain(text => text.Before.Contains("{{speech}}") && !text.After.Contains("{{speech}}"));
	}

	private static List<string> Errors(string path)
	{
		using var file = PresentationDocument.Open(path, false);
		return Errors(file);
	}

	private static List<string> Errors(PresentationDocument file)
	{
		return new OpenXmlValidator(FileFormatVersions.Microsoft365).Validate(file, Ct)
			.Select(error => error.Description)
			.ToList();
	}

	private string Template(Action<PresentationDocument> comment)
	{
		var path = Path.Combine(_folder, $"template-{Guid.NewGuid():N}.pptx");
		File.Copy(Path.Combine("fixtures", "data", "Layouts.pptx"), path);
		using var file = PresentationDocument.Open(path, true);
		comment(file);
		file.Save();
		return path;
	}

	// Three copies of the first template slide, saved in between as a job does.
	private async Task<string> Generate(string template)
	{
		var output = Path.Combine(_folder, "output.pptx");
		File.Copy(template, output, true);
		using var source = (await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(template), Ct))
			.Require();
		using var presentation = (await _service.OpenPresentationAsync(new PresentationIdentifier(output), Ct))
			.Require();
		while (presentation.SlideCount > 0) presentation.RemoveSlideAt(presentation.SlideCount - 1);
		for (var i = 0; i < 3; i++)
		{
			presentation.AddSlide(source.Slides.First());
			presentation.Save();
		}

		return output;
	}
}
