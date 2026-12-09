/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Recipe.Tests
 * File: RecipeRepositorySecurityTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Compression;
using FluentAssertions;
using Microsoft.Data.Sqlite;

using Xunit;

using SlideGenerator.Application.Recipes;
using SlideGenerator.Infrastructure.Persistence;
using SlideGenerator.Infrastructure.Recipes;
using SlideGenerator.Infrastructure.Recipes.Formats;
using SlideGenerator.Infrastructure.Recipes.Packaging;
using SlideGenerator.Infrastructure.Recipes.Persistence;

namespace SlideGenerator.Infrastructure.Recipes.Tests.Unit;

/// <summary>
///     Security-focused tests for <see cref="SqliteRecipeRepository" /> covering issues that exist in
///     <see cref="SqliteRecipeRepository.ImportAsync" /> but are not exercised by the happy-path tests in
///     <c>RecipeRepositoryTests</c>. These tests demonstrate:
///     <list type="bullet">
///         <item>Zip Slip (CWE-22 path traversal) when an attacker crafts entries that escape the target directory.</item>
///         <item>
///             A field-less <c>recipe.json</c> (<c>"{}"</c>) must not crash the import with a
///             <see cref="NullReferenceException" /> — it is treated as an empty recipe.
///         </item>
///     </list>
/// </summary>
public sealed class RecipeRepositorySecurityTests : IDisposable
{
    private readonly SqliteConnection _anchor;
    private readonly List<string> _cleanupDirs = [];
    private readonly List<string> _cleanupFiles = [];
    private readonly RecipePackageService _pkg;
    private readonly SqliteRecipeRepository _repo;

    /// <summary>
    ///     Sets up a shared-cache in-memory SQLite database with an anchor connection.
    /// </summary>
    public RecipeRepositorySecurityTests()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = $"memory_{Guid.NewGuid():N}",
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared
        };
        _anchor = new SqliteConnection(builder.ConnectionString);
        _anchor.Open();
        DatabaseMigrator.Migrate(builder.ConnectionString);
        _repo = new SqliteRecipeRepository(builder);
        _pkg = new RecipePackageService(_repo);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _anchor.Dispose();
        foreach (var f in _cleanupFiles)
            try
            {
                if (File.Exists(f)) File.Delete(f);
            }
            catch
            {
                /* ignore */
            }

        foreach (var d in _cleanupDirs)
            try
            {
                if (Directory.Exists(d)) Directory.Delete(d, true);
            }
            catch
            {
                /* ignore */
            }
    }

    #region Edge case — missing recipe.json

    /// <summary>
    ///     Verifies that <see cref="SqliteRecipeRepository.ImportAsync" /> rejects archives that do not
    ///     contain the required <c>recipe.json</c> entry by throwing <see cref="InvalidDataException" />.
    /// </summary>
    [Fact(DisplayName = "ImportAsync rejects archives missing recipe.json")]
    public async Task ImportAsync_ZipMissingRecipeJson_ThrowsInvalidDataException()
    {
        var sandboxRoot = Path.Combine(Path.GetTempPath(), "rrs_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(sandboxRoot);
        _cleanupDirs.Add(sandboxRoot);

        var workbooksDir = Path.Combine(sandboxRoot, "workbooks");
        var presentationsDir = Path.Combine(sandboxRoot, "presentations");
        Directory.CreateDirectory(workbooksDir);
        Directory.CreateDirectory(presentationsDir);

        var zipPath = Path.Combine(sandboxRoot, "no-recipe" + RecipePackageFormat.PackageExtension);
        _cleanupFiles.Add(zipPath);

        await using (var fs = File.Create(zipPath))
        await using (var archive = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("Workbooks/data.xlsx", CompressionLevel.NoCompression);
            await using var entryStream = await entry.OpenAsync(TestContext.Current.CancellationToken);
            var data = "placeholder"u8.ToArray();
            await entryStream.WriteAsync(data, TestContext.Current.CancellationToken);
        }

        var act = async () => await _pkg.ImportAsync(zipPath, (workbooksDir, presentationsDir, Path.Combine(workbooksDir, "images")),
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidDataException>();
    }

    /// <summary>
    ///     An archive whose recipe JSON leaves a mapping's collections null or missing imports successfully
    ///     and stores a recipe whose collections are empty rather than null.
    /// </summary>
    [Fact(DisplayName = "ImportAsync normalizes null/missing mapping collections to empty")]
    public async Task ImportAsync_RecipeWithNullCollections_StoresEmptyCollections()
    {
        var sandboxRoot = Path.Combine(Path.GetTempPath(), "rrs_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(sandboxRoot);
        _cleanupDirs.Add(sandboxRoot);

        var workbooksDir = Path.Combine(sandboxRoot, "workbooks");
        var presentationsDir = Path.Combine(sandboxRoot, "presentations");
        Directory.CreateDirectory(workbooksDir);
        Directory.CreateDirectory(presentationsDir);

        var zipPath = Path.Combine(sandboxRoot, "null-collections" + RecipePackageFormat.PackageExtension);
        _cleanupFiles.Add(zipPath);

        const string recipeJson = """
                                  {
                                    "mappings": [
                                      {
                                        "template": {
                                          "presentation": { "presentationPath": "template.pptx" },
                                          "slide": { "slideIndex": 1 }
                                        },
                                        "sources": null,
                                        "imageInstructions": null
                                      }
                                    ]
                                  }
                                  """;

        await using (var fs = File.Create(zipPath))
        await using (var archive = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            var recipeEntry = archive.CreateEntry("recipe.json", CompressionLevel.NoCompression);
            await using var recipeStream = await recipeEntry.OpenAsync(TestContext.Current.CancellationToken);
            await using var writer = new StreamWriter(recipeStream);
            await writer.WriteAsync(recipeJson);
        }

        var imported = await _pkg.ImportAsync(zipPath, (workbooksDir, presentationsDir, Path.Combine(workbooksDir, "images")),
            TestContext.Current.CancellationToken);
        var entry = await _repo.GetAsync(imported.Id, TestContext.Current.CancellationToken);

        var mapping = entry.Recipe.Mappings.Single();
        mapping.Sources.Should().NotBeNull().And.BeEmpty();
        mapping.TextInstructions.Should().NotBeNull().And.BeEmpty();
        mapping.ImageInstructions.Should().NotBeNull().And.BeEmpty();
    }

    #endregion

    #region BUG — Zip Slip (path traversal)

    /// <summary>
    ///     SECURITY BUG (CRITICAL, CWE-22): <see cref="SqliteRecipeRepository.ImportAsync" /> blindly
    ///     trusts the entry names inside the archive. An attacker who controls the recipe file
    ///     can place entries such as <c>Workbooks/../../escape.txt</c>; the code strips the
    ///     <c>Workbooks/</c> prefix, then calls <see cref="Path.Combine(string, string)" /> with the remaining
    ///     <c>../../escape.txt</c>, producing a path <b>outside</b> <c>workbooksDirectory</c>.
    ///     The file is then written there with <see cref="File.Create(string)" />.
    ///     <para>
    ///         This test crafts such an archive and verifies that no file is created outside the
    ///         sandbox. It <b>fails on the current implementation</b> because the file escapes.
    ///     </para>
    /// </summary>
    [Fact(DisplayName = "BUG: ImportAsync allows zip-slip path traversal via Workbooks/../ entry")]
    public async Task ImportAsync_MaliciousWorkbookEntryWithDotDot_MustNotWriteOutsideTargetDirectory()
    {
        // Arrange — build a sandbox root containing both the import target dirs and a "victim" location.
        var sandboxRoot = Path.Combine(Path.GetTempPath(), "rrs_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(sandboxRoot);
        _cleanupDirs.Add(sandboxRoot);

        var workbooksDir = Path.Combine(sandboxRoot, "workbooks");
        var presentationsDir = Path.Combine(sandboxRoot, "presentations");
        var victimDir = Path.Combine(sandboxRoot, "victim");
        Directory.CreateDirectory(workbooksDir);
        Directory.CreateDirectory(presentationsDir);
        Directory.CreateDirectory(victimDir);

        // The relative path "../victim/pwned.txt" is interpreted from workbooksDir; the
        // resulting absolute path lands inside victimDir — that is exactly the escape.
        const string maliciousEntryName = "Workbooks/../victim/pwned.txt";
        var maliciousPayload = "attacker-controlled-content"u8.ToArray();

        var zipPath = Path.Combine(sandboxRoot, "evil" + RecipePackageFormat.PackageExtension);
        _cleanupFiles.Add(zipPath);

        await using (var fs = File.Create(zipPath))
        await using (var archive = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            var recipeEntry = archive.CreateEntry("recipe.json", CompressionLevel.NoCompression);
            await using (var recipeStream = await recipeEntry.OpenAsync(TestContext.Current.CancellationToken))
            {
                await recipeStream.WriteAsync("{}"u8.ToArray(), TestContext.Current.CancellationToken);
            }

            var maliciousEntry = archive.CreateEntry(maliciousEntryName, CompressionLevel.NoCompression);
            await using (var maliciousStream = await maliciousEntry.OpenAsync(TestContext.Current.CancellationToken))
            {
                await maliciousStream.WriteAsync(maliciousPayload, TestContext.Current.CancellationToken);
            }
        }

        try
        {
            await Act();
        }
        catch (InvalidDataException)
        {
            /* expected after fix */
        }

        // Assert — the victim file must NOT exist; nothing must escape the workbook sandbox.
        var escapedFile = Path.Combine(victimDir, "pwned.txt");
        File.Exists(escapedFile).Should().BeFalse(
            "ImportAsync must reject or sanitize entries whose resolved path escapes the workbooks directory");

        // Defensive cross-check: every file actually written must live under workbooksDir.
        var writtenUnderWorkbooks = Directory.Exists(workbooksDir)
            ? Directory.GetFiles(workbooksDir, "*", SearchOption.AllDirectories)
            : [];
        foreach (var w in writtenUnderWorkbooks)
            Path.GetFullPath(w).Should().StartWith(Path.GetFullPath(workbooksDir));

        // Act — ImportAsync must reject the malicious entry. Either throws or silently skips —
        // in either case nothing may escape the sandbox.
        async Task Act()
        {
            await _pkg.ImportAsync(zipPath, (workbooksDir, presentationsDir, Path.Combine(workbooksDir, "images")),
                TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    ///     SECURITY BUG (CRITICAL, companion): same issue, exercised through the
    ///     <c>Presentations/</c> prefix. Locks down both branches of the import switch.
    /// </summary>
    [Fact(DisplayName = "BUG: ImportAsync allows zip-slip via Presentations/../ entry")]
    public async Task ImportAsync_MaliciousPresentationEntryWithDotDot_MustNotWriteOutsideTargetDirectory()
    {
        var sandboxRoot = Path.Combine(Path.GetTempPath(), "rrs_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(sandboxRoot);
        _cleanupDirs.Add(sandboxRoot);

        var workbooksDir = Path.Combine(sandboxRoot, "workbooks");
        var presentationsDir = Path.Combine(sandboxRoot, "presentations");
        var victimDir = Path.Combine(sandboxRoot, "victim");
        Directory.CreateDirectory(workbooksDir);
        Directory.CreateDirectory(presentationsDir);
        Directory.CreateDirectory(victimDir);

        const string maliciousEntryName = "Presentations/../victim/pwned.txt";
        var zipPath = Path.Combine(sandboxRoot, "evil2" + RecipePackageFormat.PackageExtension);
        _cleanupFiles.Add(zipPath);

        await using (var fs = File.Create(zipPath))
        await using (var archive = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            var recipeEntry = archive.CreateEntry("recipe.json", CompressionLevel.NoCompression);
            await using (var recipeStream = await recipeEntry.OpenAsync(TestContext.Current.CancellationToken))
            {
                await recipeStream.WriteAsync("{}"u8.ToArray(), TestContext.Current.CancellationToken);
            }

            var maliciousEntry = archive.CreateEntry(maliciousEntryName, CompressionLevel.NoCompression);
            await using (var maliciousStream = await maliciousEntry.OpenAsync(TestContext.Current.CancellationToken))
            {
                await maliciousStream.WriteAsync("payload"u8.ToArray(), TestContext.Current.CancellationToken);
            }
        }

        try
        {
            await Act();
        }
        catch (InvalidDataException)
        {
            /* expected after fix */
        }

        File.Exists(Path.Combine(victimDir, "pwned.txt")).Should().BeFalse(
            "ImportAsync must sanitize Presentations entries the same way as Workbooks entries");

        async Task Act()
        {
            await _pkg.ImportAsync(zipPath, (workbooksDir, presentationsDir, Path.Combine(workbooksDir, "images")),
                TestContext.Current.CancellationToken);
        }
    }

    #endregion
}