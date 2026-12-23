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

	public override PresentationIdentifier Identifier { get; } = identifier;

	// Changing the type of the document replaces its main part, so the part is never kept.
	private PresentationPart Part => document.PresentationPart!;

	private P.Presentation Root => Part.Presentation!;

	private P.SlideIdList SlideIds => Root.SlideIdList ??= new P.SlideIdList();

	public override void Dispose()
	{
		document.Dispose();
		content.Dispose();
	}

	#region Slides

	public override int SlideCount => SlideIds.Elements<P.SlideId>().Count();

	public override IEnumerable<Slide> Slides
	{
		get
		{
			var size = new SizeF((Root.SlideSize?.Cx ?? 0) / EmuPerPixel, (Root.SlideSize?.Cy ?? 0) / EmuPerPixel);
			return SlideIds.Elements<P.SlideId>().Select((id, index) =>
				new OpenXmlSlide((SlidePart)Part.GetPartById(id.RelationshipId!), index + 1, size, templateEngine));
		}
	}

	public override void AddSlide(ReadOnlySlide slide)
	{
		var id = SlideIds.Elements<P.SlideId>().Select(other => other.Id!.Value + 1).Append(FirstSlideId).Max();
		var copy = _copier.Copy(((OpenXmlSlide)slide).Core, id);
		SlideIds.Append(new P.SlideId { Id = id, RelationshipId = Part.GetIdOfPart(copy) });

		// Once a presentation has sections, every slide belongs to one.
		Root.Descendants<P14.Section>().LastOrDefault()?.SectionSlideIdList
			?.Append(new P14.SectionSlideIdListEntry { Id = id });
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

		// The notes point back to the slide, which would keep both in the file.
		slide.DeleteParts(slide.Parts.Select(part => part.OpenXmlPart).ToList());
		Part.DeletePart(slide);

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
		SetType(new PresentationIdentifier(path).Type is PresentationType.Ppsx
			? PresentationDocumentType.Slideshow
			: PresentationDocumentType.Presentation);
		using var file = new FileStream(path, FileMode.Create, FileAccess.Write);
		Save(file);
	}

	/// <inheritdoc />
	public override void Save(Stream stream)
	{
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