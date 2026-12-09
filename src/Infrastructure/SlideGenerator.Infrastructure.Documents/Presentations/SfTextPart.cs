/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfTextPart.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SyncfusionTextPart = Syncfusion.Presentation.ITextPart;


using TextPart = SlideGenerator.Domain.Documents.Presentations.TextPart;

namespace SlideGenerator.Infrastructure.Documents.Presentations;

internal class SfTextPart(SyncfusionTextPart core)
    : TextPart
{
    internal readonly SyncfusionTextPart Core = core;

    public override string Text
    {
        get => Core.Text;
        set => Core.Text = value;
    }
}
