/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: GenerationRoutes.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Mediator;
using SlideFiller.Application.Generation.Messages;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Protocol.Contract;
using AppResultType = SlideFiller.Application.Generation.Models.ResultType;
using AppRequest = SlideFiller.Application.Generation.Models.GenerationRequest;
using CompiledWorksheet = SlideFiller.Protocol.Contract.CompiledWorksheet;
using Documents = SlideFiller.Domain.Documents.Workbooks;
using Mapping = SlideFiller.Protocol.Contract.Mapping;
using Recipes = SlideFiller.Domain.Generation.Recipes;
using RowFilter = SlideFiller.Protocol.Contract.RowFilter;

namespace SlideFiller.Server.Routes;

/// <summary>The requests that make presentations.</summary>
internal static class GenerationRoutes
{
	public static void Add(Router router, ISender sender)
	{
		router.On<GenerationRequest, CompileResult>("generation.compile", request =>
		{
			var message = new CompileGeneration(Translate(request));
			return async () =>
			{
				var (problems, sheets) = await sender.Send(message).ConfigureAwait(false);
				return new CompileResult([.. problems.Select(ProblemNames.ToWire)],
				[
					.. sheets.Select(sheet => new CompiledWorksheet(sheet.Workbook, sheet.Worksheet, sheet.Presentation, sheet.Rows,
						[.. sheet.Problems.Select(ProblemNames.ToWire)], [.. sheet.Warnings.Select(ProblemNames.ToWire)]))
				]);
			};
		});
		router.On<GenerationRequest, RunStarted>("generation.run", request =>
		{
			var message = new RunGeneration(Translate(request));
			return async () => new RunStarted(await sender.Send(message).ConfigureAwait(false));
		});
	}

	public static Documents.RowFilter Translate(RowFilter filter)
	{
		return filter switch
		{
			Protocol.Contract.IndexRangeFilter range => new Documents.IndexRangeFilter(range.Start, range.End),
			Protocol.Contract.PartitionBlockFilter block => new Documents.PartitionBlockFilter(block.PartitionIndex, block.PartitionCount),
			_ => new Documents.AllRowFilter()
		};
	}

	private static AppRequest Translate(GenerationRequest request)
	{
		return new AppRequest(request.Name.Normalize(), Paths.Full(request.SaveFolder), (AppResultType)request.PresentationType,
			request.AllowLocalPaths, request.FillNotes,
			new Recipes.Recipe([.. request.Recipe.Mappings.Select(Translate)]));
	}

	private static Recipes.Mapping Translate(Mapping mapping)
	{
		return new Recipes.Mapping(
			[.. mapping.Sources.Select(Translate)],
			new PresentationSource(Paths.Template(mapping.Template.Path), new SlideIdentifier(mapping.Template.Slide)),
			[
				.. mapping.Texts.Select(text => new TextInstruction(text.Placeholders.ToHashSet(),
					[.. text.Columns.Select(column => new ColumnIdentifier(column))]))
			],
			[
				.. mapping.Images.Select(image => new ImageInstruction(
					image.Shapes.Select(shape => new ShapeIdentifier(shape)).ToHashSet(),
					[.. image.Columns.Select(column => new ColumnIdentifier(column))],
					new ImageEditInstruction([.. image.Crops.Select(Translate)]),
					image.FallbackImagePath is null ? null : Paths.Full(image.FallbackImagePath)))
			]);
	}

	private static WorksheetSource Translate(SheetSource source)
	{
		return new WorksheetSource(Paths.Workbook(source.Workbook), new WorksheetIdentifier(source.Worksheet),
			source.UsedColumns?.Select(column => new ColumnIdentifier(column)).ToHashSet(),
			source.RowFilter is null ? null : Translate(source.RowFilter));
	}

	private static RoiOption Translate(Crop crop)
	{
		return crop switch
		{
			AnchorCrop anchor => new AnchorOption
			{
				Type = anchor.AnchorType,
				Ratio = new(anchor.AnchorRatio.X, anchor.AnchorRatio.Y),
				Pivot = new(anchor.Pivot.X, anchor.Pivot.Y)
			},
			InterestCrop interest => new InterestOption { Type = interest.InterestType },
			_ => throw new ArgumentException("Unknown kind of crop.")
		};
	}
}
