/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol.Tests
 * File: ProblemNamesTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Reflection;
using FluentAssertions;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Domain.Settings;
using SlideFiller.Domain.Updates;
using SlideFiller.Protocol.Contract;
using SlideFiller.Shared;
using Xunit;
using Failure = SlideFiller.Shared.Problem;

namespace SlideFiller.Protocol.Tests;

/// <summary>The table that names the problems of the daemon on the wire.</summary>
public sealed class ProblemNamesTests
{
	/// <summary>Every problem type of the daemon has a name of its own.</summary>
	[Fact]
	public void ToWire_EveryProblemType_HasItsOwnName()
	{
		var types = Directory.EnumerateFiles(AppContext.BaseDirectory, "SlideFiller.*.dll")
			.Where(path => !path.EndsWith(".Tests.dll", StringComparison.Ordinal))
			.Select(path => Assembly.Load(Path.GetFileNameWithoutExtension(path)))
			.SelectMany(assembly => assembly.GetTypes())
			.Where(type => !type.IsAbstract && type.IsAssignableTo(typeof(Failure)))
			.ToList();

		types.Where(type => !ProblemNames.Lists(type)).Should().BeEmpty();
		types.Should().HaveCountGreaterThan(30);
	}

	/// <summary>A problem keeps its data under the names of the contract.</summary>
	[Fact]
	public void ToWire_CopiesTheData()
	{
		(Failure Given, Contract.Problem Expected)[] cases =
		[
			(new WorkbookProblem.Locked("/a"), new PathProblem("Workbook.Locked", "", "/a")),
			(new WorksheetProblem.NotFound("/a", "S"), new SheetProblem("Worksheet.NotFound", "", "/a", "S")),
			(new TemplateProblem.Locked("/t"), new PathProblem("Template.Locked", "", "/t")),
			(new TemplateProblem.Changed("/t", 2), new SlideProblem("Template.Changed", "", "/t", 2)),
			(new PresentationProblem.WillOverwrite("/o"), new PathProblem("Presentation.WillOverwrite", "", "/o")),
			(new PictureProblem.CropFailed("C", "s"), new PictureSourceProblem("Picture.CropFailed", "", "C", "s")),
			(new PictureProblem.LinkUnreachable(null, "s", 404),
				new LinkProblem("Picture.LinkUnreachable", "", null, "s", 404)),
			(new FallbackNotFound("/f"), new PathProblem("Picture.FallbackNotFound", "", "/f")),
			(new UpdateProblem.CheckFailed("x"), new PlainProblem("Update.CheckFailed", "")),
			(new DiskFullProblem("/f"), new PathProblem("Daemon.DiskFull", "", "/f")),
			(new NotWritableProblem("/f"), new PathProblem("Daemon.NotWritable", "", "/f")),
			(new UnexpectedProblem("x"), new PlainProblem("Daemon.Failed", ""))
		];

		foreach (var (given, expected) in cases)
			ProblemNames.ToWire(given).Should().Be(expected with { Message = given.Message });
	}

	/// <summary>The fields of refused settings are paths in the names of the wire.</summary>
	[Fact]
	public void ToWire_SettingsOutOfRange_NamesFieldsInCamelCase()
	{
		var wire = ProblemNames.ToWire(new SettingProblem.OutOfRange(["Performance.MaxConcurrentWorksheets"]));

		wire.Should().BeOfType<FieldsProblem>().Which.Fields.Should().Equal("performance.maxConcurrentWorksheets");
	}

	/// <summary>A problem nobody listed is a failure of the daemon.</summary>
	[Fact]
	public void ToWire_UnlistedProblem_IsDaemonFailed()
	{
		ProblemNames.ToWire(new Unlisted()).Should().Be(new PlainProblem("Daemon.Failed", "Odd."));
	}

	private sealed record Unlisted : Failure
	{
		public override string Message => "Odd.";
	}
}
