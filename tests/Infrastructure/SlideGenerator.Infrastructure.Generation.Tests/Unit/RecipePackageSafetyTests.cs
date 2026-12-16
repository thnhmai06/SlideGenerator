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

		_root = Path.Combine(Path.GetTempPath(), $"recipe-safety-{Guid.NewGuid():N}");
		Directory.CreateDirectory(_root);
	}

	/// <inheritdoc />
	public void Dispose()
	{
		_anchor.Dispose();
		if (Directory.Exists(_root))
		{
			foreach (var file in Directory.GetFiles(_root, "*", SearchOption.AllDirectories))
				File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
			Directory.Delete(_root, true);
		}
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
}
