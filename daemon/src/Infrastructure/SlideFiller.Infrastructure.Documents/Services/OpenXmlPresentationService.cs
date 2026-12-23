/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents
 * File: OpenXmlPresentationService.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using DocumentFormat.OpenXml.Packaging;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Infrastructure.Documents.Adapters.Presentations;

namespace SlideFiller.Infrastructure.Documents.Services;

/// <summary>
///     Open XML SDK implementation of <see cref="IPresentationService" />. A file is read whole into memory and closed, so
///     a presentation that stays open for a whole job does not hold it.
/// </summary>
internal sealed class OpenXmlPresentationService(ITemplateEngine templateEngine) : IPresentationService
{
	/// <inheritdoc />
	public Task<Presentation> OpenPresentationAsync(PresentationIdentifier identifier, CancellationToken ct = default)
	{
		ct.ThrowIfCancellationRequested();
		return Task.FromResult<Presentation>(Open(identifier, true));
	}

	/// <inheritdoc />
	public Task<ReadOnlyPresentation> OpenPresentationReadOnlyAsync(PresentationIdentifier identifier,
		CancellationToken ct = default)
	{
		ct.ThrowIfCancellationRequested();
		return Task.FromResult<ReadOnlyPresentation>(Open(identifier, false));
	}

	/// <inheritdoc />
	public async Task<PresentationSummary> SummarizePresentationAsync(PresentationIdentifier identifier,
		CancellationToken ct = default)
	{
		using var presentation = await OpenPresentationReadOnlyAsync(identifier, ct).ConfigureAwait(false);
		return presentation.Summarize();
	}

	private OpenXmlPresentation Open(PresentationIdentifier identifier, bool isEditable)
	{
		_ = identifier.Type; // Throws for a type that is not accepted.
		var content = new MemoryStream();
		using (var file = new FileStream(identifier.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
		{
			file.CopyTo(content);
		}

		content.Position = 0;
		if (OpenXmlPackage.IsEncryptedOfficeFile(content))
			throw new InvalidDataException(
				$"'{Path.GetFileName(identifier.Path)}' is protected with a password. Remove the password and try again.");

		content.Position = 0;
		var document = PresentationDocument.Open(content, isEditable, new OpenSettings { AutoSave = false });
		if (document.PresentationPart?.Presentation is null)
			throw new InvalidDataException($"'{Path.GetFileName(identifier.Path)}' holds no presentation.");
		return new OpenXmlPresentation(document, content, identifier, templateEngine);
	}
}