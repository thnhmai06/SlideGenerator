/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: OpenProblemTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using FluentAssertions;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Infrastructure.Documents.Services;
using SlideFiller.Shared;
using Syncfusion.Presentation;
using Xunit;

namespace SlideFiller.Infrastructure.Documents.Tests.Integration;

/// <summary>Verifies which problem a file that cannot be opened gives.</summary>
[Trait("Category", "Integration")]
public sealed class OpenProblemTests : IDisposable
{
	private readonly string _folder = Directory.CreateTempSubdirectory("sg-open-").FullName;
	private readonly OpenXmlPresentationService _presentations = new(new MustacheEngine());
	private readonly ExcelWorkbookService _workbooks = new();

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <inheritdoc />
	public void Dispose()
	{
		Directory.Delete(_folder, true);
	}

	/// <summary>A file or a folder that is not there cannot be reached.</summary>
	[Theory]
	[InlineData("missing.xlsx")]
	[InlineData("missing/data.csv")]
	public async Task OpenWorkbookAsync_Missing_GivesNotFound(string name)
	{
		var path = Path.Combine(_folder, name);

		(await Problem(path)).Should().Be(new WorkbookProblem.NotFound(path));
	}

	/// <summary>A workbook held by another program says so.</summary>
	[Fact]
	public async Task OpenWorkbookAsync_HeldByAnother_GivesLocked()
	{
		var path = Copy("formats/People.xlsx");
		await using var holder = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

		(await Problem(path)).Should().Be(new WorkbookProblem.Locked(path));
	}

	/// <summary>Content that is not a workbook is corrupt, whatever the extension claims.</summary>
	[Theory]
	[InlineData("garbage.xlsx")]
	[InlineData("garbage.xls")]
	[InlineData("garbage.xlsb")]
	[InlineData("empty.xlsx")]
	public async Task OpenWorkbookAsync_NotAWorkbook_GivesCorrupt(string name)
	{
		var path = Path.Combine(_folder, name);
		await File.WriteAllTextAsync(path, name.StartsWith("empty") ? "" : "this is not a workbook at all", Ct);

		(await Problem(path)).Should().Be(new WorkbookProblem.Corrupt(path));
	}

	/// <summary>A workbook cut off in the middle is corrupt.</summary>
	[Theory]
	[InlineData("formats/People.xlsx")]
	[InlineData("formats/People.xls")]
	[InlineData("formats/10x10.xlsb")]
	public async Task OpenWorkbookAsync_Truncated_GivesCorrupt(string fixture)
	{
		var path = Copy(fixture);
		var bytes = await File.ReadAllBytesAsync(path, Ct);
		await File.WriteAllBytesAsync(path, bytes[..(bytes.Length / 3)], Ct);

		(await Problem(path)).Should().Be(new WorkbookProblem.Corrupt(path));
	}

	/// <summary>An encrypted workbook needs a password, and the right one.</summary>
	[Theory]
	[InlineData("formats/People-protected.xlsx")]
	[InlineData("formats/Encrypted.xls")]
	public async Task OpenWorkbookAsync_Encrypted_TellsRequiredFromWrong(string fixture)
	{
		var path = Copy(fixture);

		(await Problem(path)).Should().Be(new WorkbookProblem.PasswordRequired(path));
		(await Problem(path, "nope")).Should().Be(new WorkbookProblem.WrongPassword(path));
		var opened = await _workbooks.OpenWorkbookAsync(new WorkbookIdentifier(path, "secret"), Ct);
		opened.Require().Worksheets.Select(sheet => sheet.Name).Should().Contain("People");
	}

	/// <summary>A template fails the same way, with problems of its own.</summary>
	[Fact]
	public async Task OpenPresentationAsync_Unusable_GivesTheTemplateProblem()
	{
		var missing = Path.Combine(_folder, "missing.pptx");
		var garbage = Path.Combine(_folder, "garbage.pptx");
		await File.WriteAllTextAsync(garbage, "not a presentation", Ct);
		var held = Copy("Template.pptx");
		await using var holder = new FileStream(held, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
		var locked = Path.Combine(_folder, "secret.pptx");
		using (var presentation = Syncfusion.Presentation.Presentation.Create())
		{
			presentation.Slides.Add(SlideLayoutType.Blank);
			presentation.Encrypt("secret");
			await using var file = File.Create(locked);
			presentation.Save(file);
		}

		(await Problem(missing)).Should().Be(new TemplateProblem.NotFound(missing));
		(await Problem(garbage)).Should().Be(new TemplateProblem.Corrupt(garbage));
		(await Problem(held)).Should().Be(new TemplateProblem.Locked(held));
		(await Problem(locked)).Should().Be(new TemplateProblem.PasswordProtected(locked));
	}

	private string Copy(string fixture)
	{
		var path = Path.Combine(_folder, Path.GetFileName(fixture));
		File.Copy(Path.Combine("fixtures", "data", fixture), path, true);
		return path;
	}

	private async Task<Problem?> Problem(string path, string? password = null)
	{
		if (Path.GetExtension(path) == ".pptx")
			return (await _presentations.SummarizePresentationAsync(new PresentationIdentifier(path), Ct)).Problem;

		return (await _workbooks.SummarizeWorkbookAsync(new WorkbookIdentifier(path, password), Ct)).Problem;
	}
}
