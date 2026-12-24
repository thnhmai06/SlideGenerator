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

using System.Security.Cryptography;
using SlideFiller.Application.Documents.Ports;
using System.IO.Compression;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Office2019.Drawing.SVG;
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
		using (var reopened = (await _service.OpenPresentationAsync(new PresentationIdentifier(output), Ct)).Require())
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
		First(template).NotePlaceholders.Should().Contain("speech");
		var output = await Generate(template, presentation =>
		{
			AddAll(presentation, template);
			presentation.AddSlide(First(template));
			presentation.Slides.First().Notes!.Paragraphs.Single().TextParts.Single().Text = "Changed";
		});

		using var saved = (await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(output), Ct)).Require();
		saved.Slides.Select(slide => slide.Notes?.DisplayText)
			.Should().Equal("Changed", null, "Say {{speech}} to {{name}}");
	}

	/// <summary>Links to slides are named, and the copy has none.</summary>
	[Fact]
	public async Task Uncopyable_SlideLinks_AreNamedAndLeftOut()
	{
		var template = Template("Layouts.pptx");
		var output = await Generate(template, presentation => AddAll(presentation, template));

		using var original = (await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(template), Ct)).Require();
		original.Slides.Select(slide => string.Join(", ", slide.Uncopyable))
			.Should().Equal("", "links to slides");
		using var copy = (await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(output), Ct)).Require();
		copy.Slides.Should().OnlyContain(slide => slide.Uncopyable.Count == 0);
	}

	/// <summary>A new picture changes only its slide, and a picture no slide uses any more leaves the file.</summary>
	[Fact]
	public async Task LinkImage_SharedPicture_ChangesOnlyThatSlide()
	{
		var template = Template("Layouts.pptx");
		var output = Join(await Generate(template, presentation =>
		{
			for (var i = 0; i < 3; i++) presentation.AddSlide(First(template));
			Link(Picture(presentation.Slides.ElementAt(1)), Png);
		}));

		using var saved = (await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(output), Ct)).Require();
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
		var output = Join(await Generate(template, presentation =>
		{
			presentation.AddSlide(First(template));
			Link(Picture(presentation.Slides.Single()), Png);
			presentation.AddSlide(First(template));
		}));

		using var saved = (await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(output), Ct)).Require();
		Bytes(Picture(saved.Slides.Last())).Should().Equal(Bytes(Picture(First(template))));
	}

	/// <summary>The crop and the SVG original of the old picture do not apply to the new one.</summary>
	[Fact]
	public async Task LinkImage_CroppedSvg_ShowsTheWholeNewPicture()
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
		var output = Join(await Generate(template, presentation =>
		{
			presentation.AddSlide(First(template));
			Link(Picture(presentation.Slides.Single()), Png);
		}));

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

	/// <summary>A presentation that can hold macros is refused.</summary>
	[Theory]
	[InlineData("deck.pptm")]
	[InlineData("deck.potm")]
	public async Task OpenPresentationReadOnlyAsync_MacroFile_Throws(string file)
	{
		var open = () => _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(file), Ct);

		await open.Should().ThrowAsync<ArgumentException>();
	}

	/// <summary>A deck made from a template is what its extension says, and never a template.</summary>
	[Theory]
	[InlineData("pptx")]
	[InlineData("ppsx")]
	public async Task Save_FromTemplate_WritesTheTypeOfTheExtension(string type)
	{
		var template = Template("Layouts.pptx", file =>
		{
			file.PresentationPart!.Presentation!.Save();
			file.ChangeDocumentType(PresentationDocumentType.Template);
		});
		var output = await Generate(template, presentation =>
		{
			presentation.AddSlide(First(template));
			presentation.Save(presentation.Identifier.Path);
			presentation.AddSlide(First(template));
		}, type);

		using var file = PresentationDocument.Open(output, false);
		file.DocumentType.Should().Be(type == "ppsx"
			? PresentationDocumentType.Slideshow
			: PresentationDocumentType.Presentation);
		Slides(file).Should().HaveCount(2);
		Errors(file).Should().BeEmpty();
		using var saved = (await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(output), Ct)).Require();
		var original = First(template);
		foreach (var slide in saved.Slides)
		{
			Bytes(Picture(slide)).Should().Equal(Bytes(Picture(original)));
			slide.TextBoxes.Select(box => box.DisplayText).Should()
				.Equal(original.TextBoxes.Select(box => box.DisplayText));
			slide.Notes!.DisplayText.Should().Be(original.Notes!.DisplayText);
		}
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
		return _service.OpenPresentationAsync(new PresentationIdentifier(template), Ct).Result.Require().Slides.First();
	}

	private void AddAll(Presentation presentation, string template)
	{
		using var source = _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(template), Ct).Result.Require();
		foreach (var slide in source.Slides) presentation.AddSlide(slide);
	}

	private async Task<string> Generate(string template, Action<Presentation> fill, string extension = "pptx")
	{
		var output = Path.Combine(_folder, $"output.{extension}");
		File.Copy(template, output);
		using var presentation = (await _service.OpenPresentationAsync(new PresentationIdentifier(output), Ct)).Require();
		while (presentation.SlideCount > 0) presentation.RemoveSlideAt(presentation.SlideCount - 1);
		fill(presentation);
		presentation.Save();
		return output;
	}

	private void Link(Shape shape, byte[] picture)
	{
		var name = $"{Convert.ToHexString(SHA256.HashData(picture))}.png";
		File.WriteAllBytes(Path.Combine(_folder, name), picture);
		shape.LinkImage(name);
	}

	// The whole presentation, with the linked pictures in it.
	private string Join(string light)
	{
		var joined = Path.Combine(_folder, "joined.pptx");
		using var presentation = _service.OpenPresentationAsync(new PresentationIdentifier(light), Ct).Result.Require();
		using var file = new PresentationStore(new MustacheEngine()).Open(new PresentationPaths(joined, _folder));
		file.Replace();
		file.Save(presentation);
		return joined;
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