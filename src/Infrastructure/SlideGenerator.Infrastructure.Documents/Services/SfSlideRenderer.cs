/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfSlideRenderer.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Microsoft.Extensions.Logging;
using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Application.Settings.Ports;
using SlideGenerator.Domain.Documents.Presentations;
using Syncfusion.Presentation;
using Syncfusion.PresentationRenderer;
using PresentationFile = Syncfusion.Presentation.Presentation;

namespace SlideGenerator.Infrastructure.Documents.Services;

/// <summary>
///     Syncfusion implementation of <see cref="ISlideRenderer" />. The stored PNG files are the cache: the presentation is
///     opened only when one is missing, and once for all the missing ones, because an open presentation renders its slides
///     one after another and must stay on one thread.
/// </summary>
internal sealed class SfSlideRenderer(ISettingProvider settings, ILogger<SfSlideRenderer> logger) : ISlideRenderer
{
	/// <inheritdoc />
	public Task<IReadOnlyList<SlidePreview>> RenderAsync(PresentationIdentifier presentation,
		IReadOnlyList<SlideIdentifier> slides, CancellationToken ct = default)
	{
		return Task.Run(() => Render(presentation, slides, ct), ct);
	}

	private IReadOnlyList<SlidePreview> Render(PresentationIdentifier identifier, IReadOnlyList<SlideIdentifier> slides,
		CancellationToken ct)
	{
		if (!File.Exists(identifier.Path))
			throw new FileNotFoundException("Presentation not found.", identifier.Path);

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
				string? error = null;
				if (!File.Exists(path))
				{
					presentation ??= Open(identifier, font);
					error = Render(presentation, slide, path, identifier.Path);
				}

				previews.Add(new SlidePreview(slide, error is null ? path : null, error));
			}
		}
		finally
		{
			presentation?.Dispose();
		}

		return previews;
	}

	/// <summary>Renders one slide into <paramref name="path" />. Returns why when it cannot.</summary>
	private string? Render(IPresentation presentation, SlideIdentifier slide, string path, string presentationPath)
	{
		if (slide.Index > presentation.Slides.Count)
			return $"The presentation has only {presentation.Slides.Count} slides.";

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
			return ex.Message;
		}
	}

	private static IPresentation Open(PresentationIdentifier identifier, string font)
	{
		using var file = new FileStream(identifier.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
		var presentation = PresentationFile.Open(file, identifier.Password);
		presentation.PresentationRenderer = new PresentationRenderer();
		// Without these, a font this machine lacks, or a script that the font cannot draw, makes the layout throw a
		// NullReferenceException that says nothing about fonts.
		presentation.FontSettings.FallbackFonts.InitializeDefault();
		presentation.FontSettings.SubstituteFont += (_, args) => args.AlternateFontName = font;
		return presentation;
	}
}
