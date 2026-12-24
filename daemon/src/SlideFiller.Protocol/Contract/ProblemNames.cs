/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: ProblemNames.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Domain.Settings;
using SlideFiller.Domain.Updates;
using SlideFiller.Shared;
using Failure = SlideFiller.Shared.Problem;

namespace SlideFiller.Protocol.Contract;

/// <summary>The names of the problems and of the log content on the wire, each with the shape it has there.</summary>
public static class ProblemNames
{
	private const string Unforeseen = "Daemon.Failed";

	private static readonly Dictionary<string, Type> ProblemShapes = [];
	private static readonly Dictionary<Type, Func<Failure, Problem>> Raised = [];

	static ProblemNames()
	{
		Add("Workbook.NotFound", (string n, WorkbookProblem.NotFound p) => new PathProblem(n, p.Message, p.Path));
		Add("Workbook.Locked", (string n, WorkbookProblem.Locked p) => new PathProblem(n, p.Message, p.Path));
		Add("Workbook.Corrupt", (string n, WorkbookProblem.Corrupt p) => new PathProblem(n, p.Message, p.Path));
		Add("Workbook.PasswordRequired", (string n, WorkbookProblem.PasswordRequired p) => new PathProblem(n, p.Message, p.Path));
		Add("Workbook.WrongPassword", (string n, WorkbookProblem.WrongPassword p) => new PathProblem(n, p.Message, p.Path));
		Add("Workbook.NoRecords", (string n, WorkbookProblem.NoRecords p) => new PathProblem(n, p.Message, p.Path));
		Add("Worksheet.NotFound",
			(string n, WorksheetProblem.NotFound p) => new SheetProblem(n, p.Message, p.Path, p.Worksheet));
		Add("Worksheet.InvalidRowFilter",
			(string n, WorksheetProblem.InvalidRowFilter p) => new SheetProblem(n, p.Message, p.Path, p.Worksheet));
		Add("Worksheet.NoRecords",
			(string n, WorksheetProblem.NoRecords p) => new SheetProblem(n, p.Message, p.Path, p.Worksheet));
		Add("Template.NotFound", (string n, TemplateProblem.NotFound p) => new PathProblem(n, p.Message, p.Path));
		Add("Template.Locked", (string n, TemplateProblem.Locked p) => new PathProblem(n, p.Message, p.Path));
		Add("Template.Corrupt", (string n, TemplateProblem.Corrupt p) => new PathProblem(n, p.Message, p.Path));
		Add("Template.PasswordProtected", (string n, TemplateProblem.PasswordProtected p) => new PathProblem(n, p.Message, p.Path));
		Add("Template.InvalidSlide",
			(string n, TemplateProblem.InvalidSlide p) => new SlideProblem(n, p.Message, p.Path, p.Slide));
		Add("Template.NothingToReplace",
			(string n, TemplateProblem.NothingToReplace p) => new SlideProblem(n, p.Message, p.Path, p.Slide));
		Add("Template.Changed",
			(string n, TemplateProblem.Changed p) => new SlideProblem(n, p.Message, p.Path, p.Slide));
		Add("Output.Locked", (string n, OutputProblem.Locked p) => new PathProblem(n, p.Message, p.Path));
		Add("Output.FolderNotWritable", (string n, OutputProblem.FolderNotWritable p) => new PathProblem(n, p.Message, p.Path));
		Add("Output.OverwritesInput", (string n, OutputProblem.OverwritesInput p) => new PathProblem(n, p.Message, p.Path));
		Add("Output.UsedByAnotherRun", (string n, OutputProblem.UsedByAnotherRun p) => new PathProblem(n, p.Message, p.Path));
		Add("Output.WillOverwrite", (string n, OutputProblem.WillOverwrite p) => new PathProblem(n, p.Message, p.Path));
		Add("Picture.LinkUnreachable",
			(string n, PictureProblem.LinkUnreachable p) => new LinkProblem(n, p.Message, p.Column, p.Source, p.Status));
		Add("Picture.NotAPicture",
			(string n, PictureProblem.NotAPicture p) => new PictureSourceProblem(n, p.Message, p.Column, p.Source));
		Add("Picture.TooLarge",
			(string n, PictureProblem.TooLarge p) => new PictureSourceProblem(n, p.Message, p.Column, p.Source));
		Add("Picture.PathNotFull",
			(string n, PictureProblem.PathNotFull p) => new PictureSourceProblem(n, p.Message, p.Column, p.Source));
		Add("Picture.CropFailed",
			(string n, PictureProblem.CropFailed p) => new PictureSourceProblem(n, p.Message, p.Column, p.Source));
		Add("Picture.FallbackNotFound", (string n, FallbackNotFound p) => new PathProblem(n, p.Message, p.Path));
		Add("Settings.OutOfRange",
			(string n, SettingProblem.OutOfRange p) => new FieldsProblem(n, p.Message, p.Fields.Select(CamelCased).ToList()));
		Add("Update.CheckFailed", (string n, UpdateProblem.CheckFailed p) => new PlainProblem(n, p.Message));
		Add("Update.DownloadFailed", (string n, UpdateProblem.DownloadFailed p) => new PlainProblem(n, p.Message));
		Add(Unforeseen, (string n, UnexpectedProblem p) => new PlainProblem(n, p.Message));

		Add("Generation.CompileFailed", (string n, CompileFailed p) => new CompileProblem(n, p.Message,
			p.Jobs.Select(job => new CompiledJob(job.Workbook, job.Worksheet, job.Output, job.Records,
				job.Problems.Select(ToWire).ToList(), job.Warnings.Select(ToWire).ToList())).ToList()));
		ProblemShapes.Add("Protocol.UnknownMessage", typeof(PlainProblem));
		ProblemShapes.Add("Protocol.InvalidBody", typeof(PlainProblem));
	}

	/// <summary>The shape of each problem.</summary>
	public static IReadOnlyDictionary<string, Type> Problems => ProblemShapes;

	/// <summary>The shape of each log content that is not a problem.</summary>
	public static IReadOnlyDictionary<string, Type> Contents { get; } = new Dictionary<string, Type>
	{
		["Workflow.Paused"] = typeof(PlainContent),
		["Workflow.Resumed"] = typeof(PlainContent),
		["Workflow.Stopped"] = typeof(PlainContent),
		["Workbook.Opened"] = typeof(PlainContent),
		["Job.Waiting"] = typeof(PlainContent),
		["Job.Started"] = typeof(PlainContent),
		["Job.Resumed"] = typeof(PlainContent),
		["Job.Paused"] = typeof(PlainContent),
		["Job.Stopped"] = typeof(PlainContent),
		["Job.StartedOver"] = typeof(PlainContent),
		["Job.SlideLinksRemoved"] = typeof(PlainContent),
		["Job.NothingToCreate"] = typeof(PlainContent),
		["Slide.Done"] = typeof(PlainContent),
		["Workflow.Started"] = typeof(FilesContent),
		["Workflow.Finished"] = typeof(SummaryContent),
		["Job.Read"] = typeof(RecordsContent),
		["Job.RecordsChanged"] = typeof(ChangeContent),
		["Job.Saved"] = typeof(SavedContent),
		["Slide.TextsFilled"] = typeof(CountContent),
		["Picture.Placed"] = typeof(PlacedContent),
		["Picture.Missing"] = typeof(MissingContent)
	};

	/// <summary>Checks whether a problem of the daemon has a name of its own.</summary>
	/// <param name="problem">The type of the problem.</param>
	public static bool Lists(Type problem)
	{
		return Raised.ContainsKey(problem);
	}

	/// <summary>Gives a problem of the daemon its wire form; one without a name becomes <c>Daemon.Failed</c>.</summary>
	/// <param name="problem">What the daemon found.</param>
	public static Problem ToWire(Failure problem)
	{
		return Raised.TryGetValue(problem.GetType(), out var convert)
			? convert(problem)
			: new PlainProblem(Unforeseen, problem.Message);
	}

	private static void Add<T, TShape>(string name, Func<string, T, TShape> convert)
		where T : Failure
		where TShape : Problem
	{
		Raised.Add(typeof(T), problem => convert(name, (T)problem));
		ProblemShapes.Add(name, typeof(TShape));
	}

	private static string CamelCased(string path)
	{
		return string.Join('.', path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
	}
}
