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

using System.Security.Cryptography;
using FluentAssertions;
using SlideFiller.Application.Logging.Ports;
using NSubstitute;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Infrastructure.Storage.Services;
using Xunit;

namespace SlideFiller.Application.Generation.Tests.Unit;

/// <summary>
///     Unit tests for <see cref="WorksheetOutput" />: the files of a worksheet, how they are written and the cleanup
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

	/// <summary>Discarding removes the partial file and the working folder, never the result.</summary>
	[Fact]
	public void Discard_WorkAndResultExist_KeepsOnlyTheResult()
	{
		var folder = Directory.CreateTempSubdirectory();
		try
		{
			var output = OutputIn(folder);
			File.WriteAllText(output.Result, "previous result");
			File.WriteAllText(output.Partial, "half-written");
			File.WriteAllText(output.Light, "slides");

			output.Discard(new LocalFileStore(), Logger);
			var again = () => output.Discard(new LocalFileStore(), Logger);

			again.Should().NotThrow();
			Directory.Exists(output.Folder).Should().BeFalse();
			folder.GetFiles().Should().ContainSingle().Which.FullName.Should().Be(output.Result);
		}
		finally
		{
			folder.Delete(true);
		}
	}

	/// <summary>Equal pictures are one file, named by the hash of its bytes and their kind.</summary>
	[Fact]
	public void Store_EqualPictures_AreOneFileNamedByTheirHash()
	{
		var folder = Directory.CreateTempSubdirectory();
		try
		{
			var output = OutputIn(folder);
			byte[] jpeg = [0xFF, 0xD8, 1, 2];

			var first = output.Store(new LocalFileStore(), new MemoryStream(jpeg));
			var second = output.Store(new LocalFileStore(), new MemoryStream(jpeg));

			first.Should().Be(Convert.ToHexStringLower(SHA256.HashData(jpeg)) + ".jpg").And.Be(second);
			Directory.GetFiles(output.Folder).Should().ContainSingle();
			File.ReadAllBytes(Path.Combine(output.Folder, first)).Should().Equal(jpeg);
		}
		finally
		{
			folder.Delete(true);
		}
	}

	private static string CreateTempDir()
	{
		var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		return dir;
	}

	/// <summary>A save that dies half way leaves the slides saved before it untouched.</summary>
	[Fact]
	public void Save_Fails_KeepsTheLightPresentation()
	{
		var folder = Directory.CreateTempSubdirectory();
		try
		{
			var output = OutputIn(folder);
			File.WriteAllText(output.Light, "ten rows");
			var presentation = Substitute.For<Presentation>();
			presentation.When(p => p.Save(Arg.Any<string>())).Do(call =>
			{
				File.WriteAllText(call.Arg<string>(), "half");
				throw new IOException("disk full");
			});

			var act = () => output.Save(new LocalFileStore(), presentation);

			act.Should().Throw<IOException>();
			File.ReadAllText(output.Light).Should().Be("ten rows");
		}
		finally
		{
			folder.Delete(true);
		}
	}

	private static WorksheetOutput OutputIn(DirectoryInfo folder)
	{
		var output = new WorksheetOutput(Path.Combine(folder.FullName, "a.pptx"),
			Path.Combine(folder.FullName, "working"));
		Directory.CreateDirectory(output.Folder);
		return output;
	}
}
