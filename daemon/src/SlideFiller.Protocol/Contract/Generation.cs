/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: Generation.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json.Serialization;
using SlideFiller.Domain.Images.Cropping;

namespace SlideFiller.Protocol.Contract;

#region Request

/// <summary>The kind of presentation a run makes.</summary>
public enum OutputType
{
	/// <summary>A presentation.</summary>
	Pptx,

	/// <summary>A slide show.</summary>
	Ppsx
}

/// <summary>Everything the form holds: what to compile or run.</summary>
public sealed record GenerationRequest(
	string Name,
	string SaveFolder,
	OutputType PresentationType,
	bool AllowLocalPaths,
	bool FillNotes,
	Recipe Recipe);

/// <summary>What the presentations are made of.</summary>
public sealed record Recipe(IReadOnlyList<Mapping> Mappings);

/// <summary>One template slide, what goes into it and the worksheets that feed it.</summary>
public sealed record Mapping(
	IReadOnlyList<SheetSource> Sources,
	TemplateSlide Template,
	IReadOnlyList<TextMapping> Texts,
	IReadOnlyList<ImageMapping> Images);

/// <summary>A workbook file and how to open it.</summary>
public sealed record WorkbookFile(
	string Path,
	[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	string? Password = null,
	[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	string? Separator = null);

/// <summary>A worksheet that feeds a template slide.</summary>
public sealed record SheetSource(
	WorkbookFile Workbook,
	string Worksheet,
	[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	IReadOnlyList<string>? UsedColumns = null,
	[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	RowFilter? RowFilter = null);

/// <summary>A slide of a template; the first is 1.</summary>
public sealed record TemplateSlide(string Path, int Slide);

/// <summary>Placeholders and the columns that fill them.</summary>
public sealed record TextMapping(IReadOnlyList<string> Placeholders, IReadOnlyList<string> Columns);

/// <summary>Shapes, the columns that give their pictures and how the pictures are cut.</summary>
public sealed record ImageMapping(
	IReadOnlyList<string> Shapes,
	IReadOnlyList<string> Columns,
	IReadOnlyList<Crop> Crops,
	[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	string? FallbackImagePath = null);

#endregion

#region Row filter

/// <summary>Which rows of a worksheet are used.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "mode")]
[JsonDerivedType(typeof(AllRowFilter), "All")]
[JsonDerivedType(typeof(IndexRangeFilter), "IndexRange")]
[JsonDerivedType(typeof(PartitionBlockFilter), "PartitionBlock")]
public abstract record RowFilter;

/// <summary>Every row.</summary>
public sealed record AllRowFilter : RowFilter;

/// <summary>The rows from <paramref name="Start" /> to <paramref name="End" />, both included; the first is 1.</summary>
public sealed record IndexRangeFilter(int Start, int End) : RowFilter;

/// <summary>One of <paramref name="PartitionCount" /> equal blocks; the first block is 0.</summary>
public sealed record PartitionBlockFilter(int PartitionIndex, int PartitionCount) : RowFilter;

#endregion

#region Crop

/// <summary>A pair of coordinates.</summary>
public sealed record Point(float X, float Y);

/// <summary>A way to cut a picture to the size of its shape.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(AnchorCrop), "Anchor")]
[JsonDerivedType(typeof(InterestCrop), "Interest")]
public abstract record Crop;

/// <summary>A cut placed around a point of the picture or of a face.</summary>
public sealed record AnchorCrop(Point AnchorRatio, Point Pivot, AnchorType AnchorType) : Crop;

/// <summary>A cut around the most interesting part of the picture.</summary>
public sealed record InterestCrop(InterestType InterestType) : Crop;

#endregion

#region Compile

/// <summary>What a request would give.</summary>
/// <param name="Problems">What is wrong with the whole run.</param>
/// <param name="Worksheets">One entry for each chosen worksheet, in the order of the recipe.</param>
public sealed record CompileResult(IReadOnlyList<Problem> Problems, IReadOnlyList<CompiledWorksheet> Worksheets);

/// <summary>The presentation a run would make and what is in the way.</summary>
/// <param name="Rows">The rows left after the filter; <c>null</c> when the worksheet cannot be read.</param>
/// <param name="Problems">What blocks the run.</param>
/// <param name="Warnings">What does not.</param>
public sealed record CompiledWorksheet(
	string Workbook,
	string Worksheet,
	string Presentation,
	int? Rows,
	IReadOnlyList<Problem> Problems,
	IReadOnlyList<Problem> Warnings);

#endregion
