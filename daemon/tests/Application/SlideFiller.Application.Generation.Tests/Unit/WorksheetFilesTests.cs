/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation.Tests
 * File: WorksheetFilesTests.cs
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
using SlideFiller.Infrastructure.Storage.Services;
using Xunit;

namespace SlideFiller.Application.Generation.Tests.Unit;

/// <summary>
///     Unit tests for <see cref="WorksheetFiles" />: the files of a worksheet, how they are written and the cleanup
///     used when the job does not finish.
/// </summary>
public sealed class WorksheetFilesTests
{
	private static readonly ILog Logger = Substitute.For<ILog>();

	/// <summary>Discarding removes the working folder, never the result.</summary>
	[Fact]
	public void Discard_WorkAndResultExist_KeepsOnlyTheResult()
	{
		var folder = Directory.CreateTempSubdirectory();
		try
		{
			var output = OutputIn(folder);
			File.WriteAllText(output.Result, "previous result");
			File.WriteAllText(Path.Combine(output.Folder, "a.png"), "picture");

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

	/// <summary>Equal pictures are one file, named by the hash of its bytes.</summary>
	[Fact]
	public void Store_EqualPictures_AreOneFileNamedByTheirHash()
	{
		var folder = Directory.CreateTempSubdirectory();
		try
		{
			var output = OutputIn(folder);
			byte[] png = [0x89, 0x50, 1, 2];

			var first = output.Store(new LocalFileStore(), new MemoryStream(png));
			var second = output.Store(new LocalFileStore(), new MemoryStream(png));

			first.Should().Be(Convert.ToHexStringLower(SHA256.HashData(png)) + ".png").And.Be(second);
			Directory.GetFiles(output.Folder).Should().ContainSingle();
			File.ReadAllBytes(Path.Combine(output.Folder, first)).Should().Equal(png);
		}
		finally
		{
			folder.Delete(true);
		}
	}

	private static WorksheetFiles OutputIn(DirectoryInfo folder)
	{
		var output = new WorksheetFiles(Path.Combine(folder.FullName, "a.pptx"),
			Path.Combine(folder.FullName, "working"));
		Directory.CreateDirectory(output.Folder);
		return output;
	}
}
