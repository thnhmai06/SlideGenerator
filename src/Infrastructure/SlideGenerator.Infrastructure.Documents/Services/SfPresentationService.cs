/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfPresentationService.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Infrastructure.Documents.Adapters.Presentations;
using SlideGenerator.Shared;
using Syncfusion.Presentation;
using Syncfusion.PresentationRenderer;
using Presentation = SlideGenerator.Domain.Documents.Presentations.Presentation;

namespace SlideGenerator.Infrastructure.Documents.Services;

/// <summary>
///     Implementation of <see cref="IPresentationService" />.
/// </summary>
internal sealed class SfPresentationService(ITemplateEngine templateEngine) : IPresentationService
{
	/// <inheritdoc />
	public async Task<Presentation> OpenPresentationAsync(PresentationIdentifier identifier,
		CancellationToken ct = default)
	{
		while (true)
		{
			ct.ThrowIfCancellationRequested();
			try
			{
				return CreatePresentationInstance(identifier);
			}
			catch (IOException ex) when (FileAccessHelper.IsFileLockedException(ex))
			{
				_ = ex;
			}

			await FileAccessHelper.WaitForFileChangeAsync(identifier.Path, ct).ConfigureAwait(false);
		}
	}

	/// <inheritdoc />
	public async Task<ReadOnlyPresentation> OpenPresentationReadOnlyAsync(PresentationIdentifier identifier,
		CancellationToken ct = default)
	{
		while (true)
		{
			ct.ThrowIfCancellationRequested();
			try
			{
				return CreatePresentationReadOnlyInstance(identifier);
			}
			catch (IOException ex) when (FileAccessHelper.IsFileLockedException(ex))
			{
				_ = ex;
			}

			await FileAccessHelper.WaitForFileChangeAsync(identifier.Path, ct).ConfigureAwait(false);
		}
	}

	/// <inheritdoc />
	public async Task<PresentationSummary> SummarizePresentationAsync(PresentationIdentifier identifier,
		CancellationToken ct = default)
	{
		if (!File.Exists(identifier.Path))
			throw new FileNotFoundException("Presentation not found.", identifier.Path);

		using var presentation = await OpenPresentationReadOnlyAsync(identifier, ct).ConfigureAwait(false);
		return presentation.Summarize();
	}

	private SfPresentation CreatePresentationInstance(PresentationIdentifier identifier)
	{
		var presentation =
			Syncfusion.Presentation.Presentation.Open(identifier.Path, identifier.Password);
		ConfigureFontFallback(presentation);
		return new SfPresentation(presentation, identifier, templateEngine);
	}

	private SfPresentation CreatePresentationReadOnlyInstance(PresentationIdentifier identifier)
	{
		var fileStream =
			new FileStream(identifier.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
		var presentation = Syncfusion.Presentation.Presentation.Open(fileStream, identifier.Password);
		ConfigureFontFallback(presentation);

		return new SfPresentation(presentation, identifier, templateEngine, PreviewFolder.For(identifier.Path),
			fileStream);
	}

	// Without a fallback/substitute font, resolving a font missing on this machine (or a script the
	// template's declared font can't render) throws a NullReferenceException deep inside
	// FontSettings.GetFont during text layout — surfaces as a crash from Slide.GetPreview()'s
	// PresentationRenderer.ConvertToImage call, not from anything obviously font-related.
	private static void ConfigureFontFallback(IPresentation presentation)
	{
		presentation.PresentationRenderer = new PresentationRenderer();
		presentation.FontSettings.FallbackFonts.InitializeDefault();
		presentation.FontSettings.SubstituteFont += (_, args) => args.AlternateFontName = "Arial";
	}
}