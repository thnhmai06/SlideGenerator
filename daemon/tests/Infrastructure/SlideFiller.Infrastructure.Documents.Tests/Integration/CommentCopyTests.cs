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
using P = DocumentFormat.OpenXml.Presentation;
using P15 = DocumentFormat.OpenXml.Office2013.PowerPoint;
using P188 = DocumentFormat.OpenXml.Office2021.PowerPoint.Comment;

namespace SlideFiller.Infrastructure.Documents.Tests.Integration;

/// <summary>Verifies the comments of the slides made from a commented template slide.</summary>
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

	/// <summary>Every copy gets the classic comments, numbered apart, the reply still answering its parent.</summary>
	[Fact]
	public async Task AddSlide_ClassicComments_AreNumberedForEachCopy()
	{
		var template = Template(CommentedTemplate.AddClassic);

		var output = await Generate(template);

		using var file = PresentationDocument.Open(output, false);
		var lists = CommentedTemplate.Slides(file).Select(slide => slide.Part.SlideCommentsPart!.CommentList!).ToList();
		lists.Should().HaveCount(3);
		var comments = lists.SelectMany(list => list.Elements<P.Comment>()).ToList();
		comments.Select(comment => comment.Index!.Value).Should().OnlyHaveUniqueItems();
		foreach (var list in lists)
		{
			var pair = list.Elements<P.Comment>().ToList();
			pair.Should().HaveCount(2);
			var parent = pair[1].Descendants<P15.ParentCommentIdentifier>().Single();
			parent.Index!.Value.Should().Be(pair[0].Index!.Value);
		}

		var author = file.PresentationPart!.CommentAuthorsPart!.CommentAuthorList!.Elements<P.CommentAuthor>().Single();
		author.LastIndex!.Value.Should().Be(comments.Max(comment => comment.Index!.Value));
		Errors(file).Should().BeSubsetOf(Errors(template));
	}

	/// <summary>A slide that has no creation id gets one where PowerPoint keeps it, and its comments name it.</summary>
	[Fact]
	public async Task AddSlide_ThreadedCommentsWithoutCreationId_GivesTheCopyOne()
	{
		var template = Template(file =>
		{
			CommentedTemplate.AddModern(file);
			CommentedTemplate.Slides(file)[0].Part.Slide!.CommonSlideData!
				.GetFirstChild<P.CommonSlideDataExtensionList>()!.Remove();
		});

		var output = await Generate(template);

		using var file = PresentationDocument.Open(output, false);
		foreach (var (_, slide) in CommentedTemplate.Slides(file))
		{
			var id = Attribute(slide.Slide!.CommonSlideData!.GetFirstChild<P.CommonSlideDataExtensionList>()!
				.Descendants().Single(element => element.LocalName == "creationId"), "val");
			slide.GetPartsOfType<PowerPointCommentPart>().Single().CommentList!.Descendants()
				.Where(element => element.LocalName == "sldMk").Should()
				.OnlyContain(anchor => Attribute(anchor, "cId") == id);
		}

		Errors(file).Should().BeSubsetOf(Errors(template));
	}

	/// <summary>Every copy gets the threaded comments, with ids of their own, anchored on the copy.</summary>
	[Fact]
	public async Task AddSlide_ThreadedComments_NameTheCopy()
	{
		var template = Template(CommentedTemplate.AddModern);

		var output = await Generate(template);

		using var file = PresentationDocument.Open(output, false);
		var slides = CommentedTemplate.Slides(file);
		var creationIds = new List<uint>();
		var ids = new List<string>();
		foreach (var (id, slide) in slides)
		{
			var data = slide.Slide!.CommonSlideData!;
			var creationId = uint.Parse(Attribute(data.GetFirstChild<P.CommonSlideDataExtensionList>()!.Descendants()
				.Single(element => element.LocalName == "creationId"), "val"));
			data.ShapeTree!.Descendants().Where(element => element.LocalName == "creationId").Should()
				.ContainSingle().Which.GetAttributes().Should().ContainSingle("the id of the shape is left alone");
			creationIds.Add(creationId);
			var part = slide.GetPartsOfType<PowerPointCommentPart>().Single();
			Attribute(slide.Slide.Descendants().Single(element => element.LocalName == "commentRel"), "id")
				.Should().Be(slide.GetIdOfPart(part));
			var anchors = part.CommentList!.Descendants().Where(element => element.LocalName == "sldMk").ToList();
			anchors.Should().HaveCount(2).And.OnlyContain(anchor =>
				Attribute(anchor, "sldId") == id.ToString() && Attribute(anchor, "cId") == creationId.ToString());
			ids.AddRange(part.CommentList.Elements<P188.Comment>().Select(comment => comment.Id!.Value!));
			ids.AddRange(part.CommentList.Descendants<P188.CommentReply>().Select(reply => reply.Id!.Value!));
		}

		slides.Should().HaveCount(3);
		creationIds.Should().OnlyHaveUniqueItems();
		ids.Should().HaveCount(9).And.OnlyHaveUniqueItems();
		file.PresentationPart!.GetPartsOfType<PowerPointAuthorsPart>().Should().ContainSingle();
		Errors(file).Should().BeSubsetOf(Errors(template));
	}

	/// <summary>The placeholders of comments and replies are listed apart from those of the slide.</summary>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task SummarizePresentationAsync_CommentedSlide_ListsCommentPlaceholders(bool modern)
	{
		var template = Template(modern ? CommentedTemplate.AddModern : CommentedTemplate.AddClassic);

		var summary = (await _service.SummarizePresentationAsync(new PresentationIdentifier(template), Ct)).Require();

		summary.Slides[0].CommentPlaceholders.Should().BeEquivalentTo("name", "unbound");
		summary.Slides[1].CommentPlaceholders.Should().BeEmpty();
	}

	/// <summary>Filling replaces the bound placeholders of the filled copy alone; unbound ones stay as written.</summary>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task FillComments_BoundAndUnbound_ReplacesOnlyTheBound(bool modern)
	{
		var template = Template(modern ? CommentedTemplate.AddModern : CommentedTemplate.AddClassic);
		var values = new Dictionary<string, string> { ["name"] = "Bình" };

		var output = await Generate(template, slide => slide.FillComments(text => _engine.Render(text, values)));

		using var file = PresentationDocument.Open(output, false);
		var texts = CommentedTemplate.Slides(file).Select(slide => Texts(slide.Part)).ToList();
		texts[0].Should().Contain("Reply about Bình and {{{unbound}}}")
			.And.Contain(text => text.StartsWith("Check Bình,") && text.EndsWith("keep {{unbound}}"));
		texts[1].Should().Contain("Reply about {{name}} and {{{unbound}}}");
		Errors(file).Should().BeSubsetOf(Errors(template));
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
			foreach (var shape in slide.Notes is { } notes ? slide.Shapes.Append(notes) : slide.Shapes)
			{
				var before = shape.DisplayText;
				composer.Compose(shape, values);
				texts.Add((before, shape.DisplayText));
			}
		}

		texts.Should().Contain(text => text.Before.Contains("{{{Provider}}}") && text.After.Contains("{{{Provider}}}")
			&& text.After.Contains("Photo") && !text.After.Contains("{{{Type}}}"));
		texts.Should().Contain(text => text.Before.Contains("{{speech}}") && !text.After.Contains("{{speech}}"));
	}

	private static List<string> Texts(SlidePart slide)
	{
		var classic = slide.SlideCommentsPart?.CommentList?.Descendants<P.Text>().Select(text => text.Text) ?? [];
		var threaded = slide.GetPartsOfType<PowerPointCommentPart>()
			.SelectMany(part => part.CommentList!.Descendants<P188.TextBodyType>())
			.Select(body => body.InnerText);
		return classic.Concat(threaded).ToList();
	}

	private static string Attribute(OpenXmlElement element, string name)
	{
		return element.GetAttributes().Single(attribute => attribute.LocalName == name).Value!;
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
	private async Task<string> Generate(string template, Action<Slide>? first = null)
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

		first?.Invoke(presentation.Slides.First());
		presentation.Save();
		return output;
	}
}
