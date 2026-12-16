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
using Syncfusion.Presentation;
using Presentation = SlideGenerator.Domain.Documents.Presentations.Presentation;

namespace SlideGenerator.Infrastructure.Documents.Services;

/// <summary>
///     Implementation of <see cref="IPresentationService" />.
/// </summary>
internal sealed class SfPresentationService(ITemplateEngine templateEngine) : IPresentationService
{
	/// <inheritdoc />
	public Task<Presentation> OpenPresentationAsync(PresentationIdentifier identifier,
		CancellationToken ct = default)
	{
		ct.ThrowIfCancellationRequested();
		return Task.FromResult<Presentation>(CreatePresentationInstance(identifier));
	}

	/// <inheritdoc />
	public Task<ReadOnlyPresentation> OpenPresentationReadOnlyAsync(PresentationIdentifier identifier,
		CancellationToken ct = default)
	{
		ct.ThrowIfCancellationRequested();
		return Task.FromResult<ReadOnlyPresentation>(CreatePresentationReadOnlyInstance(identifier));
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
		return new SfPresentation(presentation, identifier, templateEngine);
	}

	private SfPresentation CreatePresentationReadOnlyInstance(PresentationIdentifier identifier)
	{
		// Read into memory first: the presentation may stay open for a whole job, the file must not.
		var content = new MemoryStream();
		using (var file = new FileStream(identifier.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
		{
			file.CopyTo(content);
		}

		content.Position = 0;
		return new SfPresentation(Open(content, identifier.Password), identifier, templateEngine);
	}

	/// <summary>Opens a presentation from memory.</summary>
	internal static IPresentation Open(Stream content, string? password)
	{
		return Syncfusion.Presentation.Presentation.Open(content, password);
	}
}
