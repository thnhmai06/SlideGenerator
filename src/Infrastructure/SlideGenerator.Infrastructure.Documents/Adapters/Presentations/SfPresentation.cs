/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfPresentation.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Infrastructure.Documents.Services;
using Syncfusion.Presentation;
using SyncfusionPresentation = Syncfusion.Presentation.IPresentation;
using Presentation = SlideGenerator.Domain.Documents.Presentations.Presentation;
using Slide = SlideGenerator.Domain.Documents.Presentations.Slide;

namespace SlideGenerator.Infrastructure.Documents.Adapters.Presentations;

/// <summary>
///     Wraps a Syncfusion Presentation.
/// </summary>
internal sealed class SfPresentation(
	SyncfusionPresentation core,
	PresentationIdentifier identifier,
	ITemplateEngine templateEngine,
	string? previewFolder = null) : Presentation
{
	private SyncfusionPresentation _core = core;
	private string? _password = identifier.Password;
	private byte[]? _saved;

	/// <summary>
	///     The Syncfusion presentation, reopened from what was saved when it is used again after a save. Saving the same
	///     object twice breaks the picture fills of the slides saved the first time.
	/// </summary>
	private SyncfusionPresentation Core
	{
		get
		{
			if (_saved is null) return _core;

			var reopened = SfPresentationService.Open(new MemoryStream(_saved), _password);
			_core.Dispose();
			_saved = null;
			return _core = reopened;
		}
	}

	public override IEnumerable<Slide> Slides
	{
		get { return Core.Slides.Select(slide => new SfSlide(slide, templateEngine, previewFolder)); }
	}

	public override PresentationIdentifier Identifier { get; } = identifier;

	public override int SlideCount => Core.Slides.Count;

	public override bool IsWriteProtected => Core.IsWriteProtected;

	/// <summary>
	///     Disposes of the presentation.
	/// </summary>
	public override void Dispose()
	{
		_core.Dispose();
	}

	public override void RemoveSlideAt(int index)
	{
		Core.Slides.RemoveAt(index);
	}

	public override void AddSlide(ReadOnlySlide slide)
	{
		Core.Slides.Add(((SfSlide)slide).Core, PasteOptions.SourceFormatting);
	}

	public override void RemoveEncryption()
	{
		Core.RemoveEncryption();
		_password = null;
	}

	public override void RemoveWriteProtection()
	{
		Core.RemoveWriteProtection();
	}

	/// <inheritdoc />
	public override void Save(string path)
	{
		Core.Save(path);
		_saved = File.ReadAllBytes(path);
	}

	/// <inheritdoc />
	public override void Save(Stream stream)
	{
		using var content = new MemoryStream();
		Core.Save(content);
		_saved = content.ToArray();
		stream.Write(_saved);
	}

	/// <inheritdoc />
	public override void Save()
	{
		Save(Identifier.Path);
	}
}