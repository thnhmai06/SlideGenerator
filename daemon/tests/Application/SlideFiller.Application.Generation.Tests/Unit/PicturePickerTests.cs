/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation.Tests
 * File: PicturePickerTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Logging.Ports;
using System.Drawing;
using System.Net;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SlideFiller.Application.Cloud.Ports;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Application.Images.Services;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Settings;
using SlideFiller.Infrastructure.Storage.Services;
using Xunit;
using Image = SlideFiller.Domain.Images.Image;

namespace SlideFiller.Application.Generation.Tests.Unit;

/// <summary>Unit tests for <see cref="PicturePicker" />, with real files and a fake network, loader and cropper.</summary>
public sealed class PicturePickerTests : IDisposable
{
	private static readonly RoiOption First = new InterestOption { Type = InterestType.Entropy };
	private static readonly RoiOption Second = new InterestOption { Type = InterestType.Attention };

	private readonly ImageCache _cache;
	private readonly ICloudClient _cloud = Substitute.For<ICloudClient>();
	private readonly ICropper _cropper = Substitute.For<ICropper>();
	private readonly string _folder = Directory.CreateTempSubdirectory("slidefiller-picker-").FullName;
	private readonly Image _image = Substitute.For<Image>();
	private readonly IImageLoader _loader = Substitute.For<IImageLoader>();

	/// <summary>Every file opens and every crop works, until a test says otherwise.</summary>
	public PicturePickerTests()
	{
		var settings = Substitute.For<ISettingProvider>();
		settings.Current.Returns(new Setting
		{
			Network = new Setting.NetworkSetting { Retry = new Setting.RetrySetting { MaxRetries = 0, Timeout = 30 } }
		});
		var clients = Substitute.For<IHttpClientFactory>();
		clients.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient());
		_cache = new ImageCache(new LocalFileStore(), Path.Combine(_folder, "cache"), _cloud, _loader, clients,
			settings, Substitute.For<ILog>());

		// Of other proportions than any frame here, so there is something to crop.
		_image.Metadata.Returns(new ImageMetadata(new Size(1000, 1), 3));
		_loader.Open(Arg.Any<string>()).Returns(_image);
		_cropper.CropAsync(Arg.Any<Image>(), Arg.Any<Size>(), Arg.Any<RoiOption[]>())
			.Returns(_ => ValueTask.FromResult<Image?>(Substitute.For<Image>()));
	}

	/// <inheritdoc />
	public void Dispose()
	{
		_cache.Dispose();
		Directory.Delete(_folder, true);
	}

	/// <summary>A blank column is skipped, and the next one gives the picture.</summary>
	[Fact]
	public async Task PickAsync_FirstColumnBlank_TakesTheNextWithoutProblems()
	{
		var file = CreateFile("an.jpg");

		var picked = await PickAsync(["  ", file]);

		picked.Image.Should().NotBeNull();
		picked.Column.Should().Be("c1");
		picked.Crop.Should().Be(First);
		picked.IsFallback.Should().BeFalse();
		picked.Problems.Should().BeEmpty();
	}

	/// <summary>Each failed column is reported as written, and the first that works wins.</summary>
	[Fact]
	public async Task PickAsync_EarlierColumnsFail_ReportsEachAndTakesTheFirstThatWorks()
	{
		var missing = Path.Combine(_folder, "missing.jpg");
		var good = CreateFile("good.jpg");
		_cloud.InspectAsync(Arg.Any<Uri>(), Arg.Any<HttpClient>(), Arg.Any<CancellationToken>())
			.ThrowsAsync(new HttpRequestException("gone", null, HttpStatusCode.NotFound));

		var picked = await PickAsync(["abc", "an.jpg", " example.com/a.jpg ", missing, good]);

		picked.Column.Should().Be("c4");
		picked.Problems.Should().Equal(
			new PictureProblem.NotAPicture("c0", "abc"),
			new PictureProblem.PathNotFull("c1", "an.jpg"),
			new PictureProblem.LinkUnreachable("c2", "example.com/a.jpg", 404),
			new PictureProblem.LinkUnreachable("c3", missing));
	}

	/// <summary>A local path is not a picture when the request forbids local paths.</summary>
	[Fact]
	public async Task PickAsync_LocalPathsNotAllowed_IsNotAPicture()
	{
		var file = CreateFile("an.jpg");

		var picked = await PickAsync([file], allowLocalPaths: false);

		picked.Image.Should().BeNull();
		picked.Problems.Should().Equal(new PictureProblem.NotAPicture("c0", file));
	}

	/// <summary>A file the loader rejects is not a picture.</summary>
	[Fact]
	public async Task PickAsync_FileCannotBeDecoded_IsNotAPicture()
	{
		var file = CreateFile("text.jpg");
		_loader.Open(file).Throws(new InvalidDataException());

		var picked = await PickAsync([file]);

		picked.Problems.Should().Equal(new PictureProblem.NotAPicture("c0", file));
	}

	/// <summary>The crops are tried in order, and the one that works is told.</summary>
	[Fact]
	public async Task PickAsync_FirstCropDoesNotFit_TellsTheSecond()
	{
		_cropper.CropAsync(Arg.Any<Image>(), Arg.Any<Size>(), Arg.Is<RoiOption[]>(o => o![0] == First))
			.Returns(ValueTask.FromResult<Image?>(null));

		var picked = await PickAsync([CreateFile("an.jpg")]);

		picked.Crop.Should().Be(Second);
		picked.Skipped.Should().Equal(First);
		picked.Problems.Should().BeEmpty();
	}

	/// <summary>A crop that throws gives way to the next one, and the failure of the app is told.</summary>
	[Fact]
	public async Task PickAsync_FirstCropThrows_TakesTheSecondAndTellsTheAppFailed()
	{
		var file = CreateFile("an.jpg");
		CropsThrow(First);

		var picked = await PickAsync([file]);

		picked.Image.Should().NotBeNull();
		picked.Crop.Should().Be(Second);
		picked.Skipped.Should().BeEmpty();
		picked.AppFailed.Should().BeTrue();
		picked.Problems.Should().Equal(new PictureProblem.ProcessingFailed("c0", file));
	}

	/// <summary>When every crop throws the next column has its turn, and the fallback the same crops.</summary>
	[Fact]
	public async Task PickAsync_EveryCropThrows_GoesOnToTheFallback()
	{
		var file = CreateFile("an.jpg");
		var fallback = CreateFile("fallback.png");
		CropsThrow(First, Second);

		var picked = await PickAsync([file], fallback);

		picked.Image.Should().BeNull();
		picked.Problems.Should().Equal(new PictureProblem.ProcessingFailed("c0", file),
			new PictureProblem.ProcessingFailed(null, fallback));
	}

	/// <summary>The fallback too gets the second crop when the first throws.</summary>
	[Fact]
	public async Task PickAsync_FirstCropThrowsOnTheFallback_TakesTheSecond()
	{
		CropsThrow(First);

		var picked = await PickAsync([""], CreateFile("fallback.png"));

		picked.IsFallback.Should().BeTrue();
		picked.Crop.Should().Be(Second);
		picked.AppFailed.Should().BeTrue();
	}

	/// <summary>Pixels that cannot be read are the fault of the file, not of the app, and end its crops.</summary>
	[Fact]
	public async Task PickAsync_PixelsCannotBeRead_IsCropFailed()
	{
		var file = CreateFile("an.jpg");
		CropsThrow(First);
		_image.When(image => image.Encode(Arg.Any<Stream>())).Throw(new InvalidDataException());

		var picked = await PickAsync([file]);

		picked.AppFailed.Should().BeFalse();
		picked.Problems.Should().Equal(new PictureProblem.CropFailed("c0", file));
		await _cropper.DidNotReceive().CropAsync(Arg.Any<Image>(), Arg.Any<Size>(), Arg.Is<RoiOption[]>(o => o![0] == Second));
	}

	/// <summary>An image library that cannot be loaded does not make the file no picture.</summary>
	[Fact]
	public async Task PickAsync_ImageLibraryIsBroken_IsNoFaultOfTheFile()
	{
		var file = CreateFile("an.jpg");
		_loader.Open(file).Throws(new DllNotFoundException());

		var picked = await PickAsync([file]);

		picked.Problems.Should().Equal(new PictureProblem.ProcessingFailed("c0", file));
	}

	/// <summary>Without a working crop there is no picture.</summary>
	[Fact]
	public async Task PickAsync_NoCropWorks_IsCropFailed()
	{
		var file = CreateFile("an.jpg");
		_cropper.CropAsync(Arg.Any<Image>(), Arg.Any<Size>(), Arg.Any<RoiOption[]>())
			.Returns(ValueTask.FromResult<Image?>(null));

		var picked = await PickAsync([file]);

		picked.Image.Should().BeNull();
		picked.Crop.Should().BeNull();
		picked.Problems.Should().Equal(new PictureProblem.CropFailed("c0", file));
	}

	/// <summary>The fallback follows the columns, and their problems stay.</summary>
	[Fact]
	public async Task PickAsync_ColumnsFail_TakesTheFallback()
	{
		var picked = await PickAsync(["abc"], CreateFile("fallback.png"), false);

		picked.Image.Should().NotBeNull();
		picked.IsFallback.Should().BeTrue();
		picked.Column.Should().BeNull();
		picked.Problems.Should().Equal(new PictureProblem.NotAPicture("c0", "abc"));
	}

	/// <summary>A missing fallback leaves no picture and is told.</summary>
	[Fact]
	public async Task PickAsync_FallbackMissing_ReportsIt()
	{
		var fallback = Path.Combine(_folder, "none.png");

		var picked = await PickAsync([""], fallback);

		picked.Image.Should().BeNull();
		picked.IsFallback.Should().BeFalse();
		picked.Problems.Should().Equal(new FallbackNotFound(fallback));
	}

	/// <summary>All blank columns without a fallback are not a failure.</summary>
	[Fact]
	public async Task PickAsync_AllBlank_GivesNothingAndNoProblem()
	{
		var picked = await PickAsync(["", "  "]);

		picked.Image.Should().BeNull();
		picked.Problems.Should().BeEmpty();
	}

	private void CropsThrow(params RoiOption[] options)
	{
		_cropper.CropAsync(Arg.Any<Image>(), Arg.Any<Size>(), Arg.Is<RoiOption[]>(o => options.Contains(o![0])))
			.Throws(new InvalidOperationException("boom"));
	}

	private string CreateFile(string name)
	{
		var path = Path.Combine(_folder, name);
		File.WriteAllBytes(path, [1]);
		return path;
	}

	private Task<PickedPicture> PickAsync(string[] cells, string? fallback = null, bool allowLocalPaths = true)
	{
		var columns = cells.Select((_, i) => new ColumnIdentifier($"c{i}")).ToArray();
		var row = columns.Zip(cells).ToDictionary(c => c.First, c => c.Second);
		var instruction = new ImageInstruction(new HashSet<ShapeIdentifier>(), columns,
			new ImageEditInstruction([First, Second]), fallback);
		var picker = new PicturePicker(new LocalFileStore(), _loader, _cropper, _cache, allowLocalPaths);
		return picker.PickAsync(instruction, row, new Size(10, 10), null, null, Substitute.For<ILog>(), TestContext.Current.CancellationToken);
	}
}
