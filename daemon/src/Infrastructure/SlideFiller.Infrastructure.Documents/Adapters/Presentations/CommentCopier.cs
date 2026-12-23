/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: CommentCopier.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using P = DocumentFormat.OpenXml.Presentation;
using P14 = DocumentFormat.OpenXml.Office2010.PowerPoint;
using P15 = DocumentFormat.OpenXml.Office2013.PowerPoint;
using P188 = DocumentFormat.OpenXml.Office2021.PowerPoint.Comment;

namespace SlideFiller.Infrastructure.Documents.Adapters.Presentations;

/// <summary>
///     Gives a copied slide comments of its own, both the classic kind and the threaded one. Their authors stay where
///     they are, shared by every slide.
/// </summary>
/// <param name="presentation">The presentation the copy is in.</param>
internal sealed class CommentCopier(PresentationPart presentation)
{
	private const string CreationIdExtension = "{BB962C8B-B14F-4D97-AF65-F5344CB8AC3E}";

	/// <summary>Copies the comments of <paramref name="source" />, under the relationship ids the slide names.</summary>
	public void Copy(SlidePart source, SlidePart copy, uint slideId)
	{
		if (source.SlideCommentsPart is { CommentList: { } classic } part)
		{
			var comments = (P.CommentList)classic.CloneNode(true);
			Renumber(comments);
			copy.AddNewPart<SlideCommentsPart>(source.GetIdOfPart(part)).CommentList = comments;
		}

		var threads = source.GetPartsOfType<PowerPointCommentPart>().ToList();
		if (threads.Count == 0) return;

		// The comments say which slide they are on by its id and its creation id, so the copy needs one of its own.
		var creationId = SetCreationId(copy.Slide!);
		foreach (var thread in threads)
		{
			var comments = (P188.CommentList)thread.CommentList!.CloneNode(true);
			Reanchor(comments, slideId, creationId);
			copy.AddNewPart<PowerPointCommentPart>(source.GetIdOfPart(thread)).CommentList = comments;
		}
	}

	// A classic comment is known by its author and number, and a reply names the comment it answers by both.
	private void Renumber(P.CommentList comments)
	{
		var authors = presentation.CommentAuthorsPart?.CommentAuthorList?.Elements<P.CommentAuthor>().ToList() ?? [];
		var numbers = new Dictionary<(uint Author, uint Old), uint>();
		foreach (var comment in comments.Elements<P.Comment>())
		{
			var id = comment.AuthorId?.Value ?? 0;
			if (authors.FirstOrDefault(author => author.Id?.Value == id) is not { } author) continue;

			var number = (author.LastIndex?.Value ?? 0) + 1;
			author.LastIndex = number;
			numbers[(id, comment.Index?.Value ?? 0)] = number;
			comment.Index = number;
		}

		foreach (var parent in comments.Descendants<P15.ParentCommentIdentifier>())
			if (numbers.TryGetValue((parent.AuthorId?.Value ?? 0, parent.Index?.Value ?? 0), out var number))
				parent.Index = number;
	}

	private static void Reanchor(P188.CommentList comments, uint slideId, uint creationId)
	{
		foreach (var element in comments.Descendants().ToList())
			switch (element)
			{
				case P188.Comment comment:
					comment.Id = NewId();
					break;
				case P188.CommentReply reply:
					reply.Id = NewId();
					break;
				case { LocalName: "sldMk" }:
					element.SetAttribute(new OpenXmlAttribute("cId", string.Empty, creationId.ToString()));
					element.SetAttribute(new OpenXmlAttribute("sldId", string.Empty, slideId.ToString()));
					break;
			}
	}

	private static string NewId()
	{
		return Guid.NewGuid().ToString("B").ToUpperInvariant();
	}

	private static uint SetCreationId(P.Slide slide)
	{
		var id = (uint)Random.Shared.NextInt64(1, uint.MaxValue);
		var data = slide.CommonSlideData!;
		var list = data.GetFirstChild<P.CommonSlideDataExtensionList>() ??
		           data.AppendChild(new P.CommonSlideDataExtensionList());
		// Shapes have creation ids too, in another extension; only the one of the slide is replaced.
		foreach (var old in list.Elements<P.CommonSlideDataExtension>()
			         .Where(extension => extension.Uri?.Value == CreationIdExtension).ToList())
			old.Remove();
		list.Append(new P.CommonSlideDataExtension(new P14.CreationId { Val = id }) { Uri = CreationIdExtension });

		return id;
	}
}
