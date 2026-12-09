/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Documents
 * File: SfWorkbookWriter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Documents.Workbooks;
using SlideGenerator.Domain.Documents.Workbooks;

namespace SlideGenerator.Infrastructure.Documents.Workbooks;

/// <summary>Saves the Syncfusion-backed workbook model.</summary>
internal sealed class SfWorkbookWriter : IWorkbookWriter
{
    /// <inheritdoc />
    public void Save(Workbook workbook)
    {
        ((SfWorkbook)workbook).Save();
    }
}
