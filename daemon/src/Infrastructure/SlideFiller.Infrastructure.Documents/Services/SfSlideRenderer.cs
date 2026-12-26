/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: SfSlideRenderer.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideFiller.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Shared;
using Syncfusion.Presentation;
using Syncfusion.PresentationRenderer;
using PresentationFile = Syncfusion.Presentation.Presentation;

namespace SlideFiller.Infrastructure.Documents.Services;

/// <summary>
///     Syncfusion implementation of <see cref="ISlideRenderer" />. The stored PNG files are the cache: the presentation is
///     opened only when one is missing, and once for all the missing ones, because an open presentation renders its slides
///     one after another and must stay on one thread.
/// </summary>
internal sealed class SfSlideRenderer(ISettingProvider settings, ILogger<SfSlideRenderer> logger) : ISlideRenderer
{
	/// <inheritdoc />
	public Task<Result<SlidePreview[]>> RenderAsync(PresentationIdentifier presentation,
		IReadOnlyList<SlideIdentifier> slides, CancellationToken ct = default)
	{
		return Task.Run(() => Render(presentation, slides, ct), ct);
	}

	private Result<SlidePreview[]> Render(PresentationIdentifier identifier, IReadOnlyList<SlideIdentifier> slides,
		CancellationToken ct)
	{
		if (!File.Exists(identifier.Path)) return new TemplateProblem.NotFound(identifier.Path);

		var font = settings.Current.Preview.FallbackFont;
		var folder = PreviewFolder.For(identifier.Path, font);
		var previews = new List<SlidePreview>(slides.Count);
		IPresentation? presentation = null;
		try
		{
			foreach (var slide in slides)
			{
				ct.ThrowIfCancellationRequested();
				var path = Path.Combine(folder, $"{slide.Index}.png");
				Problem? error = null;
				if (!File.Exists(path))
				{
					if (presentation is null)
					{
						if (Open(identifier.Path, font, out presentation) is { } problem) return problem;
					}

					error = Render(presentation!, slide, path, identifier.Path);
				}

				previews.Add(new SlidePreview(slide.Index, error is null ? path : null, error));
			}
		}
		finally
		{
			presentation?.Dispose();
		}

		return previews.ToArray();
	}

	/// <summary>Renders one slide into <paramref name="path" />. Returns why when it cannot.</summary>
	private Problem? Render(IPresentation presentation, SlideIdentifier slide, string path, string presentationPath)
	{
		if (slide.Index < 1 || slide.Index > presentation.Slides.Count)
			return new TemplateProblem.InvalidSlide(presentationPath, slide.Index);

		// A unique name keeps two renders of the same slide from writing one file; the move publishes it whole.
		var temp = $"{path}.{Guid.NewGuid():N}.tmp";
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			using (var image = presentation.Slides[slide.Index - 1].ConvertToImage(ExportImageFormat.Png))
			using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
			{
				image.CopyTo(file);
			}

			File.Move(temp, path, true);
			return null;
		}
		catch (Exception ex)
		{
			logger.LogWarning(ex, "Could not render slide {Slide} of {Path}", slide.Index,
				presentationPath.ReplaceLineEndings(" "));
			if (File.Exists(temp)) File.Delete(temp);
			return new UnexpectedProblem(ex.Message);
		}
	}

	private static Problem? Open(string path, string font, out IPresentation? presentation)
	{
		presentation = null;
		if (!OpenXmlPresentationService.Read(path).TryGet(out var content, out var problem)) return problem;

		try
		{
			presentation = PresentationFile.Open(content);
		}
		// Damaged content makes the library throw nearly anything.
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			return new TemplateProblem.Corrupt(path);
		}

		presentation.PresentationRenderer = new PresentationRenderer();
		// Without these, a font this machine lacks, or a script that the font cannot draw, makes the layout throw a
		// NullReferenceException that says nothing about fonts.
		presentation.FontSettings.FallbackFonts.InitializeDefault();
		// With them each text is looked up in all fonts of the machine, which takes longer than drawing the slide.
		if (FontCoverage.IsComplete(content, presentation.FontSettings.FallbackFonts, font))
			presentation.FontSettings.FallbackFonts.Clear();
		presentation.FontSettings.SubstituteFont += (_, args) => args.AlternateFontName = font;
		return null;
	}
}