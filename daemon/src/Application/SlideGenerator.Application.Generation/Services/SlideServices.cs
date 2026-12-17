/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Application.Generation
 * File: SlideServices.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Application.Generation.Logic;
using SlideGenerator.Application.Images.Ports;
using SlideGenerator.Application.Images.Services;
using SlideGenerator.Application.Storage.Ports;
using SlideGenerator.Application.Workflows.Ports;

namespace SlideGenerator.Application.Generation.Services;

/// <summary>What a <see cref="SlideJob" /> needs from the rest of the application.</summary>
/// <param name="Workbooks">Opens the source workbook.</param>
/// <param name="Presentations">Opens the template and the output presentation.</param>
/// <param name="Files">The file system.</param>
/// <param name="Text">Fills the text of a slide.</param>
/// <param name="Cropper">Crops images to their shape.</param>
/// <param name="ImageLoader">Opens image files.</param>
/// <param name="Events">Where the live progress of the rows is published.</param>
internal sealed record SlideServices(
	IWorkbookService Workbooks,
	IPresentationService Presentations,
	IFileStore Files,
	TextComposer Text,
	ICropper Cropper,
	IImageLoader ImageLoader,
	IEventPublisher Events);