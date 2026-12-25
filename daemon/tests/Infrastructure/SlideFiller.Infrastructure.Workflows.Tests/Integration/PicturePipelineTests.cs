/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Workflows.Tests
 * File: PicturePipelineTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SlideFiller.Application.Cloud.Ports;
using SlideFiller.Application.Generation.Services;
using SlideFiller.Application.Images;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Application.Images.Services;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Settings.Ports;
using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Settings;
using SlideFiller.Infrastructure.Images;
using SlideFiller.Infrastructure.Storage.Services;
using Xunit;
using Interpretation = NetVips.Enums.Interpretation;
using Vips = NetVips.Image;

namespace SlideFiller.Infrastructure.Workflows.Tests.Integration;

/// <summary>What goes into a shape, from a real picture file through the real loader and croppers.</summary>
[Trait("Category", "Integration")]
public sealed class PicturePipelineTests : IDisposable
{
	private readonly ImageCache _cache;
	private readonly string _folder = Directory.CreateTempSubdirectory("slidefiller-pipeline-").FullName;
	private readonly ILog _log = Substitute.For<ILog>();
	private readonly ServiceProvider _provider;

	/// <summary>Composes the real image services; the pictures are local files, so nothing is downloaded.</summary>
	public PicturePipelineTests()
	{
		_provider = new ServiceCollection().AddImageServices().AddImageApplication().BuildServiceProvider();
		var settings = Substitute.For<ISettingProvider>();
		settings.Current.Returns(new Setting());
		_cache = new ImageCache(new LocalFileStore(), Path.Combine(_folder, "cache"), Substitute.For<ICloudClient>(),
			_provider.GetRequiredService<IImageLoader>(), Substitute.For<IHttpClientFactory>(), settings, _log);
	}

	/// <inheritdoc />
	public void Dispose()
	{
		_cache.Dispose();
		_provider.Dispose();
		Directory.Delete(_folder, true);
	}

	/// <summary>A 16-bit picture keeps its colour and its resolution.</summary>
	[Fact]
	public async Task PickAsync_SixteenBitPng_KeepsColourAndResolution()
	{
		using var source = Solid(400, 200, Interpretation.Rgb16, true, 200 * 257, 100 * 257, 50 * 257);

		using var result = await PickImageAsync(Save(source, "deep.png"), new Size(100, 100));

		ShouldBe(result, 200, 200, 200, 100, 50);
	}

	/// <summary>A 16-bit grey picture stays grey, at the same lightness.</summary>
	[Fact]
	public async Task PickAsync_SixteenBitGrey_KeepsLightness()
	{
		using var source = Solid(60, 60, Interpretation.Grey16, true, 128 * 257);

		using var result = await PickImageAsync(Save(source, "grey16.png"), new Size(10, 10));

		ShouldBe(result, 60, 60, 128);
	}

	/// <summary>Grey with a half transparent alpha keeps both, in 8 and 16 bit.</summary>
	[Theory]
	[InlineData(Interpretation.Bw, 1, false)]
	[InlineData(Interpretation.Grey16, 257, true)]
	public async Task PickAsync_GreyWithAlpha_KeepsAlpha(Interpretation space, int scale, bool wide)
	{
		using var source = Solid(60, 60, space, wide, 100 * scale, 128 * scale);

		using var result = await PickImageAsync(Save(source, $"ga{scale}.png"), new Size(10, 10));

		result.Format.Should().Be(NetVips.Enums.BandFormat.Uchar);
		var pixel = result[30, 30];
		pixel[0].Should().BeApproximately(100, 3);
		pixel[^1].Should().BeApproximately(128, 2);
	}

	/// <summary>A CMYK JPEG comes out as sRGB in its own colour.</summary>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task PickAsync_CmykJpeg_IsSrgb(bool profile)
	{
		using var red = Solid(80, 80, Interpretation.Srgb, false, 220, 30, 30);
		using var source = profile ? red.IccTransform("cmyk", inputProfile: "srgb") : Solid(80, 80, Interpretation.Cmyk, false, 0, 255, 255, 0);

		using var result = await PickImageAsync(Save(source, $"cmyk{profile}.jpg"), new Size(10, 10));

		result.Bands.Should().Be(3);
		var pixel = result[40, 40];
		pixel[0].Should().BeGreaterThan(180);
		pixel[1].Should().BeLessThan(80);
		pixel[2].Should().BeLessThan(80);
	}

	/// <summary>The colours of a picture with another profile are converted to sRGB.</summary>
	[Fact]
	public async Task PickAsync_WideGamutProfile_IsConvertedToSrgb()
	{
		using var colour = Solid(80, 80, Interpretation.Srgb, false, 200, 100, 50);
		using var source = colour.IccTransform("p3", inputProfile: "srgb");
		var path = Save(source, "p3.jpg");

		var picked = await PickAsync(path, new Size(10, 10));

		picked.Image!.ToArray().Should().NotEqual(await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
		using var result = Vips.NewFromBuffer(picked.Image!.ToArray());
		ShouldBe(result, 80, 80, 200, 100, 50);
	}

	/// <summary>Transparent pixels stay transparent.</summary>
	[Fact]
	public async Task PickAsync_TransparentPixels_StayTransparent()
	{
		using var source = Solid(100, 50, Interpretation.Srgb, false, 10, 20, 30, 0);

		var picked = await PickAsync(Save(source, "clear.png"), new Size(10, 10));

		IsPng(picked).Should().BeTrue();
		using var result = Vips.NewFromBuffer(picked.Image!.ToArray());
		result.Width.Should().Be(50);
		result[25, 25][3].Should().Be(0);
	}

	/// <summary>A cropped JPEG becomes a PNG with the very pixels of the original, so nothing is compressed again.</summary>
	[Fact]
	public async Task PickAsync_CroppedJpeg_IsALosslessPng()
	{
		using var noise = Vips.Gaussnoise(200, 100, sigma: 60, mean: 128).Cast(NetVips.Enums.BandFormat.Uchar);
		using var source = noise.Bandjoin(noise.Rot180(), noise.Rot180()).Copy(interpretation: Interpretation.Srgb);
		var path = Save(source, "noise.jpg");

		var picked = await PickAsync(path, new Size(100, 100));

		IsPng(picked).Should().BeTrue();
		using var result = Vips.NewFromBuffer(picked.Image!.ToArray());
		using var original = Vips.NewFromFile(path);
		using var middle = original.ExtractArea(50, 0, 100, 100);
		result.WriteToMemory<byte>().Should().Equal(middle.WriteToMemory<byte>());
	}

	/// <summary>A picture smaller than the frame is cut to its proportions and never enlarged.</summary>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task PickAsync_SmallerThanTheFrame_IsNotEnlarged(bool interest)
	{
		using var source = Solid(40, 20, Interpretation.Srgb, false, 1, 2, 3);
		RoiOption option = interest
			? new InterestOption { Type = InterestType.Attention }
			: new AnchorOption { Type = AnchorType.Image };

		using var result = await PickImageAsync(Save(source, $"small{interest}.png"), new Size(400, 400), option);

		(result.Width, result.Height).Should().Be((20, 20));
	}

	/// <summary>An interest crop keeps the resolution and still takes the part that is interesting.</summary>
	[Fact]
	public async Task PickAsync_InterestCrop_TakesTheDetailAtFullResolution()
	{
		using var flat = Solid(800, 400, Interpretation.Srgb, false, 128, 128, 128);
		using var noise = Vips.Gaussnoise(200, 400, sigma: 80, mean: 128).Cast(NetVips.Enums.BandFormat.Uchar);
		using var coloured = noise.Bandjoin(noise, noise).Copy(interpretation: Interpretation.Srgb);
		using var source = flat.Insert(coloured, 600, 0);

		using var result = await PickImageAsync(Save(source, "noise.png"), new Size(50, 50),
			new InterestOption { Type = InterestType.Entropy });

		(result.Width, result.Height).Should().Be((400, 400));
		result.ExtractArea(250, 0, 150, 400).Deviate().Should().BeGreaterThan(30);
	}

	/// <summary>A JPEG turned by its EXIF orientation is written upright.</summary>
	[Fact]
	public async Task PickAsync_RotatedJpeg_IsWrittenUpright()
	{
		using var solid = Solid(40, 20, Interpretation.Srgb, false, 200, 100, 50);
		using var source = solid.Mutate(image => image.Set(NetVips.GValue.GIntType, "orientation", 6));
		var path = Save(source, "turned.jpg");

		var picked = await PickAsync(path, new Size(100, 200));

		using var result = Vips.NewFromBuffer(picked.Image!.ToArray());
		(result.Width, result.Height).Should().Be((20, 40));
		result.Contains("orientation").Should().BeFalse();
	}

	/// <summary>
	///     A picture that already fits becomes a PNG of all its pixels, even when it is a pixel off, without its
	///     metadata.
	/// </summary>
	[Theory]
	[InlineData("same.jpg", 3, 200)]
	[InlineData("same.png", 3, 200)]
	[InlineData("grey.png", 1, 200)]
	[InlineData("near.jpg", 3, 401)]
	public async Task PickAsync_AlreadyFits_IsAPngWithoutMetadata(string name, int bands, int frameWidth)
	{
		using var source = bands == 1
			? Solid(200, 100, Interpretation.Bw, false, 90)
			: Solid(200, 100, Interpretation.Srgb, false, 90, 60, 30);
		using var described = source.Mutate(image =>
		{
			image.Set(NetVips.GValue.GStrType, "exif-ifd0-Model", "SECRET");
			image.Set(NetVips.GValue.GStrType, "png-comment-0-Comment", "SECRET");
		});
		var path = Save(described, name);
		await File.AppendAllTextAsync(path, "SECRET", TestContext.Current.CancellationToken);

		var picked = await PickAsync(path, new Size(frameWidth, frameWidth == 401 ? 200 : 100));

		var bytes = picked.Image!.ToArray();
		IsPng(picked).Should().BeTrue();
		System.Text.Encoding.Latin1.GetString(bytes).Should().NotContain("SECRET").And.NotContain("Exif");
		using var result = Vips.NewFromBuffer(bytes);
		using var original = Vips.NewFromFile(path);
		result.WriteToMemory<byte>().Should().Equal(original.WriteToMemory<byte>());
		picked.Crop.Should().NotBeNull();
	}

	/// <summary>A file that is no picture is told apart from a crop that fails, and the log says why.</summary>
	[Fact]
	public async Task PickAsync_BrokenFile_IsNotAPictureAndLogsTheDetail()
	{
		var path = Path.Combine(_folder, "broken.jpg");
		await File.WriteAllTextAsync(path, "not a picture", TestContext.Current.CancellationToken);

		var picked = await PickAsync(path, new Size(10, 10));

		picked.Problems.Should().Equal(new PictureProblem.NotAPicture("c0", path));
		LoggedDetails().Should().ContainSingle().Which.Should().NotContain(path);
	}

	/// <summary>A picture whose pixels are cut off fails at the crop, also when it would be copied.</summary>
	[Theory]
	[InlineData(10, 10)]
	[InlineData(200, 100)]
	public async Task PickAsync_TruncatedPng_IsCropFailed(int width, int height)
	{
		using var source = Vips.Gaussnoise(200, 100).Cast(NetVips.Enums.BandFormat.Uchar);
		var path = Save(source, $"cut{width}.png");
		var bytes = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
		await File.WriteAllBytesAsync(path, bytes[..(bytes.Length / 2)], TestContext.Current.CancellationToken);

		var picked = await PickAsync(path, new Size(width, height));

		picked.Image.Should().BeNull();
		picked.Problems.Should().Equal(new PictureProblem.CropFailed("c0", path));
		LoggedDetails().Should().ContainSingle().Which.Should().NotContain(path);
	}

	/// <summary>A crop that throws on a good picture is a failure of the app, and it is announced while it runs.</summary>
	[Fact]
	public async Task PickAsync_CropThrows_IsProcessingFailedAfterTheStage()
	{
		using var source = Solid(40, 20, Interpretation.Srgb, false, 1, 2, 3);
		var path = Save(source, "throws.png");
		var cropper = Substitute.For<ICropper>();
		cropper.CropAsync(Arg.Any<SlideFiller.Domain.Images.Image>(), Arg.Any<Size>(), Arg.Any<RoiOption[]>())
			.Throws(new InvalidOperationException("boom"));
		var stages = 0;

		var picked = await PickAsync(path, new Size(10, 10), cropper: cropper, onCropping: () => stages++);

		stages.Should().Be(1);
		picked.Problems.Should().Equal(new PictureProblem.ProcessingFailed("c0", path));
		LoggedDetails().Should().ContainSingle().Which.Should().Contain("boom");
	}

	private static Vips Solid(int width, int height, Interpretation space, bool wide, params int[] bands)
	{
		using var black = Vips.Black(width, height);
		using var typed = black.Cast(wide ? NetVips.Enums.BandFormat.Ushort : NetVips.Enums.BandFormat.Uchar);
		using var image = typed.NewFromImage(bands.Select(b => (double)b).ToArray());
		return image.Copy(interpretation: space);
	}

	private string Save(Vips image, string name)
	{
		var path = Path.Combine(_folder, name);
		image.WriteToFile(path);
		return path;
	}

	private static bool IsPng(PickedPicture picked) => picked.Image!.ToArray()[0] == 0x89;

	private static void ShouldBe(Vips image, int width, int height, params int[] pixel)
	{
		(image.Width, image.Height, image.Bands).Should().Be((width, height, pixel.Length));
		image.Format.Should().Be(NetVips.Enums.BandFormat.Uchar);
		var actual = image[width / 2, height / 2];
		for (var i = 0; i < pixel.Length; i++) actual[i].Should().BeApproximately(pixel[i], 4);
	}

	private IEnumerable<string> LoggedDetails() => _log.ReceivedCalls()
		.Select(call => call.GetArguments())
		.Where(arguments => arguments[0] is LogLevel.Debug)
		.Select(arguments => (string)arguments[1]!);

	private async Task<Vips> PickImageAsync(string path, Size size, RoiOption? option = null)
	{
		var picked = await PickAsync(path, size, option);
		picked.Problems.Should().BeEmpty();
		return Vips.NewFromBuffer(picked.Image!.ToArray());
	}

	private Task<PickedPicture> PickAsync(string path, Size size, RoiOption? option = null, ICropper? cropper = null,
		Action? onCropping = null)
	{
		var column = new ColumnIdentifier("c0");
		var instruction = new ImageInstruction(new HashSet<ShapeIdentifier>(), [column],
			new ImageEditInstruction([option ?? new AnchorOption { Type = AnchorType.Image }]), null);
		var picker = new PicturePicker(new LocalFileStore(), _provider.GetRequiredService<IImageLoader>(),
			cropper ?? _provider.GetRequiredService<ICropper>(), _cache, true);
		return picker.PickAsync(instruction, new Dictionary<ColumnIdentifier, string> { [column] = path }, size,
			null, onCropping, _log, TestContext.Current.CancellationToken);
	}
}
