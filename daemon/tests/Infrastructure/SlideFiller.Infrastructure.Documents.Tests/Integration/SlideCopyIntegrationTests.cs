/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: SlideCopyIntegrationTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Compression;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Office2019.Drawing.SVG;
using DocumentFormat.OpenXml.Office2021.PowerPoint.Comment;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using FluentAssertions;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Infrastructure.Documents.Services;
using Xunit;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;
using P14 = DocumentFormat.OpenXml.Office2010.PowerPoint;

namespace SlideFiller.Infrastructure.Documents.Tests.Integration;

/// <summary>
///     Builds outputs the way a job does (a copy of the template, emptied, then filled with copies of its slides) and
///     checks the files that come out.
/// </summary>
[Trait("Category", "Integration")]
public sealed class SlideCopyIntegrationTests : IDisposable
{
	private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3];
	private readonly string _folder = Directory.CreateTempSubdirectory("sg-copy-").FullName;
	private readonly OpenXmlPresentationService _service = new(new MustacheEngine());

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <inheritdoc />
	public void Dispose()
	{
		Directory.Delete(_folder, true);
	}

	/// <summary>Copies of every kind of slide, saved several times and after a reopening, give a file without errors.</summary>
	[Theory]
	[InlineData("Template.pptx")]
	[InlineData("Layouts.pptx")]
	public async Task AddSlide_SavedAndReopened_GivesAValidFile(string name)
	{
		var template = Template(name);
		var output = await Generate(template, presentation =>
		{
			for (var i = 0; i < 3; i++)
			{
				AddAll(presentation, template);
				presentation.Save(presentation.Identifier.Path);
			}

			presentation.RemoveSlideAt(presentation.SlideCount - 1);
		});
		using (var reopened = await _service.OpenPresentationAsync(new PresentationIdentifier(output), Ct))
		{
			AddAll(reopened, template);
			reopened.Save();
		}

		using var file = PresentationDocument.Open(output, false);
		file.PresentationPart!.SlideParts.Should().HaveCount(7);
		Errors(file).Except(Errors(template)).Should().BeEmpty("only the errors of the template itself may remain");
	}

	/// <summary>Each copy has its own chart and notes, keeps links to the web and loses links to other slides.</summary>
	[Fact]
	public async Task AddSlide_ChartNotesAndLinks_BelongToEachCopy()
	{
		var template = Template("Layouts.pptx");
		var output = await Generate(template, presentation =>
		{
			AddAll(presentation, template);
			AddAll(presentation, template);
		});

		using var file = PresentationDocument.Open(output, false);
		var slides = Slides(file);
		slides.SelectMany(slide => slide.ChartParts).Select(chart => chart.Uri).Should().HaveCount(2).And
			.OnlyHaveUniqueItems();
		slides.SelectMany(slide => slide.ChartParts).Should().OnlyContain(chart => chart.EmbeddedPackagePart != null);
		var notes = slides.Select(slide => slide.NotesSlidePart).OfType<NotesSlidePart>().ToList();
		notes.Should().HaveCount(2).And.OnlyHaveUniqueItems();
		notes.Should().OnlyContain(note => note.SlidePart!.NotesSlidePart == note && note.NotesMasterPart != null);
		slides[1].HyperlinkRelationships.Single().Uri.Should().Be("https://example.com/");
		slides.SelectMany(slide => slide.Slide!.Descendants<A.HyperlinkOnClick>()).Should().HaveCount(2);
		slides.SelectMany(slide => slide.GetPartsOfType<SlidePart>()).Should().BeEmpty();
	}

	/// <summary>The notes are a text box of the slide: their placeholders count and each copy has its own text.</summary>
	[Fact]
	public async Task Notes_ChangedOnOneCopy_LeavesTheOther()
	{
		var template = Template("Layouts.pptx");
		First(template).Placeholders.Should().Contain("speech");
		var output = await Generate(template, presentation =>
		{
			AddAll(presentation, template);
			presentation.AddSlide(First(template));
			presentation.Slides.First().Notes!.Paragraphs.Single().TextParts.Single().Text = "Changed";
		});

		using var saved = await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(output), Ct);
		saved.Slides.Select(slide => slide.Notes?.DisplayText)
			.Should().Equal("Changed", null, "Say {{speech}} to {{name}}");
	}

	/// <summary>Comments and links to slides are named, and the copy has neither.</summary>
	[Fact]
	public async Task Uncopyable_CommentsAndSlideLinks_AreNamedAndLeftOut()
	{
		var template = Template("Layouts.pptx", file =>
		{
			Slides(file)[0].AddNewPart<SlideCommentsPart>().CommentList = new P.CommentList();
			Slides(file)[1].AddNewPart<PowerPointCommentPart>().CommentList =
				new CommentList();
		});
		var output = await Generate(template, presentation => AddAll(presentation, template));

		using var original = await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(template), Ct);
		original.Slides.Select(slide => string.Join(", ", slide.Uncopyable))
			.Should().Equal("comments", "comments, links to slides");
		using var copy = await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(output), Ct);
		copy.Slides.Should().OnlyContain(slide => slide.Uncopyable.Count == 0);
	}

	/// <summary>A new picture changes only its slide, and a picture no slide uses any more leaves the file.</summary>
	[Fact]
	public async Task SetImage_SharedPicture_ChangesOnlyThatSlide()
	{
		var template = Template("Layouts.pptx");
		var output = await Generate(template, presentation =>
		{
			for (var i = 0; i < 3; i++) presentation.AddSlide(First(template));
			Picture(presentation.Slides.ElementAt(1)).SetImage(new MemoryStream(Png));
		});

		using var saved = await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(output), Ct);
		var original = Bytes(Picture(First(template)));
		saved.Slides.Select(slide => Bytes(Picture(slide))).Should().BeEquivalentTo([original, Png, original],
			options => options.WithStrictOrdering());
		Entries(output, "ppt/media/").Should().HaveCount(3, "the two template pictures are shared and one is new");
	}

	/// <summary>When every copy replaces a shared picture, later copies still get the template's.</summary>
	[Fact]
	public async Task AddSlide_AfterTheSharedPictureWasDropped_BringsItBack()
	{
		var template = Template("Layouts.pptx");
		var output = await Generate(template, presentation =>
		{
			presentation.AddSlide(First(template));
			Picture(presentation.Slides.Single()).SetImage(new MemoryStream(Png));
			presentation.AddSlide(First(template));
		});

		using var saved = await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(output), Ct);
		Bytes(Picture(saved.Slides.Last())).Should().Equal(Bytes(Picture(First(template))));
	}

	/// <summary>The crop and the SVG original of the old picture do not apply to the new one.</summary>
	[Fact]
	public async Task SetImage_CroppedSvg_ShowsTheWholeNewPicture()
	{
		var template = Template("Layouts.pptx", file =>
		{
			var slide = Slides(file)[0];
			var svg = slide.AddImagePart(ImagePartType.Svg);
			svg.FeedData(new MemoryStream("<svg/>"u8.ToArray()));
			var fill = slide.Slide!.Descendants<P.BlipFill>().Single();
			fill.InsertAfter(new A.SourceRectangle { Left = 25000 }, fill.Blip);
			fill.Blip!.Append(new A.BlipExtensionList(new A.BlipExtension(
					new SVGBlip { Embed = slide.GetIdOfPart(svg) })
				{ Uri = "{96DAC541-7B7A-43D3-8B79-37D633B846F1}" }));
		});
		var output = await Generate(template, presentation =>
		{
			presentation.AddSlide(First(template));
			Picture(presentation.Slides.Single()).SetImage(new MemoryStream(Png));
		});

		using var file = PresentationDocument.Open(output, false);
		var blipFill = Slides(file).Single().Slide!.Descendants<P.BlipFill>().Single();
		blipFill.SourceRectangle.Should().BeNull();
		blipFill.Blip!.ChildElements.Should().BeEmpty();
		Entries(output, "ppt/media/").Should().HaveCount(2).And.NotContain(name => name.EndsWith(".svg"));
	}

	/// <summary>A video is stored once, however many slides play it.</summary>
	[Fact]
	public async Task AddSlide_Video_IsSharedByTheCopies()
	{
		var template = Template("Layouts.pptx", file =>
		{
			var media = file.CreateMediaDataPart("video/mp4", ".mp4");
			media.FeedData(new MemoryStream([1, 2, 3]));
			Slides(file)[0].AddVideoReferenceRelationship(media, "rVideo");
			Slides(file)[0].AddMediaReferenceRelationship(media, "rMedia");
		});
		var output = await Generate(template, presentation =>
		{
			presentation.AddSlide(First(template));
			presentation.AddSlide(First(template));
		});

		using var file = PresentationDocument.Open(output, false);
		foreach (var slide in Slides(file))
			slide.DataPartReferenceRelationships.Select(reference => reference.Id).Should()
				.BeEquivalentTo("rVideo", "rMedia");
		Entries(output, "").Where(name => name.EndsWith(".mp4")).Should().ContainSingle();
	}

	/// <summary>A part the SDK does not know, as newer versions of PowerPoint add, is copied as it is.</summary>
	[Fact]
	public async Task AddSlide_UnknownPart_IsCopied()
	{
		var template = Template("Layouts.pptx", file => Slides(file)[0]
			.AddExtendedPart("http://example.com/relationships/future", "application/x-future", ".future", "rFuture")
			.FeedData(new MemoryStream([1, 2, 3])));
		var output = await Generate(template, presentation =>
		{
			presentation.AddSlide(First(template));
			presentation.AddSlide(First(template));
		});

		using var file = PresentationDocument.Open(output, false);
		foreach (var slide in Slides(file))
		{
			using var content = new BinaryReader(slide.GetPartById("rFuture").GetStream());
			content.ReadBytes(10).Should().Equal(1, 2, 3);
		}
	}

	/// <summary>Removed slides leave nothing in the file: no slide, notes or picture, and no entry in a section or show.</summary>
	[Fact]
	public async Task RemoveSlideAt_EverySlide_LeavesNothingBehind()
	{
		var template = Template("Layouts.pptx", AddSectionAndShow);
		var output = await Generate(template, presentation => presentation.AddSlide(First(template)));

		Entries(output, "ppt/slides/slide").Should().ContainSingle();
		Entries(output, "ppt/notesSlides/notes").Should().ContainSingle();
		Entries(output, "ppt/charts/").Should().BeEmpty();
		using var file = PresentationDocument.Open(output, false);
		var root = file.PresentationPart!.Presentation!;
		root.Descendants<P14.SectionSlideIdListEntry>().Select(entry => entry.Id!.Value)
			.Should().Equal(root.SlideIdList!.Elements<P.SlideId>().Select(id => id.Id!.Value));
		root.Descendants<P.SlideListEntry>().Should().BeEmpty();
		Errors(file).Should().BeEmpty();
	}

	/// <summary>The content follows the extension of the output, and macros never reach it.</summary>
	[Theory]
	[InlineData("pptm", "pptx")]
	[InlineData("potx", "pptx")]
	[InlineData("potm", "potx")]
	[InlineData("pptx", "potx")]
	public async Task Save_AnotherFileType_ChangesTheContentType(string from, string to)
	{
		var template = Template("Layouts.pptx", file =>
		{
			if (from.EndsWith('m'))
				file.PresentationPart!.AddNewPart<VbaProjectPart>().FeedData(new MemoryStream([1, 2, 3]));
			file.PresentationPart!.Presentation!.Save();
			file.ChangeDocumentType(from switch
			{
				"pptm" => PresentationDocumentType.MacroEnabledPresentation,
				"potm" => PresentationDocumentType.MacroEnabledTemplate,
				"potx" => PresentationDocumentType.Template,
				_ => PresentationDocumentType.Presentation
			});
		});
		var output = await Generate(template, presentation =>
		{
			presentation.AddSlide(First(template));
			presentation.Save(presentation.Identifier.Path);
			presentation.AddSlide(First(template));
		}, to);

		using var file = PresentationDocument.Open(output, false);
		file.DocumentType.Should().Be(to == "potx"
			? PresentationDocumentType.Template
			: PresentationDocumentType.Presentation);
		Slides(file).Should().HaveCount(2);
		Entries(output, "").Should().NotContain(name => name.Contains("vba"));
		Errors(file).Should().BeEmpty();
		using var saved = await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(output), Ct);
		var original = First(template);
		foreach (var slide in saved.Slides)
		{
			Bytes(Picture(slide)).Should().Equal(Bytes(Picture(original)));
			slide.Shapes.Select(shape => shape.DisplayText).Should()
				.Equal(original.Shapes.Select(shape => shape.DisplayText));
			slide.Notes!.DisplayText.Should().Be(original.Notes!.DisplayText);
		}
	}

	/// <summary>A file protected with a password says so.</summary>
	[Fact]
	public async Task OpenPresentationAsync_EncryptedFile_SaysWhy()
	{
		var path = Path.Combine(_folder, "protected.pptx");
		File.Copy(Path.Combine("fixtures", "data", "formats", "People-protected.xlsx"), path);

		var open = () => _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(path), Ct);

		await open.Should().ThrowAsync<InvalidDataException>().WithMessage("*password*");
	}

	#region Helpers

	/// <summary>Copies a fixture, optionally changing it, and opens it for the rest of the test.</summary>
	private string Template(string name, Action<PresentationDocument>? change = null)
	{
		var path = Path.Combine(_folder, $"template-{Guid.NewGuid():N}.pptx");
		File.Copy(Path.Combine("fixtures", "data", name), path);
		if (change == null) return path;
		using var file = PresentationDocument.Open(path, true);
		change(file);
		file.Save();
		return path;
	}

	private Slide First(string template)
	{
		return _service.OpenPresentationAsync(new PresentationIdentifier(template), Ct).Result.Slides.First();
	}

	private void AddAll(Presentation presentation, string template)
	{
		using var source = _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(template), Ct).Result;
		foreach (var slide in source.Slides) presentation.AddSlide(slide);
	}

	private async Task<string> Generate(string template, Action<Presentation> fill, string extension = "pptx")
	{
		var output = Path.Combine(_folder, $"output.{extension}");
		File.Copy(template, output);
		using var presentation = await _service.OpenPresentationAsync(new PresentationIdentifier(output), Ct);
		while (presentation.SlideCount > 0) presentation.RemoveSlideAt(presentation.SlideCount - 1);
		fill(presentation);
		presentation.Save();
		return output;
	}

	private static Shape Picture(Slide slide)
	{
		return slide.Shapes.Single(shape => shape.Name == "InnerPicture");
	}

	private static ReadOnlyShape Picture(ReadOnlySlide slide)
	{
		return slide.Shapes.Single(shape => shape.Name == "InnerPicture");
	}

	private static byte[] Bytes(ReadOnlyShape shape)
	{
		using var image = shape.OpenImage()!;
		return new BinaryReader(image).ReadBytes((int)image.Length);
	}

	private static List<SlidePart> Slides(PresentationDocument file)
	{
		var part = file.PresentationPart!;
		return part.Presentation!.SlideIdList!.Elements<P.SlideId>()
			.Select(id => (SlidePart)part.GetPartById(id.RelationshipId!)).ToList();
	}

	private static void AddSectionAndShow(PresentationDocument file)
	{
		var root = file.PresentationPart!.Presentation!;
		var ids = root.SlideIdList!.Elements<P.SlideId>().ToList();
		root.InsertAfter(new P.CustomShowList(new P.CustomShow(new P.SlideList(
				ids.Select(id => new P.SlideListEntry { Id = id.RelationshipId! }))) { Name = "Show", Id = 0 }),
			root.NotesSize);
		root.PresentationExtensionList ??= new P.PresentationExtensionList();
		root.PresentationExtensionList.Append(new P.PresentationExtension(new P14.SectionList(new P14.Section(
			new P14.SectionSlideIdList(ids.Select(id => new P14.SectionSlideIdListEntry { Id = id.Id! })))
		{
			Name = "All", Id = "{0F3A2B1C-0000-4000-8000-000000000001}"
		})) { Uri = "{521415D9-36F7-43E2-AB2F-B90AF26B5E84}" });
	}

	private static List<string> Entries(string path, string prefix)
	{
		using var archive = ZipFile.OpenRead(path);
		return archive.Entries.Select(entry => entry.FullName).Where(name => name.StartsWith(prefix)).ToList();
	}

	private static List<string> Errors(string path)
	{
		using var file = PresentationDocument.Open(path, false);
		return Errors(file);
	}

	private static List<string> Errors(PresentationDocument file)
	{
		return new OpenXmlValidator(FileFormatVersions.Microsoft365).Validate(file)
			.Select(error => $"{error.Part?.GetType().Name} {error.Path?.XPath}: {error.Description}").ToList();
	}

	#endregion
}