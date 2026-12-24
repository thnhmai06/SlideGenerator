/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: Problems.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json.Serialization;

namespace SlideFiller.Protocol.Contract;

/// <summary>Something a log line, an error or a finding is about, named by <paramref name="Type" />.</summary>
public abstract record LogContent([property: JsonPropertyOrder(-2)] string Type);

/// <summary>What went wrong, as data and one English sentence.</summary>
public abstract record Problem(string Type, [property: JsonPropertyOrder(-1)] string Message) : LogContent(Type);

/// <summary>A problem without data, and any problem of a type the reader does not know.</summary>
public sealed record PlainProblem(string Type, string Message) : Problem(Type, Message);

/// <summary>A problem with a file or a folder.</summary>
public sealed record PathProblem(string Type, string Message, string Path) : Problem(Type, Message);

/// <summary>A problem with a worksheet.</summary>
public sealed record SheetProblem(string Type, string Message, string Path, string Worksheet)
	: Problem(Type, Message);

/// <summary>A problem with a column the recipe names.</summary>
public sealed record ColumnProblem(string Type, string Message, string Path, string Worksheet, string Column)
	: Problem(Type, Message);

/// <summary>A problem with a shape the recipe names.</summary>
public sealed record ShapeProblem(string Type, string Message, string Path, int Slide, string Shape)
	: Problem(Type, Message);

/// <summary>A problem with a placeholder the recipe fills.</summary>
public sealed record PlaceholderProblem(string Type, string Message, string Path, int Slide, string Placeholder)
	: Problem(Type, Message);

/// <summary>A run name another run has.</summary>
public sealed record NameProblem(string Type, string Message, string Name) : Problem(Type, Message);

/// <summary>A problem with a slide of a template.</summary>
public sealed record SlideProblem(string Type, string Message, string Path, int Slide) : Problem(Type, Message);

/// <summary>A problem with the picture a cell points to.</summary>
public sealed record PictureSourceProblem(string Type, string Message, string? Column, string Source)
	: Problem(Type, Message);

/// <summary>A link or a local file that cannot be reached.</summary>
/// <param name="Status">The HTTP status, when a server answered.</param>
public sealed record LinkProblem(string Type, string Message, string? Column, string Source, int? Status)
	: Problem(Type, Message);

/// <summary>A run that was not started.</summary>
public sealed record CompileProblem(
	string Type,
	string Message,
	IReadOnlyList<Problem> Problems,
	IReadOnlyList<CompiledWorksheet> Worksheets)
	: Problem(Type, Message);

/// <summary>Settings that are not allowed, named by their paths.</summary>
public sealed record FieldsProblem(string Type, string Message, IReadOnlyList<string> Fields)
	: Problem(Type, Message);
