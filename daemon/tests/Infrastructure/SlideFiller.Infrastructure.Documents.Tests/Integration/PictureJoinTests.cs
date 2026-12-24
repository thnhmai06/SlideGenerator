/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Documents.Tests
 * File: PictureJoinTests.cs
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
using Xunit;

namespace SlideFiller.Infrastructure.Documents.Tests.Integration;

/// <summary>Places pictures by reference and joins them into the working file, through crashes and pauses.</summary>
[Trait("Category", "Integration")]
public sealed class PictureJoinTests : IDisposable
{
	private static readonly string TemplatePath = Path.GetFullPath(Path.Combine("fixtures", "data", "Template.pptx"));
	private readonly string _folder = Directory.CreateTempSubdirectory("sg-join-").FullName;
	private readonly OpenXmlPresentationService _service = new(new MustacheEngine());

	// One picture for every chunk, so each step is a batch of its own.
	private readonly ZipPictureJoiner _joiner = new(1);

	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private string Pictures => Path.Combine(_folder, "working");
	private PictureJoinPaths Paths => new(Path.Combine(Pictures, "light.pptx"), Pictures,
		Path.Combine(_folder, "a.partial.pptx"), Path.Combine(Pictures, "join.directory"));

	/// <inheritdoc />
	public void Dispose()
	{
		Directory.Delete(_folder, true);
	}

	/// <summary>Every picture keeps its bytes and type, and the file has no error the old way would not have.</summary>
	[Fact]
	public async Task AddChunk_UntilNothingIsLeft_GivesTheSameFileAsTheOldWay()
	{
		var pictures = new[] { Picture(1, "jpg"), Picture(2, "png"), Picture(3, "jpg") };
		var names = await MakeLight(pictures);

		Join(_joiner.Open(Paths)!);

		Verify(names, pictures);
		var old = Path.Combine(_folder, "old.pptx");
		await Make(old, pictures, (_, _) => { });
		Errors(Paths.Target).Should().BeEquivalentTo(Errors(old));
		Directory.GetFiles(Pictures, "*.jpg").Concat(Directory.GetFiles(Pictures, "*.png")).Should().BeEmpty();
	}

	/// <summary>A picture used by many slides is one part, also after the presentation is saved and opened again.</summary>
	[Fact]
	public async Task LinkImage_SamePictureOnManySlides_IsOnePart()
	{
		var picture = Picture(1, "png");
		await MakeLight(picture, picture, picture);
		using (var reopened = (await _service.OpenPresentationAsync(new(Paths.Presentation), Ct)).Require())
		{
			using var template = (await _service.OpenPresentationReadOnlyAsync(new(TemplatePath), Ct)).Require();
			var slide = reopened.AddSlide(Source(template));
			foreach (var shape in slide.Shapes.Where(shape => shape.HasImage)) shape.LinkImage(picture.Name);
			reopened.RemoveSlideAt(0);
			reopened.Save(Path.ChangeExtension(Paths.Presentation, ".ppsx"));
			slide = reopened.AddSlide(Source(template));
			foreach (var shape in slide.Shapes.Where(shape => shape.HasImage)) shape.LinkImage(picture.Name);
			reopened.Save();
		}

		Marked(Paths.Presentation).Should().HaveCount(1);
		Errors(Paths.Presentation).Should().BeSubsetOf(Errors(TemplatePath));
	}

	/// <summary>
	///     Replacing the picture of each new slide does not write the template picture again for the next one, which
	///     would stay in memory once for every slide.
	/// </summary>
	[Fact]
	public async Task AddSlide_AfterItsPictureWasReplaced_DoesNotAddTheTemplatePictureAgain()
	{
		var picture = Picture(1, "png");
		await MakeLight(picture);
		using var working = (await _service.OpenPresentationAsync(new(Paths.Presentation), Ct)).Require();
		using var template = (await _service.OpenPresentationReadOnlyAsync(new(TemplatePath), Ct)).Require();
		for (var i = 0; i < 3; i++) Link(working.AddSlide(Source(template)), picture.Name);
		var before = GC.GetAllocatedBytesForCurrentThread();

		for (var i = 0; i < 20; i++) Link(working.AddSlide(Source(template)), picture.Name);
		var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		working.Save();

		// Writing the template picture for each of them allocates about 100 MB; the slides themselves under 20 MB.
		allocated.Should().BeLessThan(40_000_000);
		using var zip = ZipFile.OpenRead(Paths.Presentation);
		zip.Entries.Where(entry => entry.Length > 1_000_000).Should().BeEmpty("nothing shows the template picture");
	}

	/// <summary>The part of a picture goes with its last slide, and the picture can be used again.</summary>
	[Fact]
	public async Task LinkImage_AfterTheLastSlideWithItIsRemoved_AddsThePartAgain()
	{
		var picture = Picture(1, "png");
		await MakeLight(picture);
		using var working = (await _service.OpenPresentationAsync(new(Paths.Presentation), Ct)).Require();
		using var template = (await _service.OpenPresentationReadOnlyAsync(new(TemplatePath), Ct)).Require();
		Link(working.AddSlide(Source(template)), picture.Name);
		while (working.SlideCount > 0) working.RemoveSlideAt(0);

		Link(working.AddSlide(Source(template)), picture.Name);
		working.Save();

		Marked(Paths.Presentation).Should().HaveCount(1);
	}

	/// <summary>A name that is not a hash with a picture extension is refused.</summary>
	[Fact]
	public async Task LinkImage_WithAPath_Throws()
	{
		await MakeLight(Picture(1, "png"));
		using var working = (await _service.OpenPresentationAsync(new(Paths.Presentation), Ct)).Require();
		var shape = working.Slides.First().Shapes.First(shape => shape.HasImage);

		shape.Invoking(it => it.LinkImage("../a.png")).Should().Throw<ArgumentException>();
	}

	/// <summary>Stopping after a durable batch keeps the written bytes, and a later join goes on.</summary>
	[Fact]
	public async Task Open_AfterAPause_GoesOnWithoutTouchingWhatIsWritten()
	{
		var pictures = new[] { Picture(1, "jpg"), Picture(2, "png"), Picture(3, "jpg") };
		var names = await MakeLight(pictures);
		var first = _joiner.Open(Paths)!;
		first.AddChunk();
		first.MakeDurable();
		var written = File.ReadAllBytes(Paths.Target);
		var end = DirectoryStart(written);

		var second = _joiner.Open(Paths)!;
		while (second.AddChunk())
		{
			second.MakeDurable();
			File.ReadAllBytes(Paths.Target)[..end].Should().Equal(written[..end]);
		}

		Verify(names, pictures);
	}

	/// <summary>Whatever length a batch that was not made durable left, the join goes on.</summary>
	[Fact]
	public async Task Open_AfterATornBatch_PutsTheDirectoryBack()
	{
		var pictures = new[] { Picture(1, "jpg"), Picture(2, "png"), Picture(3, "jpg") };
		var names = await MakeLight(pictures);
		var join = _joiner.Open(Paths)!;
		join.AddChunk();
		join.MakeDurable();
		var durable = DirectoryStart(File.ReadAllBytes(Paths.Target));
		join.AddChunk();
		var snapshot = Snapshot();
		var length = (int)new FileInfo(Paths.Target).Length;

		foreach (var cut in new[] { durable, durable + 1, durable + 40, (durable + length) / 2, length - 30, length - 1, length })
		{
			Restore(snapshot);
			using (var file = File.OpenWrite(Paths.Target)) file.SetLength(cut);

			Join(_joiner.Open(Paths)!);

			Verify(names, pictures);
		}
	}

	/// <summary>A crash before the first durable state leaves a file that is made again.</summary>
	[Fact]
	public async Task Open_AfterACrashBeforeTheFirstDurableState_StartsTheFileAgain()
	{
		var pictures = new[] { Picture(1, "jpg") };
		var names = await MakeLight(pictures);
		File.WriteAllBytes(Paths.Target, [0x50, 0x4B, 3, 4, 9]);
		File.WriteAllBytes(Paths.ZipDirectory + ".tmp", [1, 2]);

		Join(_joiner.Open(Paths)!);

		Verify(names, pictures);
	}

	/// <summary>A crash while the directory is saved leaves a temporary file that does not matter.</summary>
	[Fact]
	public async Task Open_AfterACrashWhileSavingTheDirectory_GoesOn()
	{
		var pictures = new[] { Picture(1, "jpg"), Picture(2, "png") };
		var names = await MakeLight(pictures);
		var join = _joiner.Open(Paths)!;
		join.AddChunk();
		join.MakeDurable();
		File.WriteAllBytes(Paths.ZipDirectory + ".tmp", [1, 2]);

		Join(_joiner.Open(Paths)!);

		Verify(names, pictures);
	}

	/// <summary>A batch read back but not yet recorded as durable is cut off and appended again.</summary>
	[Fact]
	public async Task Open_AfterACrashBeforeTheBatchWasRecorded_AppendsItAgain()
	{
		var pictures = new[] { Picture(1, "jpg"), Picture(2, "png") };
		var names = await MakeLight(pictures);
		var join = _joiner.Open(Paths)!;
		join.AddChunk();
		var snapshot = Snapshot();
		join.MakeDurable();
		var after = File.ReadAllBytes(Paths.Target);
		Restore(snapshot);
		File.WriteAllBytes(Paths.Target, after);

		Join(_joiner.Open(Paths)!);

		Verify(names, pictures);
	}

	/// <summary>Pictures left behind after they became durable are deleted by the next session.</summary>
	[Fact]
	public async Task Open_AfterACrashBeforeThePicturesWereDeleted_DeletesThem()
	{
		var pictures = new[] { Picture(1, "jpg"), Picture(2, "png") };
		var names = await MakeLight(pictures);
		var join = _joiner.Open(Paths)!;
		join.AddChunk();
		join.MakeDurable();
		join.AddChunk();
		join.MakeDurable();
		foreach (var picture in pictures) File.WriteAllBytes(Path.Combine(Pictures, picture.Name), picture.Content);

		var after = _joiner.Open(Paths)!;

		after.AddChunk().Should().BeFalse();
		Directory.GetFiles(Pictures, "*.?ng").Concat(Directory.GetFiles(Pictures, "*.jpg")).Should().BeEmpty();
		Verify(names, pictures);
	}

	/// <summary>A picture that is nowhere means the slides have to be made again.</summary>
	[Fact]
	public async Task Open_WithAMissingPicture_SaysToStartOver()
	{
		var picture = Picture(1, "jpg");
		await MakeLight(picture);
		File.Delete(Path.Combine(Pictures, picture.Name));

		_joiner.Open(Paths).Should().BeNull();
	}

	/// <summary>Once pictures moved into the working file, any change of it from outside means starting over.</summary>
	[Theory]
	[InlineData("deleted")]
	[InlineData("longer")]
	[InlineData("directory")]
	[InlineData("picture, batch open")]
	[InlineData("presentation")]
	public async Task Open_AfterAChangeFromOutside_SaysToStartOver(string change)
	{
		await MakeLight(Picture(1, "jpg"), Picture(2, "png"));
		var join = _joiner.Open(Paths)!;
		join.AddChunk();
		join.MakeDurable();
		var bytes = File.ReadAllBytes(Paths.Target);
		switch (change)
		{
			case "deleted":
				File.Delete(Paths.Target);
				break;
			case "longer":
				File.WriteAllBytes(Paths.Target, [.. bytes, 0]);
				break;
			case "directory":
				bytes[^30] ^= 1;
				File.WriteAllBytes(Paths.Target, bytes);
				break;
			case "picture, batch open":
				join.AddChunk();
				bytes = File.ReadAllBytes(Paths.Target);
				bytes[IndexOfPicture(bytes) + 10] ^= 1;
				File.WriteAllBytes(Paths.Target, bytes);
				break;
			case "presentation":
				await MakeLight(Picture(3, "jpg"), Picture(1, "jpg"));
				File.Delete(Path.Combine(Pictures, Picture(1, "jpg").Name));
				break;
		}

		_joiner.Open(Paths).Should().BeNull();
	}

	/// <summary>A working file that is gone before any picture moved into it is simply made again.</summary>
	[Fact]
	public async Task Open_WithTheFileGoneBeforeAnyPictureMoved_MakesItAgain()
	{
		var pictures = new[] { Picture(1, "jpg") };
		var names = await MakeLight(pictures);
		_joiner.Open(Paths);
		File.Delete(Paths.Target);

		Join(_joiner.Open(Paths)!);

		Verify(names, pictures);
	}

	/// <summary>An I/O error comes out as it is, and what was durable stays.</summary>
	[Fact]
	public async Task AddChunk_WhenAPictureCannotBeRead_ThrowsAndKeepsTheDurableState()
	{
		var pictures = new[] { Picture(1, "jpg"), Picture(2, "png") };
		var names = await MakeLight(pictures);
		var join = _joiner.Open(Paths)!;
		join.AddChunk();
		join.MakeDurable();

		using (new FileStream(Directory.GetFiles(Pictures, "*.?ng").Concat(Directory.GetFiles(Pictures, "*.jpg")).Single(),
			       FileMode.Open, FileAccess.Read, FileShare.None))
		{
			join.Invoking(it => it.AddChunk()).Should().Throw<IOException>();
			join.Invoking(it => it.MakeDurable()).Should().Throw<InvalidOperationException>();
		}

		Join(_joiner.Open(Paths)!);
		Verify(names, pictures);
	}

	/// <summary>A zip holds more than 65,535 entries only as Zip64.</summary>
	[Fact]
	public void AddChunk_WithMoreEntriesThanAPlainZipHolds_GoesOnAfterAPause()
	{
		const int count = 65_600;
		Directory.CreateDirectory(Pictures);
		using (var zip = ZipFile.Open(Paths.Presentation, ZipArchiveMode.Create))
		{
			for (var i = 0; i < count; i++)
			{
				using var marker = zip.CreateEntry($"ppt/media/image{i}.jpg").Open();
				var content = BitConverter.GetBytes(i);
				var name = $"{Convert.ToHexString(SHA256.HashData(content))}.jpg";
				marker.Write(System.Text.Encoding.ASCII.GetBytes($"sf-picture:{name}"));
				File.WriteAllBytes(Path.Combine(Pictures, name), content);
			}
		}

		var joiner = new ZipPictureJoiner(4 * (count - 100));
		var join = joiner.Open(Paths)!;
		join.AddChunk();
		join.MakeDurable();
		Join(joiner.Open(Paths)!);

		using var joined = ZipFile.OpenRead(Paths.Target);
		joined.Entries.Should().HaveCount(count);
		foreach (var i in new[] { 0, count / 2, count - 1 })
		{
			using var content = joined.GetEntry($"ppt/media/image{i}.jpg")!.Open();
			var bytes = new byte[4];
			content.ReadExactly(bytes);
			bytes.Should().Equal(BitConverter.GetBytes(i));
		}
	}

	private static Fake Picture(int seed, string extension)
	{
		var content = new byte[5000];
		new Random(seed).NextBytes(content);
		byte[] magic = extension == "jpg" ? [0xFF, 0xD8, 0xFF] : [0x89, 0x50, 0x4E, 0x47];
		magic.CopyTo(content, 0);
		return new Fake($"{Convert.ToHexString(SHA256.HashData(content))}.{extension}", content);
	}

	private static ReadOnlySlide Source(ReadOnlyPresentation template)
	{
		return template.Slides.First(slide => slide.Shapes.Any(shape => shape.HasImage));
	}

	private static void Link(Slide slide, string picture)
	{
		foreach (var shape in slide.Shapes.Where(shape => shape.HasImage)) shape.LinkImage(picture);
	}

	// One slide for each picture, on every picture shape of it.
	private async Task<List<string>> MakeLight(params Fake[] pictures)
	{
		Directory.CreateDirectory(Pictures);
		foreach (var picture in pictures) File.WriteAllBytes(Path.Combine(Pictures, picture.Name), picture.Content);
		await Make(Paths.Presentation, pictures, (shape, picture) => shape.LinkImage(picture.Name));
		return pictures.Select(picture => picture.Name).ToList();
	}

	private async Task Make(string path, Fake[] pictures, Action<Shape, Fake> place)
	{
		File.Copy(TemplatePath, path, true);
		using var working = (await _service.OpenPresentationAsync(new(path), Ct)).Require();
		using var template = (await _service.OpenPresentationReadOnlyAsync(new(TemplatePath), Ct)).Require();
		while (working.SlideCount > 0) working.RemoveSlideAt(0);
		foreach (var picture in pictures)
		foreach (var shape in working.AddSlide(Source(template)).Shapes.Where(shape => shape.HasImage))
			place(shape, picture);
		working.Save();
	}

	private static void Join(IPictureJoin join)
	{
		while (join.AddChunk()) join.MakeDurable();
	}

	private void Verify(List<string> names, Fake[] pictures)
	{
		using var document = PresentationDocument.Open(Paths.Target, false);
		var slides = document.PresentationPart!.Presentation!.SlideIdList!
			.Elements<DocumentFormat.OpenXml.Presentation.SlideId>()
			.Select(id => (SlidePart)document.PresentationPart.GetPartById(id.RelationshipId!)).ToList();
		slides.Should().HaveCount(names.Count);
		foreach (var (slide, picture) in slides.Zip(pictures))
		{
			var images = slide.ImageParts.Select(part =>
			{
				using var stream = part.GetStream();
				var content = new MemoryStream();
				stream.CopyTo(content);
				return (part.ContentType, Content: content.ToArray());
			}).ToList();
			var type = picture.Name.EndsWith("jpg", StringComparison.Ordinal) ? "image/jpeg" : "image/png";
			images.Should().Contain(image => image.ContentType == type && image.Content.SequenceEqual(picture.Content));
		}

		Marked(Paths.Target).Should().BeEmpty();
	}

	private static List<string> Marked(string path)
	{
		using var zip = ZipFile.OpenRead(path);
		return zip.Entries.Where(entry =>
		{
			using var reader = new StreamReader(entry.Open());
			return reader.ReadToEnd().StartsWith("sf-picture:", StringComparison.Ordinal);
		}).Select(entry => entry.FullName).ToList();
	}

	private static List<string> Errors(string path)
	{
		using var file = PresentationDocument.Open(path, false);
		return new OpenXmlValidator(FileFormatVersions.Microsoft365).Validate(file, Ct)
			.Select(error => $"{error.Path?.XPath} {error.Description}").ToList();
	}

	// The offset of the zip directory, from the end record of a file under 4 GB without a comment.
	private static int DirectoryStart(byte[] zip)
	{
		return BitConverter.ToInt32(zip, zip.Length - 6);
	}

	// Where the content of the first joined picture begins.
	private static int IndexOfPicture(byte[] zip)
	{
		var content = Picture(1, "jpg").Content;
		return zip.AsSpan().IndexOf(content.AsSpan(0, 64));
	}

	private Dictionary<string, byte[]> Snapshot()
	{
		return Directory.GetFiles(_folder, "*", SearchOption.AllDirectories).ToDictionary(path => path, File.ReadAllBytes);
	}

	private void Restore(Dictionary<string, byte[]> snapshot)
	{
		foreach (var path in Directory.GetFiles(_folder, "*", SearchOption.AllDirectories)) File.Delete(path);
		foreach (var (path, content) in snapshot) File.WriteAllBytes(path, content);
	}

	private sealed record Fake(string Name, byte[] Content);
}
