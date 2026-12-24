/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation.Tests
 * File: WorksheetOutputTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Application.Logging.Ports;
using NSubstitute;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Infrastructure.Storage.Services;
using Xunit;

namespace SlideFiller.Application.Generation.Tests.Unit;

/// <summary>
///     Unit tests for <see cref="WorksheetOutput" />: the working (partial) path a job writes to and the cleanup
///     used when the job does not finish.
/// </summary>
public sealed class WorksheetOutputTests
{
	private static readonly ILog Logger = Substitute.For<ILog>();

	/// <summary>Verifies the working path keeps the presentation extension and sits next to the final output.</summary>
	/// <param name="outputPath">The final output path.</param>
	/// <param name="expected">The expected working path.</param>
	[Theory]
	[InlineData(@"C:\o\a.pptx", @"C:\o\a.partial.pptx")]
	[InlineData(@"C:\o\a.b.pptx", @"C:\o\a.b.partial.pptx")]
	[InlineData(@"C:\o\a.potx", @"C:\o\a.partial.potx")]
	[InlineData("a.pptx", "a.partial.pptx")]
	[InlineData("name", "name.partial")]
	public void GetPartialPath_GivenOutputPath_ReturnsWorkingPathBesideIt(string outputPath, string expected)
	{
		WorksheetOutput.GetPartialPath(outputPath).Should().Be(Path.GetFullPath(expected));
	}

	/// <summary>The working file is a copy of the template, and a read-only template must not make it unwritable.</summary>
	[Fact]
	public void CopyFile_ReadOnlySource_MakesAWritableCopy()
	{
		var dir = CreateTempDir();
		var template = Path.Combine(dir, "template.pptx");
		var copy = Path.Combine(dir, "copy.pptx");
		File.WriteAllText(template, "slides");
		File.SetAttributes(template, FileAttributes.ReadOnly);

		try
		{
			new LocalFileStore().CopyFile(template, copy, true);

			File.GetAttributes(copy).Should().NotHaveFlag(FileAttributes.ReadOnly);
			File.GetAttributes(template).Should().HaveFlag(FileAttributes.ReadOnly);
		}
		finally
		{
			File.SetAttributes(template, FileAttributes.Normal);
			Directory.Delete(dir, true);
		}
	}

	/// <summary>Verifies <see cref="WorksheetOutput.DiscardPartial" /> deletes an existing working file.</summary>
	[Fact]
	public void DiscardPartial_PartialFileExists_DeletesIt()
	{
		var dir = CreateTempDir();
		var outputPath = Path.Combine(dir, "output.pptx");
		var partialPath = WorksheetOutput.GetPartialPath(outputPath);
		File.WriteAllText(partialPath, "half-written");

		try
		{
			WorksheetOutput.DiscardPartial(new LocalFileStore(), outputPath, Logger);

			File.Exists(partialPath).Should().BeFalse();
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	/// <summary>Verifies <see cref="WorksheetOutput.DiscardPartial" /> does not throw when no working file exists.</summary>
	[Fact]
	public void DiscardPartial_PartialFileMissing_DoesNotThrow()
	{
		var dir = CreateTempDir();
		var outputPath = Path.Combine(dir, "output.pptx");

		try
		{
			var act = () => WorksheetOutput.DiscardPartial(new LocalFileStore(), outputPath, Logger);

			act.Should().NotThrow();
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	/// <summary>Verifies <see cref="WorksheetOutput.DiscardPartial" /> leaves the finished result next to it untouched.</summary>
	[Fact]
	public void DiscardPartial_FinalOutputExists_IsNotDeleted()
	{
		var dir = CreateTempDir();
		var outputPath = Path.Combine(dir, "output.pptx");
		File.WriteAllText(outputPath, "previous result");

		try
		{
			WorksheetOutput.DiscardPartial(new LocalFileStore(), outputPath, Logger);

			File.Exists(outputPath).Should().BeTrue();
			File.ReadAllText(outputPath).Should().Be("previous result");
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	private static string CreateTempDir()
	{
		var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		return dir;
	}

	/// <summary>A save that dies half way leaves the rows saved before it untouched.</summary>
	[Fact]
	public void SavePartial_SaveFails_KeepsTheWorkingFile()
	{
		var folder = Directory.CreateTempSubdirectory();
		try
		{
			var output = Path.Combine(folder.FullName, "a.pptx");
			File.WriteAllText(WorksheetOutput.GetPartialPath(output), "ten rows");
			var presentation = Substitute.For<Presentation>();
			presentation.When(p => p.Save(Arg.Any<string>())).Do(call =>
			{
				File.WriteAllText(call.Arg<string>(), "half");
				throw new IOException("disk full");
			});

			var act = () => WorksheetOutput.SavePartial(new LocalFileStore(), presentation, output);

			act.Should().Throw<IOException>();
			File.ReadAllText(WorksheetOutput.GetPartialPath(output)).Should().Be("ten rows");
			WorksheetOutput.DiscardPartial(new LocalFileStore(), output, Logger);
			folder.GetFiles().Should().BeEmpty("discarding also removes the half-written save");
		}
		finally
		{
			folder.Delete(true);
		}
	}
}