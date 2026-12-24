/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: OpenXmlPresentation.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Domain.Documents.Presentations;
using P = DocumentFormat.OpenXml.Presentation;
using P14 = DocumentFormat.OpenXml.Office2010.PowerPoint;

namespace SlideFiller.Infrastructure.Documents.Adapters.Presentations;

/// <summary>A presentation held in memory.</summary>
/// <param name="document">The document, opened over <paramref name="content" />.</param>
/// <param name="content">The bytes the document is saved into.</param>
/// <param name="identifier">The identifier the presentation was opened with.</param>
/// <param name="templateEngine">Finds the placeholders in the texts.</param>
internal sealed class OpenXmlPresentation(
	PresentationDocument document,
	MemoryStream content,
	PresentationIdentifier identifier,
	ITemplateEngine templateEngine) : Presentation
{
	private const float EmuPerPixel = 9525;
	private const uint FirstSlideId = 256;
	private readonly SlideCopier _copier = new(document);
	private readonly LinkedPictures _pictures = new();
	private int? _count;
	private uint? _nextId;

	public override PresentationIdentifier Identifier { get; } = identifier;

	// Changing the type of the document replaces its main part, so the part is never kept.
	private PresentationPart Part => document.PresentationPart!;

	private P.Presentation Root => Part.Presentation!;

	private SizeF Size => new((Root.SlideSize?.Cx ?? 0) / EmuPerPixel, (Root.SlideSize?.Cy ?? 0) / EmuPerPixel);
	private P.SlideIdList SlideIds => Root.SlideIdList ??= new P.SlideIdList();

	public override void Dispose()
	{
		document.Dispose();
		content.Dispose();
	}

	#region Slides

	public override int SlideCount => _count ??= SlideIds.Elements<P.SlideId>().Count();

	public override IEnumerable<Slide> Slides
	{
		get
		{
			var size = Size;
			return SlideIds.Elements<P.SlideId>().Select((id, index) =>
				new OpenXmlSlide((SlidePart)Part.GetPartById(id.RelationshipId!), index + 1, size, templateEngine, _pictures));
		}
	}

	public override Slide AddSlide(ReadOnlySlide slide)
	{
		_nextId ??= SlideIds.Elements<P.SlideId>().Select(other => other.Id!.Value + 1).Append(FirstSlideId).Max();
		var id = _nextId.Value;
		_nextId++;
		if (SlideIds.LastChild is P.SlideId last) Store((SlidePart)Part.GetPartById(last.RelationshipId!));
		var count = SlideCount + 1;
		var copy = _copier.Copy(((OpenXmlSlide)slide).Core);
		SlideIds.Append(new P.SlideId { Id = id, RelationshipId = Part.GetIdOfPart(copy) });

		// Once a presentation has sections, every slide belongs to one.
		Root.PresentationExtensionList?.Descendants<P14.Section>().LastOrDefault()?.SectionSlideIdList
			?.Append(new P14.SectionSlideIdListEntry { Id = id });
		_count = count;
		return new OpenXmlSlide(copy, count, Size, templateEngine, _pictures);
	}

	// The XML tree of a slide takes many times the memory of its text, and a presentation can have thousands of slides.
	private static void Store(SlidePart slide)
	{
		foreach (var part in slide.Parts.Select(pair => pair.OpenXmlPart).Where(part => part is not SlideLayoutPart)
			         .Union(OpenXmlSlide.WrittenParts(slide)).Append(slide).Where(part => part.IsRootElementLoaded))
		{
			part.RootElement!.Save();
			part.UnloadRootElement();
		}
	}

	public override bool Accepts(ReadOnlySlide slide)
	{
		return _copier.CanCopy(((OpenXmlSlide)slide).Core);
	}

	public override void RemoveSlideAt(int index)
	{
		var id = SlideIds.Elements<P.SlideId>().ElementAt(index);
		var slide = Part.GetPartById(id.RelationshipId!);
		var media = slide.DataPartReferenceRelationships.Select(reference => reference.DataPart).Distinct().ToList();

		foreach (var entry in Root.Descendants<P14.SectionSlideIdListEntry>().Where(e => e.Id! == id.Id!).ToList())
			entry.Remove();
		foreach (var entry in Root.Descendants<P.SlideListEntry>().Where(e => e.Id! == id.RelationshipId!).ToList())
			entry.Remove();
		id.Remove();
		_count = null;

		// The notes point back to the slide, which would keep both in the file.
		slide.DeleteParts(slide.Parts.Select(part => part.OpenXmlPart).ToList());
		Part.DeletePart(slide);

		// Without slides there are no comments, and so no names to keep of those who wrote them.
		if (SlideCount == 0)
			Part.DeleteParts(Part.Parts.Select(pair => pair.OpenXmlPart)
				.Where(part => part is CommentAuthorsPart or PowerPointAuthorsPart).ToList());

		// Unlike other parts, media stays in the file when nothing refers to it any more.
		foreach (var unused in media.Where(part => !part.GetDataPartReferenceRelationships().Any()))
			document.DeletePart(unused);
	}

	#endregion

	#region Protection

	public override bool IsWriteProtected => Root.ModificationVerifier != null;

	public override void RemoveWriteProtection()
	{
		Root.ModificationVerifier = null;
	}

	#endregion

	#region Save

	public override void Save()
	{
		Save(Identifier.Path);
	}

	/// <inheritdoc />
	public override void Save(string path)
	{
		using var stored = Store(path);
		using var file = new FileStream(path, FileMode.Create, FileAccess.Write);
		stored.WriteTo(file);
	}

	/// <summary>Gives the bytes of the presentation as the file at a path has them, until the next change.</summary>
	/// <param name="path">The path; its extension says of which type the presentation is.</param>
	internal MemoryStream Store(string path)
	{
		SetType(new PresentationIdentifier(path).Type is PresentationType.Ppsx
			? PresentationDocumentType.Slideshow
			: PresentationDocumentType.Presentation);
		_copier.Release();
		document.Save();
		return new MemoryStream(content.GetBuffer(), 0, (int)content.Length, false);
	}

	/// <inheritdoc />
	public override void Save(Stream stream)
	{
		_copier.Release();
		document.Save();
		content.WriteTo(stream);
	}

	/// <summary>A copy of a template is still a template inside, and PowerPoint refuses that under another name.</summary>
	private void SetType(PresentationDocumentType type)
	{
		if (document.DocumentType == type) return;

		// The change reads the stored content again and would drop what is only in memory.
		Root.Save();
		document.ChangeDocumentType(type);
	}

	#endregion
}