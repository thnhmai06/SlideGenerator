/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: PresentationStoreTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.IO.Compression;
using System.Security.Cryptography;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using FluentAssertions;
using SlideFiller.Application.Documents.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Infrastructure.Documents.Services;
using SlideFiller.Shared;
using Xunit;

namespace SlideFiller.Infrastructure.Documents.Tests.Integration;

/// <summary>Saves a growing presentation into one file, through crashes, pauses and edits of the user.</summary>
[Trait("Category", "Integration")]
public sealed class PresentationStoreTests : IAsyncLifetime
{
	private static readonly string TemplatePath = Path.GetFullPath(Path.Combine("fixtures", "data", "Template.pptx"));
	private readonly string _folder = Directory.CreateTempSubdirectory("sg-store-").FullName;
	private readonly OpenXmlPresentationService _service = new(new MustacheEngine());
	private readonly PresentationStore _store = new(new MustacheEngine());
	private ReadOnlyPresentation _template = null!;

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private PresentationPaths Paths => new(Path.Combine(_folder, "out", "a.pptx"), Path.Combine(_folder, "working"));

	private string Undo => Path.Combine(Paths.Folder, "save.undo");

	/// <inheritdoc />
	public async ValueTask InitializeAsync()
	{
		Directory.CreateDirectory(Paths.Folder);
		_template = (await _service.OpenPresentationReadOnlyAsync(new PresentationIdentifier(TemplatePath), Ct)).Require();
	}

	/// <inheritdoc />
	public ValueTask DisposeAsync()
	{
		_template.Dispose();
		Directory.Delete(_folder, true);
		return default;
	}

	#region Saving

	/// <summary>Several saves, in one session or after opening the file again, give a file as valid as a plain save.</summary>
	/// <param name="reopens">Whether the file is closed and opened between the saves.</param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Save_AgainAndAgain_GivesAValidFileWithEveryPicture(bool reopens)
	{
		var pictures = Pictures(1, 6);
		if (reopens)
			for (var i = 0; i < pictures.Length; i += 2)
				await AddAsync(pictures[i..(i + 2)]);
		else
			await AddGroupsAsync(pictures.Select(picture => new[] { picture }).ToArray());

		ShouldHold(pictures);
		Directory.GetFiles(Paths.Folder).Should().BeEmpty("they are in the file");
		var plain = Path.Combine(_folder, "plain.pptx");
		using (var working = await EmptyAsync())
		{
			foreach (var _ in pictures) working.AddSlide(Source);
			working.Save(plain);
		}

		Errors(Paths.Presentation).Distinct().Should().BeSubsetOf(Errors(plain).Distinct());
	}

	/// <summary>A save leaves the bytes of the saved pictures and slides alone and leaves nothing unused in the file.</summary>
	[Fact]
	public async Task Save_WithNewSlides_KeepsTheEarlierBytesAndGrowsByWhatIsNew()
	{
		using var file = _store.Open(Paths);
		using var working = await EmptyAsync();
		file.Replace();
		var sizes = new List<long>();
		for (var i = 1; i <= 8; i++)
		{
			Add(working, Picture(i));
			file.Save(working);
			sizes.Add(new FileInfo(Paths.Presentation).Length);
		}

		// Each time one picture of 5,000 bytes and one slide.
		var growth = sizes.Zip(sizes.Skip(1), (before, after) => after - before).Skip(1).ToList();
		growth.Should().AllSatisfy(bytes => bytes.Should().BeInRange(5000, growth[0] + 300));
		file.Dispose();
		using var stream = File.OpenRead(Paths.Presentation);
		var (items, end) = Adapters.Presentations.ZipDirectory.Read(stream);
		var used = items.OrderBy(item => item.Offset).ToList();
		foreach (var (item, next) in used.Zip(used.Skip(1).Select(item => item.Offset).Append(end)))
			(item.Offset + 30 + item.Name.Length + item.Packed).Should().Be(next, "nothing is between the entries");
	}

	/// <summary>A picture used by many slides is stored once in a session.</summary>
	[Fact]
	public async Task Save_SamePictureOnManySlides_StoresItOnce()
	{
		var picture = Picture(1);
		await AddGroupsAsync([picture], [picture], [picture]);

		ShouldHold(picture, picture, picture);
		using var zip = ZipFile.OpenRead(Paths.Presentation);
		zip.Entries.Count(entry => entry.Length == picture.Content.Length).Should().Be(1);
	}

	/// <summary>The part of a removed slide gives its name away, and the next picture under it is not the old one.</summary>
	[Fact]
	public async Task Save_PartNameUsedAgain_StoresTheNewPicture()
	{
		var (first, second, third) = (Picture(1), Picture(2), Picture(3));
		using (var file = _store.Open(Paths))
		using (var working = await EmptyAsync())
		{
			file.Replace();
			Add(working, first);
			Add(working, second);
			file.Save(working);
			working.RemoveSlideAt(1);
			Add(working, third);
			file.Save(working);
		}

		ShouldHold(first, third);

		using (var file = _store.Open(Paths))
		using (var working = file.Read().Require())
		{
			working.RemoveSlideAt(1);
			Add(working, second);
			file.Save(working);
		}

		ShouldHold(first, second);
	}

	/// <summary>
	///     Replacing the picture of each new slide does not write the template picture again for the next one, which
	///     would stay in memory once for every slide.
	/// </summary>
	[Fact]
	public async Task AddSlide_AfterItsPictureWasReplaced_DoesNotAddTheTemplatePictureAgain()
	{
		var picture = Picture(1);
		await AddAsync([picture]);
		using (var file = _store.Open(Paths))
		using (var working = file.Read().Require())
		{
			for (var i = 0; i < 3; i++) Add(working, picture);
			var before = GC.GetAllocatedBytesForCurrentThread();
			for (var i = 0; i < 20; i++) Add(working, picture);

			// Writing the template picture for each of them allocates about 100 MB; the slides themselves under 20 MB.
			(GC.GetAllocatedBytesForCurrentThread() - before).Should().BeLessThan(40_000_000);
			file.Save(working);
		}

		using var zip = ZipFile.OpenRead(Paths.Presentation);
		zip.Entries.Where(entry => entry.Length > 1_000_000).Should().BeEmpty("nothing shows the template picture");
	}

	/// <summary>Slides that keep the picture of the template work after the file was opened again.</summary>
	[Fact]
	public async Task Save_TemplatePicturesAfterReopening_AreThere()
	{
		await AddAsync([null]);
		await AddAsync([null, null]);

		var content = new MemoryStream();
		using (var image = Source.Shapes.First(shape => shape.HasImage).OpenImage()!) await image.CopyToAsync(content, Ct);
		ShouldHold([.. Enumerable.Repeat(new Fake("template", content.ToArray()), 3)]);
	}

	/// <summary>A name that is not a hash with a picture extension is refused.</summary>
	[Fact]
	public async Task LinkImage_WithAPath_Throws()
	{
		using var working = await EmptyAsync();
		var shape = working.AddSlide(Source).Shapes.First(shape => shape.HasImage);

		shape.Invoking(it => it.LinkImage("../a.png")).Should().Throw<ArgumentException>();
	}

	#endregion

	#region Opening

	/// <summary>Reading the file again does not load the saved pictures.</summary>
	[Fact]
	public async Task Read_FileWithPictures_DoesNotLoadThem()
	{
		var pictures = Enumerable.Range(1, 4).Select(seed => Picture(seed, 5_000_000)).ToArray();
		await AddAsync(pictures);
		using var file = _store.Open(Paths);
		var before = GC.GetAllocatedBytesForCurrentThread();

		using var working = file.Read().Require();

		(GC.GetAllocatedBytesForCurrentThread() - before).Should().BeLessThan(10_000_000);
		working.SlideCount.Should().Be(4);
	}

	/// <summary>A file whose pictures another program packed again is read, and more slides can be added.</summary>
	[Fact]
	public async Task Read_FileWrittenByAnotherProgram_GoesOn()
	{
		var pictures = Pictures(1, 4);
		await AddAsync(pictures[..3]);
		var entries = new List<(string Name, byte[] Content)>();
		using (var zip = ZipFile.OpenRead(Paths.Presentation))
		{
			foreach (var entry in zip.Entries)
			{
				var content = new MemoryStream();
				await using var from = entry.Open();
				await from.CopyToAsync(content, Ct);
				entries.Add((entry.FullName, content.ToArray()));
			}
		}

		// As PowerPoint does: everything packed, the content types first, and a comment for good measure.
		await using (var target = new FileStream(Paths.Presentation, FileMode.Create))
		await using (var zip = new ZipArchive(target, ZipArchiveMode.Create))
		{
			zip.Comment = "saved elsewhere";
			foreach (var (name, content) in entries.OrderBy(entry => entry.Name, StringComparer.Ordinal))
			{
				await using var to = zip.CreateEntry(name, CompressionLevel.SmallestSize).Open();
				await to.WriteAsync(content, Ct);
			}
		}

		await AddAsync(pictures[3..]);

		ShouldHold(pictures);
	}

	/// <summary>A file that is no presentation is told as that, and stays.</summary>
	[Theory]
	[InlineData("not a presentation")]
	[InlineData("PK")]
	public void Read_DamagedFile_GivesAProblem(string content)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(Paths.Presentation)!);
		File.WriteAllText(Paths.Presentation, content);

		using (var file = _store.Open(Paths))
		{
			file.Read().Problem.Should().Be(new TemplateProblem.Corrupt(Paths.Presentation));
		}

		File.ReadAllText(Paths.Presentation).Should().Be(content);
	}

	/// <summary>No other program can write to the file while it is open here, and it can again afterwards.</summary>
	[Fact]
	public async Task Open_UntilDisposed_HoldsTheFile()
	{
		await AddAsync([Picture(1)]);
		var write = () => new FileStream(Paths.Presentation, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();

		using (_store.Open(Paths))
		{
			write.Should().Throw<IOException>();
			_store.Invoking(store => store.Open(Paths)).Should().Throw<IOException>();
		}

		write.Should().NotThrow();
	}

	#endregion

	#region Crashes and failures

	/// <summary>Wherever a save is cut off, the file is again as the save before left it, and going on works.</summary>
	[Fact]
	public async Task Recover_SaveCutOffAnywhere_PutsTheOldEndBack()
	{
		var pictures = Pictures(1, 3);
		await AddAsync(pictures[..1]);
		var before = await File.ReadAllBytesAsync(Paths.Presentation, Ct);
		var undo = await FailToAddAsync(pictures[1]);
		(await File.ReadAllBytesAsync(Paths.Presentation, Ct)).Should().Equal(before, "a failed save is undone at once");
		await AddAsync(pictures[1..2]);
		var after = await File.ReadAllBytesAsync(Paths.Presentation, Ct);
		var start = (int)BitConverter.ToInt64(undo);

		foreach (var length in (int[])[start, start + 1, start + 40, (start + after.Length) / 2, after.Length - 1])
		{
			await File.WriteAllBytesAsync(Paths.Presentation, after[..length], Ct);
			await File.WriteAllBytesAsync(Undo, undo, Ct);

			_store.Recover(Paths);

			(await File.ReadAllBytesAsync(Paths.Presentation, Ct)).Should().Equal(before, $"of a save cut off at {length}");
			File.Exists(Undo).Should().BeFalse();
		}

		await AddAsync(pictures[1..]);
		ShouldHold(pictures);
	}

	/// <summary>A whole file is not cut: the save was done, or another file has taken the place.</summary>
	[Fact]
	public async Task Recover_WholeFile_LeavesTheFile()
	{
		await AddAsync([Picture(1)]);
		var undo = await FailToAddAsync(Picture(2));
		await AddAsync([Picture(3)]);
		var other = await File.ReadAllBytesAsync(Paths.Presentation, Ct);
		await File.WriteAllBytesAsync(Undo, undo, Ct);

		_store.Recover(Paths).Should().BeTrue();

		(await File.ReadAllBytesAsync(Paths.Presentation, Ct)).Should().Equal(other);
		File.Exists(Undo).Should().BeFalse();
	}

	/// <summary>A file put in the place of the held one is noticed before anything is written, and stays.</summary>
	[Fact]
	public async Task Save_FileReplacedMeanwhile_FailsAndLeavesTheOtherFile()
	{
		if (OperatingSystem.IsWindows()) Assert.Skip("Windows does not replace a held file.");
		await AddAsync([Picture(1)]);
		byte[] other = [1, 2, 3];
		using (var file = _store.Open(Paths))
		{
			using var working = file.Read().Require();
			Add(working, Picture(2));
			File.Delete(Paths.Presentation);
			await File.WriteAllBytesAsync(Paths.Presentation, other, Ct);
			file.Invoking(it => it.Save(working)).Should().Throw<IOException>();
		}

		(await File.ReadAllBytesAsync(Paths.Presentation, Ct)).Should().Equal(other);
	}

	/// <summary>A first save that is cut off leaves no file.</summary>
	/// <param name="length">The bytes that were written.</param>
	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(5000)]
	public async Task Recover_FirstSaveCutOff_DeletesTheFile(int length)
	{
		await AddAsync([Picture(1)]);
		var whole = await File.ReadAllBytesAsync(Paths.Presentation, Ct);
		File.Delete(Paths.Presentation);
		byte[] undo;
		using (var file = _store.Open(Paths))
		{
			file.Replace();
			undo = await File.ReadAllBytesAsync(Undo, Ct);
		}

		File.Exists(Paths.Presentation).Should().BeFalse("the save never came");
		await File.WriteAllBytesAsync(Paths.Presentation, whole[..length], Ct);
		await File.WriteAllBytesAsync(Undo, undo, Ct);

		_store.Recover(Paths);

		File.Exists(Paths.Presentation).Should().BeFalse();
		File.Exists(Undo).Should().BeFalse();
	}

	/// <summary>A record that was cut off itself was written before the file was touched, so the file stays.</summary>
	[Fact]
	public async Task Recover_RecordCutOff_LeavesTheFile()
	{
		await AddAsync([Picture(1)]);
		var before = await File.ReadAllBytesAsync(Paths.Presentation, Ct);
		var undo = await FailToAddAsync(Picture(2));

		foreach (var length in (int[])[0, 7, 16, undo.Length / 2, undo.Length - 1])
		{
			await File.WriteAllBytesAsync(Undo, undo[..length], Ct);
			_store.Recover(Paths);
			(await File.ReadAllBytesAsync(Paths.Presentation, Ct)).Should().Equal(before);
		}
	}

	/// <summary>What undoes a save waits for a drive that is not there, and for a program that has the file open.</summary>
	[Fact]
	public async Task Recover_FileOutOfReach_IsTriedAgainLater()
	{
		await AddAsync([Picture(1)]);
		var before = await File.ReadAllBytesAsync(Paths.Presentation, Ct);
		await File.WriteAllBytesAsync(Undo, await FailToAddAsync(Picture(2)), Ct);
		var folder = Path.GetDirectoryName(Paths.Presentation)!;
		Directory.Move(folder, folder + "-away");
		_store.Recover(Paths).Should().BeFalse();
		Directory.Move(folder + "-away", folder);
		await File.WriteAllBytesAsync(Paths.Presentation, before[..^3], Ct);
		await using (new FileStream(Paths.Presentation, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			_store.Invoking(store => store.Recover(Paths)).Should().Throw<IOException>();
		}

		_store.Recover(Paths);

		(await File.ReadAllBytesAsync(Paths.Presentation, Ct)).Should().Equal(before);
	}

	/// <summary>A picture that is not what its name says fails the save; neither it nor the others are lost or saved.</summary>
	[Fact]
	public async Task Save_BadPictureFile_FailsAndKeepsThePicturesAndTheFile()
	{
		var pictures = Pictures(1, 3);
		await AddAsync(pictures[..1]);
		using (var file = _store.Open(Paths))
		using (var working = file.Read().Require())
		{
			foreach (var picture in pictures[1..]) Add(working, picture);
			await File.WriteAllTextAsync(Path.Combine(Paths.Folder, pictures[2].Name), "wrong", Ct);

			file.Invoking(it => it.Save(working)).Should().Throw<InvalidDataException>();

			File.Exists(Path.Combine(Paths.Folder, pictures[1].Name)).Should().BeTrue("it is not durable");
		}

		ShouldHold(pictures[..1]);
	}

	/// <summary>A file deleted while it is held is an error, not a result written to nowhere.</summary>
	[Fact]
	public async Task Save_FileDeletedMeanwhile_Throws()
	{
		if (OperatingSystem.IsWindows()) Assert.Skip("Windows does not delete a held file.");
		await AddAsync([Picture(1)]);
		using var file = _store.Open(Paths);
		using var working = file.Read().Require();
		File.Delete(Paths.Presentation);

		file.Invoking(it => it.Save(working)).Should().Throw<IOException>();
	}

	#endregion

	#region Helpers

	private ReadOnlySlide Source => _template.Slides.First(slide => slide.Shapes.Any(shape => shape.HasImage));

	private static Fake Picture(int seed, int length = 5000)
	{
		var content = new byte[length];
		new Random(seed).NextBytes(content);
		return new Fake($"{Convert.ToHexStringLower(SHA256.HashData(content))}.png", content);
	}

	private static Fake[] Pictures(int first, int last)
	{
		return [.. Enumerable.Range(first, last - first + 1).Select(seed => Picture(seed))];
	}

	private async Task<Presentation> EmptyAsync()
	{
		var working = (await _service.OpenPresentationAsync(new PresentationIdentifier(TemplatePath), Ct)).Require();
		while (working.SlideCount > 0) working.RemoveSlideAt(working.SlideCount - 1);
		return working;
	}

	// A slide with the picture in every place for one, or with that of the template.
	private void Add(Presentation working, Fake? picture)
	{
		var slide = working.AddSlide(Source);
		if (picture is null) return;

		File.WriteAllBytes(Path.Combine(Paths.Folder, picture.Name), picture.Content);
		foreach (var shape in slide.Shapes.Where(shape => shape.HasImage)) shape.LinkImage(picture.Name);
	}

	private Task AddAsync(Fake?[] pictures)
	{
		return AddGroupsAsync(pictures);
	}

	// Opens the file, or begins it, and saves after each group.
	private async Task AddGroupsAsync(params Fake?[][] groups)
	{
		using var file = _store.Open(Paths);
		using var working = file.Exists ? file.Read().Require() : await EmptyAsync();
		if (!file.Exists) file.Replace();
		foreach (var group in groups)
		{
			foreach (var picture in group) Add(working, picture);
			file.Save(working);
		}
	}

	// Has a save fail in the middle and gives what would have undone it, had the process died there.
	private async Task<byte[]> FailToAddAsync(Fake picture)
	{
		using var file = _store.Open(Paths);
		using var working = file.Read().Require();
		Add(working, picture);
		await File.WriteAllTextAsync(Path.Combine(Paths.Folder, picture.Name), "wrong", Ct);
		file.Invoking(it => it.Save(working)).Should().Throw<InvalidDataException>();
		return await File.ReadAllBytesAsync(Undo, Ct);
	}

	// One slide for each picture, in order, and no marker left.
	private void ShouldHold(params Fake[] pictures)
	{
		using var document = PresentationDocument.Open(Paths.Presentation, false);
		var slides = document.PresentationPart!.Presentation!.SlideIdList!
			.Elements<DocumentFormat.OpenXml.Presentation.SlideId>()
			.Select(id => (SlidePart)document.PresentationPart.GetPartById(id.RelationshipId!)).ToList();
		slides.Should().HaveCount(pictures.Length);
		foreach (var (slide, picture) in slides.Zip(pictures))
			slide.ImageParts.Select(Content).Should().Contain(content => content.SequenceEqual(picture.Content));

		using var zip = ZipFile.OpenRead(Paths.Presentation);
		zip.Entries.Should().OnlyHaveUniqueItems(entry => entry.FullName);
		foreach (var entry in zip.Entries)
		{
			using var reader = new StreamReader(entry.Open());
			reader.ReadToEnd().Should().NotStartWith("sf-picture:");
		}
	}

	private static byte[] Content(ImagePart part)
	{
		using var stream = part.GetStream(FileMode.Open, FileAccess.Read);
		var content = new MemoryStream();
		stream.CopyTo(content);
		return content.ToArray();
	}

	private static List<string> Errors(string path)
	{
		using var file = PresentationDocument.Open(path, false);
		return [.. new OpenXmlValidator(FileFormatVersions.Microsoft365).Validate(file, Ct).Select(error => error.Description)];
	}

	private sealed record Fake(string Name, byte[] Content);

	#endregion
}
