/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: SlideCopier.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using DocumentFormat.OpenXml.Packaging;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace SlideFiller.Infrastructure.Documents.Adapters.Presentations;

/// <summary>
///     Copies slides of one presentation into another that started as a copy of it. Every copy owns its charts, diagrams
///     and notes; it shares the pictures, the media and the layout with the other copies. Relationships keep their ids,
///     so the XML of the slide needs no rewriting.
/// </summary>
/// <param name="target">The presentation the slides are copied into.</param>
internal sealed class SlideCopier(PresentationDocument target)
{
	private const string CommentsExtension = "{6950BFC3-D8DA-4A85-94F7-54DA5524770B}";
	private readonly Dictionary<Uri, ImagePart> _images = [];
	private readonly HashSet<ImagePart> _held = [];
	private readonly Dictionary<Uri, MediaDataPart> _media = [];

	private PresentationPart Presentation => target.PresentationPart!;

	// A presentation part takes no picture; a slide master does, and stays as long as the presentation.
	private SlideMasterPart Holder => Presentation.SlideMasterParts.First();

	/// <summary>Copies a slide without its comments. The copy is not yet listed in the presentation.</summary>
	/// <param name="source">The slide to copy.</param>
	public SlidePart Copy(SlidePart source)
	{
		var copy = Presentation.AddNewPart<SlidePart>();
		CopyRelationships(source, copy, copy);
		copy.Slide = (P.Slide)source.Slide!.CloneNode(true);
		foreach (var link in FindSlideLinks(source, copy.Slide)) link.Remove();
		foreach (var comments in copy.Slide.Descendants<P.SlideExtension>()
			         .Where(extension => extension.Uri?.Value == CommentsExtension).ToList()) comments.Remove();
		return copy;
	}

	/// <summary>Whether the target has the layout, and the notes master, that the slide needs.</summary>
	public bool CanCopy(SlidePart source)
	{
		return source.SlideLayoutPart is { } layout && Layout(layout.Uri) is not null
		                                            && (source.NotesSlidePart?.NotesMasterPart is null
		                                                || Presentation.NotesMasterPart is not null);
	}

	/// <summary>Names what <see cref="Copy" /> leaves out of a slide and its reader would miss.</summary>
	/// <param name="slide">The slide to copy.</param>
	public static IReadOnlyList<string> FindUncopyable(SlidePart slide)
	{
		var names = new List<string>();
		if (FindSlideLinks(slide, slide.Slide!).Count > 0) names.Add("links to slides");
		return names;
	}

	private static List<A.HyperlinkType> FindSlideLinks(SlidePart slide, P.Slide root)
	{
		var ids = slide.Parts.Where(part => part.OpenXmlPart is SlidePart).Select(part => part.RelationshipId)
			.ToHashSet();
		return root.Descendants<A.HyperlinkType>().Where(link => Relationships.Of(link).Any(ids.Contains)).ToList();
	}

	private void CopyRelationships(OpenXmlPart source, OpenXmlPart copy, SlidePart slide)
	{
		foreach (var (id, part) in source.Parts.Select(pair => (pair.RelationshipId, pair.OpenXmlPart)))
			switch (part)
			{
				case SlideLayoutPart:
					copy.AddPart(FindLayout(part.Uri), id);
					break;
				case NotesMasterPart:
					copy.AddPart(Presentation.NotesMasterPart
					             ?? throw new InvalidOperationException("The presentation has no notes master."), id);
					break;
				case NotesSlidePart notes:
					var notesCopy = copy.AddNewPart<NotesSlidePart>(id);
					CopyRelationships(notes, notesCopy, slide);
					notesCopy.NotesSlide = (P.NotesSlide)notes.NotesSlide!.CloneNode(true);
					break;
				case SlidePart:
					// The notes point back to their slide; a slide that points to another one only links to it.
					if (source is NotesSlidePart) copy.AddPart(slide, id);
					break;
				// Notes among the authors of the template, not a part of the slide.
				case SlideCommentsPart or PowerPointCommentPart:
					break;
				case ImagePart image:
					CopyImage(image, copy, id);
					break;
				default:
					copy.AddPart(part, id);
					break;
			}

		foreach (var link in source.HyperlinkRelationships)
			copy.AddHyperlinkRelationship(link.Uri, link.IsExternal, link.Id);
		foreach (var link in source.ExternalRelationships)
			copy.AddExternalRelationship(link.RelationshipType, link.Uri, link.Id);
		if (copy == slide)
			foreach (var reference in source.DataPartReferenceRelationships)
				CopyMedia(reference, slide);
	}

	private SlideLayoutPart FindLayout(Uri uri)
	{
		return Layout(uri) ?? throw new InvalidOperationException($"The presentation has no layout '{uri}'.");
	}

	private SlideLayoutPart? Layout(Uri uri)
	{
		return Presentation.SlideMasterParts.SelectMany(master => master.SlideLayoutParts)
			.FirstOrDefault(layout => layout.Uri == uri);
	}

	private void CopyImage(ImagePart source, OpenXmlPart copy, string id)
	{
		// A part cannot refer to the same picture under two ids, so the second one gets a picture of its own.
		if (_images.TryGetValue(source.Uri, out var shared) && LinkedPictures.IsAttached(shared)
		                                                    && copy.Parts.All(part => part.OpenXmlPart != shared))
		{
			copy.AddPart(shared, id);
			Hold(shared);
			return;
		}

		var image = copy.AddNewPart<ImagePart>(source.ContentType, id);
		using (var content = source.GetStream(FileMode.Open, FileAccess.Read))
		{
			image.FeedData(content);
		}

		_images[source.Uri] = image;
		Hold(image);
	}

	// A shape that gets another picture drops the template's, and a part nothing refers to is destroyed: the next slide
	// would write the whole picture again, and the package keeps each of those writes in memory.
	private void Hold(ImagePart image)
	{
		if (_held.Add(image)) Holder.AddPart(image);
	}

	/// <summary>Lets go of the pictures of the template, so that those no slide shows are not saved.</summary>
	public void Release()
	{
		foreach (var image in _held) Holder.DeletePart(image);
		_held.Clear();
	}

	private void CopyMedia(DataPartReferenceRelationship reference, SlidePart slide)
	{
		if (!_media.TryGetValue(reference.DataPart.Uri, out var media) || !target.DataParts.Contains(media))
		{
			media = target.CreateMediaDataPart(reference.DataPart.ContentType,
				Path.GetExtension(reference.DataPart.Uri.OriginalString));
			using (var content = reference.DataPart.GetStream())
			{
				media.FeedData(content);
			}

			_media[reference.DataPart.Uri] = media;
		}

		switch (reference)
		{
			case VideoReferenceRelationship:
				slide.AddVideoReferenceRelationship(media, reference.Id);
				break;
			case AudioReferenceRelationship:
				slide.AddAudioReferenceRelationship(media, reference.Id);
				break;
			default:
				slide.AddMediaReferenceRelationship(media, reference.Id);
				break;
		}
	}
}