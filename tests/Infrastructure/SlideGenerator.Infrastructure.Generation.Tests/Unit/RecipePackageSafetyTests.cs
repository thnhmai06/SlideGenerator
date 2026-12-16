/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Generation.Tests
 * File: RecipePackageSafetyTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Compression;
using System.Text;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using SlideGenerator.Application.Generation.Persistence;
using SlideGenerator.Application.Generation.Ports;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Generation.Recipes;
using SlideGenerator.Infrastructure.Generation.Persistence;
using SlideGenerator.Infrastructure.Generation.Services;
using Xunit;

namespace SlideGenerator.Infrastructure.Generation.Tests.Unit;

/// <summary>Tests that exporting and importing recipe packages never leave half-written or stray files behind.</summary>
public sealed class RecipePackageSafetyTests : IDisposable
{
	private readonly SqliteConnection _anchor;
	private readonly IRecipePackageService _packageService;
	private readonly IRecipeRepository _repository;
	private readonly FailingRepository _failing;
	private readonly IRecipePackageService _failingPackageService;
	private readonly string _root;

	/// <summary>Sets up an in-memory shared-cache database and a scratch directory.</summary>
	public RecipePackageSafetyTests()
	{
		var builder = new SqliteConnectionStringBuilder
		{
			DataSource = $"memory_{Guid.NewGuid():N}",
			Mode = SqliteOpenMode.Memory,
			Cache = SqliteCacheMode.Shared
		};
		_anchor = new SqliteConnection(builder.ConnectionString);
		_anchor.Open();
		RecipesDbContext.Migrate(builder);

		_repository = new SqliteRecipeRepository(RecipesDbContext.CreateFactory(builder));
		_packageService = new RecipePackageService(_repository);
		_failing = new FailingRepository(_repository);
		_failingPackageService = new RecipePackageService(_failing);

		_root = Path.Combine(Path.GetTempPath(), $"recipe-safety-{Guid.NewGuid():N}");
		Directory.CreateDirectory(_root);
	}

	/// <inheritdoc />
	public void Dispose()
	{
		_anchor.Dispose();
		if (Directory.Exists(_root))
			Directory.Delete(_root, true);
	}

	private string PathIn(string fileName)
	{
		return Path.Combine(_root, fileName);
	}

	#region Export

	/// <summary>A failed export leaves the previous package untouched and no temporary file behind.</summary>
	[Fact]
	public async Task ExportAsync_FailsMidway_KeepsOldPackageAndLeavesNoTmp()
	{
		Assert.SkipWhen(OperatingSystem.IsWindows(), "Needs an unreadable file, which Windows ACLs do not give via mode bits.");
		var ct = TestContext.Current.CancellationToken;
		var workbook = PathIn("book.xlsx");
		await File.WriteAllBytesAsync(workbook, [1, 2, 3], ct);
		File.SetUnixFileMode(workbook, UnixFileMode.None);
		var recipe = new Recipe([
			new Mapping(
				[new WorksheetSource(new WorkbookIdentifier(workbook), new WorksheetIdentifier("Sheet1"))],
				new PresentationSource(new PresentationIdentifier(PathIn("t.pptx")), new SlideIdentifier(1)), [], [])
		]);
		var entry = await _repository.AddAsync(new RecipeInput("R", recipe), ct);
		var output = PathIn("out.recipe");
		await File.WriteAllBytesAsync(output, [9, 9, 9, 9], ct);

		var export = () => _packageService.ExportAsync(entry.Id, output, ct);

		await export.Should().ThrowAsync<UnauthorizedAccessException>();
		(await File.ReadAllBytesAsync(output, ct)).Should().Equal(9, 9, 9, 9);
		File.Exists(output + ".tmp").Should().BeFalse();
	}

	#endregion

	#region Import

	private const string Template = """{"presentation":{"path":"t.pptx"},"slide":{"index":1}}""";
	private const string Source = """{"workbook":{"path":"book.xlsx"},"worksheet":{"name":"Sheet1"}}""";

	private (string Workbooks, string Presentations, string Images) Folders =>
		(PathIn("workbooks"), PathIn("presentations"), PathIn("images"));

	private static string MappingJson(
		string sources = $"[{Source}]", string template = Template, string texts = "[]", string images = "[]")
	{
		return $$"""{"sources":{{sources}},"template":{{template}},"texts":{{texts}},"images":{{images}}}""";
	}

	private static string RecipeJson(params string[] mappings)
	{
		return $$"""{"mappings":[{{string.Join(",", mappings)}}]}""";
	}

	private static string ImageWith(string edit, string fallback = "null")
	{
		return $$"""{"shapes":[],"columns":[],"edit":{"roiOptions":[{{edit}}]},"fallbackImagePath":{{fallback}}}""";
	}

	private string BuildArchive(string recipeJson, params (string EntryName, byte[] Bytes)[] entries)
	{
		var path = PathIn($"{Guid.NewGuid():N}.recipe");
		using var fs = File.Create(path);
		using var archive = new ZipArchive(fs, ZipArchiveMode.Create);
		var recipeEntry = archive.CreateEntry("Recipe.json");
		using (var stream = recipeEntry.Open())
		{
			stream.Write(Encoding.UTF8.GetBytes(recipeJson));
		}

		foreach (var (name, bytes) in entries)
		{
			using var stream = archive.CreateEntry(name).Open();
			stream.Write(bytes);
		}

		return path;
	}

	private void AssertTargetsEmpty()
	{
		foreach (var folder in new[] { Folders.Workbooks, Folders.Presentations, Folders.Images })
			(Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories) : [])
				.Should().BeEmpty();
	}

	/// <summary>A malformed recipe ends as an InvalidDataException and leaves the target folders empty.</summary>
	[Theory]
	[InlineData("badEnum", """{"type":"Anchor","anchorType":"Bogus"}""", "null")]
	[InlineData("nullEnum", """{"type":"Anchor","anchorType":null}""", "null")]
	[InlineData("numberEnum", """{"type":"Anchor","anchorType":5}""", "null")]
	[InlineData("badInterest", """{"type":"Interest","interestType":"Bogus"}""", "null")]
	[InlineData("stringRatio", """{"type":"Anchor","anchorRatio":{"x":"a"}}""", "null")]
	[InlineData("hugeRatio", """{"type":"Anchor","anchorRatio":{"x":1e999}}""", "null")]
	[InlineData("numberType", """{"type":5}""", "null")]
	[InlineData("arrayRoi", """[1]""", "null")]
	[InlineData("nulFallback", """{"type":"Interest"}""", "\"a\\u0000b.png\"")]
	public async Task ImportAsync_MalformedRoiOrFallback_ThrowsInvalidDataException(string _, string edit, string fallback)
	{
		var ct = TestContext.Current.CancellationToken;
		var archive = BuildArchive(RecipeJson(MappingJson(images: $"[{ImageWith(edit, fallback)}]")));

		var import = () => _packageService.ImportAsync(archive, Folders, ct);

		await import.Should().ThrowAsync<InvalidDataException>();
		AssertTargetsEmpty();
	}

	/// <summary>A source or template without a path is rejected.</summary>
	[Theory]
	[InlineData("""[{"workbook":{"path":null},"worksheet":{"name":"S"}}]""", Template)]
	[InlineData("""[{"worksheet":{"name":"S"}}]""", Template)]
	[InlineData("""[{"workbook":{"path":"  "},"worksheet":{"name":"S"}}]""", Template)]
	[InlineData($"[{Source}]", """{"slide":{"index":1}}""")]
	[InlineData($"[{Source}]", """{"presentation":{"path":""},"slide":{"index":1}}""")]
	public async Task ImportAsync_PathMissing_ThrowsInvalidDataException(string sources, string template)
	{
		var ct = TestContext.Current.CancellationToken;
		var archive = BuildArchive(RecipeJson(MappingJson(sources, template)));

		var import = () => _packageService.ImportAsync(archive, Folders, ct);

		await import.Should().ThrowAsync<InvalidDataException>();
		AssertTargetsEmpty();
	}

	/// <summary>Null list elements are dropped instead of crashing.</summary>
	[Fact]
	public async Task ImportAsync_NullListElements_AreDropped()
	{
		var ct = TestContext.Current.CancellationToken;
		var mapping = MappingJson($"[null,{Source}]", texts: "[null]", images: "[null]");
		var archive = BuildArchive(RecipeJson("null", mapping));

		var imported = await _packageService.ImportAsync(archive, Folders, ct);

		var recipe = (await _repository.GetAsync(imported.Id, ct))!.Recipe;
		var kept = recipe.Mappings.Should().ContainSingle().Subject;
		kept.Sources.Should().ContainSingle();
		kept.Texts.Should().BeEmpty();
		kept.Images.Should().BeEmpty();
	}

	/// <summary>A later bad entry removes the files the earlier entries already extracted.</summary>
	[Fact]
	public async Task ImportAsync_LaterEntryEscapes_DeletesEarlierFiles()
	{
		var ct = TestContext.Current.CancellationToken;
		var archive = BuildArchive(RecipeJson(MappingJson()),
			("Workbooks/book.xlsx", [1]), ("Presentations/t.pptx", [2]), ("Presentations/../../evil.pptx", [3]));

		var import = () => _packageService.ImportAsync(archive, Folders, ct);

		await import.Should().ThrowAsync<InvalidDataException>();
		AssertTargetsEmpty();
	}

	/// <summary>A package holding the same file twice is malformed, and neither copy stays.</summary>
	[Fact]
	public async Task ImportAsync_SameEntryTwice_ThrowsAndDeletesTheFile()
	{
		var ct = TestContext.Current.CancellationToken;
		var archive = BuildArchive(RecipeJson(MappingJson()),
			("Workbooks/book.xlsx", [1]), ("Workbooks/book.xlsx", [2]));

		var import = () => _packageService.ImportAsync(archive, Folders, ct);

		await import.Should().ThrowAsync<InvalidDataException>();
		AssertTargetsEmpty();
	}

	/// <summary>When storing the recipe fails, the extracted files are removed and the error is not hidden.</summary>
	[Fact]
	public async Task ImportAsync_RepositoryFails_DeletesExtractedFiles()
	{
		var ct = TestContext.Current.CancellationToken;
		_failing.Fail = true;
		var archive = BuildArchive(RecipeJson(MappingJson()), ("Workbooks/book.xlsx", [1]), ("Presentations/t.pptx", [2]));

		var import = () => _failingPackageService.ImportAsync(archive, Folders, ct);

		await import.Should().ThrowAsync<IOException>().WithMessage("store down");
		AssertTargetsEmpty();
	}

	/// <summary>A file that already exists is never replaced or deleted by a failed import.</summary>
	[Fact]
	public async Task ImportAsync_FailsAfterExtract_KeepsPreExistingFiles()
	{
		var ct = TestContext.Current.CancellationToken;
		Directory.CreateDirectory(Folders.Workbooks);
		var existing = Path.Combine(Folders.Workbooks, "book.xlsx");
		await File.WriteAllBytesAsync(existing, [7], ct);
		var archive = BuildArchive(RecipeJson(MappingJson()),
			("Workbooks/book.xlsx", [1]), ("Presentations/../../evil.pptx", [3]));

		var import = () => _packageService.ImportAsync(archive, Folders, ct);

		await import.Should().ThrowAsync<InvalidDataException>();
		(await File.ReadAllBytesAsync(existing, ct)).Should().Equal(7);
		Directory.GetFiles(Folders.Workbooks).Should().ContainSingle();
	}

	/// <summary>A real traversal is still rejected, a name that merely starts with two dots is not.</summary>
	[Theory]
	[InlineData("Workbooks/../x.xlsx")]
	[InlineData("Workbooks/sub/../../x.xlsx")]
	[InlineData("Workbooks/..")]
	public async Task ImportAsync_Traversal_Throws(string entry)
	{
		var ct = TestContext.Current.CancellationToken;
		var archive = BuildArchive(RecipeJson(), (entry + (entry.EndsWith("..") ? "/x.xlsx" : ""), [1]));

		var import = () => _packageService.ImportAsync(archive, Folders, ct);

		await import.Should().ThrowAsync<InvalidDataException>();
		AssertTargetsEmpty();
	}

	/// <summary>A legitimate file called <c>..backup.xlsx</c> is extracted.</summary>
	[Fact]
	public async Task ImportAsync_NameStartsWithTwoDots_IsExtracted()
	{
		var ct = TestContext.Current.CancellationToken;
		var source = """{"workbook":{"path":"..backup.xlsx"},"worksheet":{"name":"S"}}""";
		var archive = BuildArchive(RecipeJson(MappingJson($"[{source}]")), ("Workbooks/..backup.xlsx", [1]));

		await _packageService.ImportAsync(archive, Folders, ct);

		File.Exists(Path.Combine(Folders.Workbooks, "..backup.xlsx")).Should().BeTrue();
	}

	private sealed class FailingRepository(IRecipeRepository inner) : IRecipeRepository
	{
		public bool Fail { get; set; }

		public Task<IRecipeMetadata> AddAsync(RecipeInput input, CancellationToken ct = default)
		{
			return Fail ? throw new IOException("store down") : inner.AddAsync(input, ct);
		}

		public Task<RecipeEntry?> GetAsync(int id, CancellationToken ct = default)
		{
			return inner.GetAsync(id, ct);
		}

		public Task<IReadOnlyList<IRecipeMetadata>> ListAsync(CancellationToken ct = default)
		{
			return inner.ListAsync(ct);
		}

		public Task<IRecipeMetadata> UpdateAsync(int id, RecipeInput input, CancellationToken ct = default)
		{
			return inner.UpdateAsync(id, input, ct);
		}

		public Task<bool> DeleteAsync(int id, CancellationToken ct = default)
		{
			return inner.DeleteAsync(id, ct);
		}
	}

	#endregion
}
