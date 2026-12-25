/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Generation
 * File: ProblemJsonConverter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using System.Text.Json.Serialization;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Shared;

namespace SlideFiller.Infrastructure.Generation.Serialization;

/// <summary>Writes a <see cref="Problem" /> as its fields and a <c>type</c> name.</summary>
internal sealed class ProblemJsonConverter : JsonConverter<Problem>
{
	/// <summary>Every problem that can be stored, by name.</summary>
	public static IReadOnlyDictionary<string, Type> Types { get; } = new Dictionary<string, Type>
	{
		["Generation.CompileFailed"] = typeof(CompileFailed),
		["Workbook.NotFound"] = typeof(WorkbookProblem.NotFound),
		["Workbook.Locked"] = typeof(WorkbookProblem.Locked),
		["Workbook.Corrupt"] = typeof(WorkbookProblem.Corrupt),
		["Workbook.PasswordRequired"] = typeof(WorkbookProblem.PasswordRequired),
		["Workbook.WrongPassword"] = typeof(WorkbookProblem.WrongPassword),
		["Workbook.NoRows"] = typeof(WorkbookProblem.NoRows),
		["Worksheet.NotFound"] = typeof(WorksheetProblem.NotFound),
		["Worksheet.InvalidRowFilter"] = typeof(WorksheetProblem.InvalidRowFilter),
		["Worksheet.NoRows"] = typeof(WorksheetProblem.NoRows),
		["Worksheet.ColumnNotFound"] = typeof(WorksheetProblem.ColumnNotFound),
		["Worksheet.DuplicateColumn"] = typeof(WorksheetProblem.DuplicateColumn),
		["Template.ShapeNotFound"] = typeof(TemplateProblem.ShapeNotFound),
		["Template.PlaceholderNotFound"] = typeof(TemplateProblem.PlaceholderNotFound),
		["Generation.NameMissing"] = typeof(GenerationProblem.NameMissing),
		["Generation.NameTaken"] = typeof(GenerationProblem.NameTaken),
		["Template.NotFound"] = typeof(TemplateProblem.NotFound),
		["Template.Locked"] = typeof(TemplateProblem.Locked),
		["Template.Corrupt"] = typeof(TemplateProblem.Corrupt),
		["Template.PasswordProtected"] = typeof(TemplateProblem.PasswordProtected),
		["Template.InvalidSlide"] = typeof(TemplateProblem.InvalidSlide),
		["Template.NothingToReplace"] = typeof(TemplateProblem.NothingToReplace),
		["Template.Changed"] = typeof(TemplateProblem.Changed),
		["Presentation.Locked"] = typeof(PresentationProblem.Locked),
		["Presentation.FolderNotWritable"] = typeof(PresentationProblem.FolderNotWritable),
		["Presentation.OverwritesInput"] = typeof(PresentationProblem.OverwritesInput),
		["Presentation.UsedByAnotherRun"] = typeof(PresentationProblem.UsedByAnotherRun),
		["Presentation.WillOverwrite"] = typeof(PresentationProblem.WillOverwrite),
		["Picture.LinkUnreachable"] = typeof(PictureProblem.LinkUnreachable),
		["Picture.NotAPicture"] = typeof(PictureProblem.NotAPicture),
		["Picture.TooLarge"] = typeof(PictureProblem.TooLarge),
		["Picture.PathNotFull"] = typeof(PictureProblem.PathNotFull),
		["Picture.CropFailed"] = typeof(PictureProblem.CropFailed),
		["Picture.ProcessingFailed"] = typeof(PictureProblem.ProcessingFailed),
		["Picture.FallbackNotFound"] = typeof(FallbackNotFound),
		["Daemon.DiskFull"] = typeof(DiskFullProblem),
		["Daemon.NotWritable"] = typeof(NotWritableProblem),
		["Daemon.Failed"] = typeof(UnexpectedProblem)
	};

	/// <inheritdoc />
	public override void Write(Utf8JsonWriter writer, Problem value, JsonSerializerOptions options)
	{
		// This runs while a worksheet ends, so a type that is not listed must not throw.
		if (!Types.Values.Contains(value.GetType())) value = new UnexpectedProblem(value.Message);
		var type = value.GetType();
		writer.WriteStartObject();
		writer.WriteString("type", Types.First(entry => entry.Value == type).Key);
		foreach (var property in JsonSerializer.SerializeToElement(value, type, options).EnumerateObject())
			property.WriteTo(writer);
		writer.WriteEndObject();
	}

	/// <inheritdoc />
	public override Problem Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		using var document = JsonDocument.ParseValue(ref reader);
		var root = document.RootElement;
		var name = root.GetProperty("type").GetString()!;
		if (Types.TryGetValue(name, out var type)) return (Problem)root.Deserialize(type, options)!;

		return new UnexpectedProblem(
			root.TryGetProperty("Message", out var message) || root.TryGetProperty("message", out message)
				? message.GetString()!
				: name);
	}
}
