/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Recipe
 * File: Instructions.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using System.Text.Json.Serialization;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Images.Cropping;
namespace SlideGenerator.Domain.Recipes;

#region Base

/// <summary>
///     Defines a mapping between one or more workbook columns and the slide targets they fill.
/// </summary>
public abstract record Instruction
{
    /// <summary>Gets the columns whose values feed the instruction.</summary>
    public abstract IReadOnlyList<ColumnIdentifier> Columns { get; init; }
}

#endregion

#region Text

/// <summary>
///     Defines a mapping between one or more columns and one or more text placeholders in a slide.
/// </summary>
/// <param name="Placeholders">The set of placeholder tags (e.g., "{{Name}}") to be replaced.</param>
/// <param name="Columns">The list of columns whose values will provide the replacement text.</param>
public record TextInstruction(
    [property: JsonPropertyOrder(0)] IReadOnlySet<string> Placeholders,
    IReadOnlyList<ColumnIdentifier> Columns) : Instruction
{
    /// <inheritdoc />
    [JsonPropertyOrder(1)]
    public override IReadOnlyList<ColumnIdentifier> Columns { get; init; } = Columns;

    /// <summary>
    ///     Returns this instruction with null placeholders/columns replaced by empty collections.
    /// </summary>
    internal TextInstruction Normalized()
    {
        // Runtime values can be null: System.Text.Json does not enforce nullable annotations.
        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        return this with { Placeholders = Placeholders ?? new HashSet<string>(), Columns = Columns ?? [] };
    }
}

#endregion

#region Image

/// <summary>
///     Defines the processing rules for image transformations.
/// </summary>
/// <param name="RoiOptions">
///     Ordered fallback chain of ROI options. The resolver tries each in order and uses the
///     first that succeeds. If all anchor options fail, the image-center crop is used.
/// </param>
[JsonConverter(typeof(ImageEditInstructionConverter))]
public readonly record struct ImageEditInstruction(IReadOnlyList<RoiOption> RoiOptions);

/// <summary>
///     Defines a mapping between one or more Excel columns and one or more image shapes in a slide.
///     Includes rules for image processing and fallback behavior.
/// </summary>
/// <param name="Shapes">The set of target PowerPoint shapes to be filled with images.</param>
/// <param name="Columns">The list of Excel columns providing image URIs or paths.</param>
/// <param name="ImageEditInstruction">The processing rules (ROI, crop, resize) for the images.</param>
/// <param name="FallbackImagePath">Optional path to a default image if the source is missing or invalid.</param>
public record ImageInstruction(
    [property: JsonPropertyOrder(0)] IReadOnlySet<ShapeIdentifier> Shapes,
    IReadOnlyList<ColumnIdentifier> Columns,
    [property: JsonPropertyOrder(2)] ImageEditInstruction ImageEditInstruction,
    string? FallbackImagePath = null) : Instruction
{
    /// <inheritdoc />
    [JsonPropertyOrder(1)]
    public override IReadOnlyList<ColumnIdentifier> Columns { get; init; } = Columns;

    /// <summary>
    ///     Gets the normalized absolute path to the fallback image.
    /// </summary>
    [JsonPropertyOrder(3)]
    public string? FallbackImagePath
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value) ? null : Path.GetFullPath(value);
    } = FallbackImagePath;

    /// <summary>
    ///     Returns this instruction with null shapes/columns replaced by empty collections, a default image
    ///     edit instruction given no ROI options, and its ROI options normalized as well.
    /// </summary>
    internal ImageInstruction Normalized()
    {
        // Runtime values can be null: System.Text.Json does not enforce nullable annotations.
        // ReSharper disable NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        return this with
        {
            Shapes = Shapes ?? new HashSet<ShapeIdentifier>(),
            Columns = Columns ?? [],
            ImageEditInstruction = ImageEditInstruction with { RoiOptions = ImageEditInstruction.RoiOptions ?? [] }
        };
        // ReSharper restore NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
    }
}

#endregion
/// <summary>
///     Reads and writes <see cref="ImageEditInstruction" /> as <c>{"roiOptions":[...]}</c> and reads a JSON
///     <c>null</c> as the default value, because a struct cannot be null.
/// </summary>
internal sealed class ImageEditInstructionConverter : JsonConverter<ImageEditInstruction>
{
    /// <inheritdoc />
    public override bool HandleNull => true;

    /// <inheritdoc />
    public override ImageEditInstruction Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return default;
        var raw = JsonSerializer.Deserialize<Raw>(ref reader, options);
        return new ImageEditInstruction(raw?.RoiOptions ?? []);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, ImageEditInstruction value, JsonSerializerOptions options)
    {
        JsonSerializer.Serialize(writer, new Raw(value.RoiOptions), options);
    }

    private sealed record Raw(IReadOnlyList<RoiOption>? RoiOptions);
}
