/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Images.Tests
 * File: AnchorCropperTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using System.Numerics;
using FluentAssertions;
using NSubstitute;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Application.Images.Services;
using SlideFiller.Domain.Images;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Domain.Images.Faces;
using Xunit;

namespace SlideFiller.Application.Images.Tests.Unit;

/// <summary>
///     Unit tests for <see cref="AnchorCropper" />, verifying that it passes the correct crop
///     rectangle to <see cref="Image.Crop" /> for each <see cref="AnchorType" /> and that
///     face detection is only triggered for face-based anchors.
/// </summary>
public sealed class AnchorCropperTests
{
	private readonly AnchorCropper _cropper;
	private readonly IFaceDetector _faceDetector = Substitute.For<IFaceDetector>();

	public AnchorCropperTests()
	{
		_cropper = new AnchorCropper(_faceDetector);
	}

	#region ROI bounds invariant

	/// <summary>
	///     Verifies that the crop rectangle passed to <see cref="Image.Crop" />
	///     always lies entirely within the source image bounds.
	/// </summary>
	[Theory]
	[InlineData(300, 200, 100, 100)]
	[InlineData(50, 50, 200, 200)]
	[InlineData(400, 300, 400, 300)]
	public async Task CropAsync_AnyImageSize_CropRectAlwaysWithinImageBounds(
		int imgW, int imgH, int targetW, int targetH)
	{
		SetFaces();
		var cropResult = Substitute.For<Image>();
		var resizeResult = Substitute.For<Image>();
		var source = FakeSource(cropResult, resizeResult, imgW, imgH,
			Math.Min(targetW, imgW), Math.Min(targetH, imgH));

		await _cropper.CropAsync(source, new Size(targetW, targetH),
			new AnchorOption { Type = AnchorType.Image });

		source.Received(1).Crop(Arg.Is<Rectangle>(r =>
			r.X >= 0 && r.Y >= 0 &&
			r.Right <= imgW && r.Bottom <= imgH));
	}

	#endregion

	#region AnchorType.Eyes

	/// <summary>
	///     Verifies that <see cref="AnchorType.Eyes" /> with rule-of-thirds pivot calls
	///     <see cref="Image.Crop" /> at the eye centroid.
	/// </summary>
	[Fact]
	public async Task CropAsync_EyesAnchorRuleOfThirdsPivot_FaceWithEyes_CropCalledAtEyesCenter()
	{
		// RightEye=(110,115), LeftEye=(135,115) → EyesCenter=(122,115)
		SetFaces(new Face(
			new Rectangle(100, 100, 60, 60),
			new Point(110, 115),
			new Point(135, 115)));
		var cropResult = Substitute.For<Image>();
		var resizeResult = Substitute.For<Image>();
		var source = FakeSource(cropResult, resizeResult);

		await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Eyes, Pivot = new Vector2(0.5f, 1 / 3f) });

		// window = largest 1:1 area of 300x200 = 200x200; anchor=(122,115); pivot=(0.5,1/3):
		// x=round(122-100)=22, y=round(115-66.67)=48 -> bottom 248 > 200, clamped to y=0
		source.Received(1).Crop(new Rectangle(22, 0, 200, 200));
	}

	#endregion

	#region Single points

	/// <summary>Each single-point anchor crops around that point of the face, not around another one.</summary>
	[Theory]
	[InlineData(AnchorType.RightEye, 40)]
	[InlineData(AnchorType.LeftEye, 80)]
	[InlineData(AnchorType.RightMouth, 120)]
	[InlineData(AnchorType.LeftMouth, 160)]
	public async Task CropAsync_PointAnchor_CropsAroundThatPoint(AnchorType type, int x)
	{
		SetFaces(new Face(new Rectangle(20, 20, 160, 160), new Point(40, 100), new Point(80, 100), null,
			new Point(120, 100), new Point(160, 100)));
		var source = FakeSource(Substitute.For<Image>(), Substitute.For<Image>(), 1000, 200, 100, 100);

		await _cropper.CropAsync(source, new Size(10, 200), new AnchorOption { Type = type });

		// window = largest 1:20 area of 1000x200 = 10x200, centered on x
		source.Received(1).Crop(new Rectangle(x - 5, 0, 10, 200));
	}

	/// <summary>A single eye moves by the eye distance, a single mouth corner by the mouth width.</summary>
	[Theory]
	[InlineData(AnchorType.LeftEye, 100)]
	[InlineData(AnchorType.RightMouth, 180)]
	public async Task CropAsync_PointAnchorWithRatio_MovesBySpanOfThePair(AnchorType type, int x)
	{
		SetFaces(new Face(new Rectangle(20, 20, 160, 160), new Point(40, 100), new Point(80, 100), null,
			new Point(120, 100), new Point(240, 100)));
		var source = FakeSource(Substitute.For<Image>(), Substitute.For<Image>(), 1000, 200, 100, 100);

		await _cropper.CropAsync(source, new Size(10, 200),
			new AnchorOption { Type = type, Ratio = new Vector2(0.5f, 0) });

		source.Received(1).Crop(new Rectangle(x - 5, 0, 10, 200));
	}

	/// <summary>A face without the wanted point does not fit.</summary>
	[Theory]
	[InlineData(AnchorType.RightEye)]
	[InlineData(AnchorType.LeftEye)]
	[InlineData(AnchorType.RightMouth)]
	[InlineData(AnchorType.LeftMouth)]
	public async Task CropAsync_PointAnchorFaceWithoutPoint_ReturnsNull(AnchorType type)
	{
		SetFaces(new Face(new Rectangle(20, 20, 160, 160)));
		var source = FakeSource(Substitute.For<Image>(), Substitute.For<Image>());

		(await _cropper.CropAsync(source, new Size(100, 100), new AnchorOption { Type = type })).Should().BeNull();
	}

	#endregion

	#region AnchorType.Nose

	/// <summary>
	///     Verifies that <see cref="AnchorType.Nose" /> calls <see cref="Image.Crop" />
	///     at the nose landmark.
	/// </summary>
	[Fact]
	public async Task CropAsync_NoseAnchor_FaceWithNose_CropCalledAtNose()
	{
		// Face rect (100,100,50,50), Nose=(120,130)
		SetFaces(new Face(new Rectangle(100, 100, 50, 50), Nose: new Point(120, 130)));
		var cropResult = Substitute.For<Image>();
		var resizeResult = Substitute.For<Image>();
		var source = FakeSource(cropResult, resizeResult);

		await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Nose });

		// window 200x200; anchor=(120,130): x=120-100=20, y=130-100=30 -> clamped to y=0
		source.Received(1).Crop(new Rectangle(20, 0, 200, 200));
	}

	#endregion

	#region AnchorType.Mouth

	/// <summary>
	///     Verifies that <see cref="AnchorType.Mouth" /> calls <see cref="Image.Crop" />
	///     at the mouth midpoint.
	/// </summary>
	[Fact]
	public async Task CropAsync_MouthAnchor_FaceWithMouth_CropCalledAtMouthCenter()
	{
		// RightMouth=(110,140), LeftMouth=(130,140) → MouthCenter=(120,140)
		SetFaces(new Face(
			new Rectangle(100, 100, 50, 50),
			RightMouth: new Point(110, 140),
			LeftMouth: new Point(130, 140)));
		var cropResult = Substitute.For<Image>();
		var resizeResult = Substitute.For<Image>();
		var source = FakeSource(cropResult, resizeResult);

		await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Mouth });

		// window 200x200; anchor=(120,140): x=120-100=20, y=140-100=40 -> clamped to y=0
		source.Received(1).Crop(new Rectangle(20, 0, 200, 200));
	}

	#endregion

	#region Multi-face centroid

	/// <summary>
	///     Verifies that when two faces are present, <see cref="AnchorType.Face" /> crops at the
	///     centroid of the two face centres.
	/// </summary>
	[Fact]
	public async Task CropAsync_FaceAnchor_TwoFaces_CropAtCentroid()
	{
		// Face1: rect(100,100,50,50) → center=(125,125)
		// Face2: rect(200,100,50,50) → center=(225,125)
		// centroid = ((125+225)/2, (125+125)/2) = (175,125)
		SetFaces(
			new Face(new Rectangle(100, 100, 50, 50)),
			new Face(new Rectangle(200, 100, 50, 50)));
		var cropResult = Substitute.For<Image>();
		var resizeResult = Substitute.For<Image>();
		var source = FakeSource(cropResult, resizeResult);

		await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Face });

		// window 200x200; anchor=(175,125): x=175-100=75, y=125-100=25 -> clamped to y=0
		source.Received(1).Crop(new Rectangle(75, 0, 200, 200));
	}

	#endregion

	#region Non-zero Ratio

	/// <summary>
	///     Verifies that a non-zero <see cref="AnchorOption.Ratio" /> shifts the anchor by
	///     the face-rect dimensions for <see cref="AnchorType.Face" />.
	/// </summary>
	[Fact]
	public async Task CropAsync_FaceAnchor_NonZeroRatio_AnchorOffsetByFaceSize()
	{
		// Face: rect(100,100,60,60) → center=(130,130), avgW=avgH=60
		// Ratio=(1,0): anchor = (round(130 + 1*60), round(130 + 0*60)) = (190, 130)
		SetFaces(new Face(new Rectangle(100, 100, 60, 60)));
		var cropResult = Substitute.For<Image>();
		var resizeResult = Substitute.For<Image>();
		var source = FakeSource(cropResult, resizeResult);

		await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Face, Ratio = new Vector2(1, 0) });

		// window 200x200; anchor=(190,130): x=190-100=90, y=130-100=30 -> clamped to y=0
		source.Received(1).Crop(new Rectangle(90, 0, 200, 200));
	}

	#endregion

	#region Resize aspect-ratio preservation

	/// <summary>
	///     Verifies that <see cref="Image.Resize" /> receives a size computed by
	///     <see cref="SlideFiller.Application.Images.Cropping.Utilities.GetMaxAspectSize" /> rather than the raw target
	///     size,
	///     preserving the target aspect ratio within the cropped region.
	/// </summary>
	[Fact]
	public async Task CropAsync_ImageAnchor_ResizeCalledWithAspectPreservingSize()
	{
		// Source 400×300, target 200×100 (2:1 ratio), crop result 200×200 (square)
		// GetMaxAspectSize((200,200), (200,100)): orig=1.0, ratio=2.0
		//   1.0 < 2.0 → width=200, height=round(200/2.0)=100 → (200,100)
		// Resize should be called with (200,100), not (200,200)
		var cropResult = Substitute.For<Image>();
		var resizeResult = Substitute.For<Image>();
		cropResult.Metadata.Returns(new ImageMetadata(new Size(200, 200), 3));
		cropResult.Resize(Arg.Any<Size>()).Returns(resizeResult);

		var source = Substitute.For<Image>();
		source.Metadata.Returns(new ImageMetadata(new Size(400, 300), 3));
		source.Crop(Arg.Any<Rectangle>()).Returns(cropResult);

		await _cropper.CropAsync(source, new Size(200, 100),
			new AnchorOption { Type = AnchorType.Image });

		cropResult.Received(1).Resize(new Size(200, 100));
	}

	#endregion

	#region Crop window

	/// <summary>
	///     Verifies that a large photo keeps its whole area (largest window with the target ratio)
	///     and is then resized down to the target.
	/// </summary>
	[Fact]
	public async Task CropAsync_LargeSource_WindowIsWholeImageResizedToTarget()
	{
		var cropResult = Substitute.For<Image>();
		var resizeResult = Substitute.For<Image>();
		var source = FakeSource(cropResult, resizeResult, 4000, 3000);

		var result = await _cropper.CropAsync(source, new Size(400, 300),
			new AnchorOption { Type = AnchorType.Image });

		source.Received(1).Crop(new Rectangle(0, 0, 4000, 3000));
		cropResult.Received(1).Resize(new Size(400, 300));
		result.Should().BeSameAs(resizeResult);
	}

	/// <summary>
	///     Verifies that a narrow photo keeps the target ratio, the anchor lies inside the window
	///     and a window smaller than the target is returned without enlarging it.
	/// </summary>
	[Fact]
	public async Task CropAsync_NarrowSource_WindowKeepsRatioContainsAnchorAndIsNotEnlarged()
	{
		// GetMaxAspectSize((300,1000),(400,300)): width=300, height=round(300/(4/3))=225
		// Face centre (150,800): x=150-150=0, y=round(800-112.5)=688 (to even)
		SetFaces(new Face(new Rectangle(100, 750, 100, 100)));
		var cropResult = Substitute.For<Image>();
		var resizeResult = Substitute.For<Image>();
		var source = FakeSource(cropResult, resizeResult, 300, 1000);

		var result = await _cropper.CropAsync(source, new Size(400, 300),
			new AnchorOption { Type = AnchorType.Face });

		var window = (Rectangle)source.ReceivedCalls().Single(c => c.GetMethodInfo().Name == nameof(Image.Crop))
			.GetArguments()[0]!;
		window.Size.Should().Be(new Size(300, 225));
		(window.Width / (double)window.Height).Should().BeApproximately(400 / 300d, 0.01);
		window.Contains(new Point(150, 800)).Should().BeTrue();
		new Rectangle(0, 0, 300, 1000).Contains(window).Should().BeTrue();
		cropResult.DidNotReceive().Resize(Arg.Any<Size>());
		result.Should().BeSameAs(cropResult);
	}

	#endregion

	#region Helpers

	/// <summary>
	///     Builds a mock source image whose <see cref="Image.Crop" /> returns
	///     <paramref name="cropResult" /> whose <see cref="Image.Resize" /> returns
	///     <paramref name="resizeResult" />.
	/// </summary>
	private static Image FakeSource(
		Image cropResult, Image resizeResult,
		int imgW = 300, int imgH = 200,
		int cropW = 100, int cropH = 100)
	{
		cropResult.Metadata.Returns(new ImageMetadata(new Size(cropW, cropH), 3));
		cropResult.Resize(Arg.Any<Size>()).Returns(resizeResult);

		var source = Substitute.For<Image>();
		source.Metadata.Returns(new ImageMetadata(new Size(imgW, imgH), 3));
		source.Crop(Arg.Any<Rectangle>()).Returns(cropResult);
		return source;
	}

	private void SetFaces(params Face[] faces)
	{
		_faceDetector.DetectAsync(Arg.Any<Image>())
			.Returns(
				Task.FromResult<IReadOnlyList<DetectedFace>>([.. faces.Select(face => new DetectedFace(face, 1f))]));
	}

	#endregion

	#region Trivial inputs

	/// <summary>
	///     Verifies that a zero target width returns <see langword="null" /> without calling face
	///     detection or crop.
	/// </summary>
	[Fact]
	public async Task CropAsync_ZeroTargetWidth_ReturnsNull()
	{
		var source = Substitute.For<Image>();
		source.Metadata.Returns(new ImageMetadata(new Size(300, 200), 3));

		var result = await _cropper.CropAsync(source, new Size(0, 100),
			new AnchorOption { Type = AnchorType.Image });

		result.Should().BeNull();
		await _faceDetector.DidNotReceive().DetectAsync(Arg.Any<Image>());
		source.DidNotReceive().Crop(Arg.Any<Rectangle>());
	}

	/// <summary>
	///     Verifies that a zero target height returns <see langword="null" /> without calling face
	///     detection or crop.
	/// </summary>
	[Fact]
	public async Task CropAsync_ZeroTargetHeight_ReturnsNull()
	{
		var source = Substitute.For<Image>();
		source.Metadata.Returns(new ImageMetadata(new Size(300, 200), 3));

		var result = await _cropper.CropAsync(source, new Size(100, 0),
			new AnchorOption { Type = AnchorType.Face });

		result.Should().BeNull();
		await _faceDetector.DidNotReceive().DetectAsync(Arg.Any<Image>());
	}

	#endregion

	#region AnchorType.Image

	/// <summary>
	///     Verifies that <see cref="AnchorType.Image" /> with default <c>Ratio=(0,0)</c>
	///     calls <see cref="Image.Crop" /> at image center and returns the resize result.
	/// </summary>
	[Fact]
	public async Task CropAsync_ImageAnchorDefaultRatio_CropCalledAtImageCenter()
	{
		var cropResult = Substitute.For<Image>();
		var resizeResult = Substitute.For<Image>();
		var source = FakeSource(cropResult, resizeResult);

		var result = await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Image });

		// Image 300x200 -> window 200x200, center=(150,100): x=150-100=50, y=100-100=0
		source.Received(1).Crop(new Rectangle(50, 0, 200, 200));
		result.Should().BeSameAs(resizeResult);
	}

	/// <summary>
	///     Verifies that <see cref="AnchorType.Image" /> never triggers face detection.
	/// </summary>
	[Fact]
	public async Task CropAsync_ImageAnchorOnly_FaceDetectorNotCalled()
	{
		var source = FakeSource(Substitute.For<Image>(), Substitute.For<Image>());

		await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Image });

		await _faceDetector.DidNotReceive().DetectAsync(Arg.Any<Image>());
	}

	#endregion

	#region AnchorType.Face

	/// <summary>
	///     Verifies that <see cref="AnchorType.Face" /> calls <see cref="Image.Crop" />
	///     at the face bounding-box center and returns the resize result.
	/// </summary>
	[Fact]
	public async Task CropAsync_FaceAnchor_FaceDetected_CropCalledAtFaceCenter()
	{
		// Face at (100,100) with size 50x50 → FaceCenter=(125,125)
		SetFaces(new Face(new Rectangle(100, 100, 50, 50)));
		var cropResult = Substitute.For<Image>();
		var resizeResult = Substitute.For<Image>();
		var source = FakeSource(cropResult, resizeResult);

		var result = await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Face });

		// window 200x200; anchor=(125,125): x=125-100=25, y=125-100=25 -> clamped to y=0
		source.Received(1).Crop(new Rectangle(25, 0, 200, 200));
		result.Should().BeSameAs(resizeResult);
	}

	/// <summary>
	///     Verifies that <see cref="AnchorType.Face" /> returns <see langword="null" />
	///     when no faces are detected.
	/// </summary>
	[Fact]
	public async Task CropAsync_FaceAnchor_NoFaceDetected_ReturnsNull()
	{
		SetFaces();
		var source = Substitute.For<Image>();
		source.Metadata.Returns(new ImageMetadata(new Size(300, 200), 3));

		var result = await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Face });

		result.Should().BeNull();
	}

	#endregion

	#region Missing landmarks → null

	/// <summary>
	///     Verifies that <see cref="AnchorType.Eyes" /> returns <see langword="null" /> when no
	///     detected face has eye landmarks (distinct from the no-face case).
	/// </summary>
	[Fact]
	public async Task CropAsync_EyesAnchor_FaceWithNoEyes_ReturnsNull()
	{
		SetFaces(new Face(new Rectangle(100, 100, 50, 50))); // no eye landmarks
		var source = Substitute.For<Image>();
		source.Metadata.Returns(new ImageMetadata(new Size(300, 200), 3));

		var result = await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Eyes });

		result.Should().BeNull();
	}

	/// <summary>
	///     Verifies that <see cref="AnchorType.Nose" /> returns <see langword="null" /> when no
	///     detected face has a nose landmark.
	/// </summary>
	[Fact]
	public async Task CropAsync_NoseAnchor_FaceWithNoNose_ReturnsNull()
	{
		SetFaces(new Face(new Rectangle(100, 100, 50, 50))); // no nose
		var source = Substitute.For<Image>();
		source.Metadata.Returns(new ImageMetadata(new Size(300, 200), 3));

		var result = await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Nose });

		result.Should().BeNull();
	}

	/// <summary>
	///     Verifies that <see cref="AnchorType.Mouth" /> returns <see langword="null" /> when no
	///     detected face has both mouth corner landmarks.
	/// </summary>
	[Fact]
	public async Task CropAsync_MouthAnchor_FaceWithNoMouth_ReturnsNull()
	{
		SetFaces(new Face(new Rectangle(100, 100, 50, 50))); // no mouth
		var source = Substitute.For<Image>();
		source.Metadata.Returns(new ImageMetadata(new Size(300, 200), 3));

		var result = await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Mouth });

		result.Should().BeNull();
	}

	/// <summary>
	///     Verifies that when two faces are present but only one has mouth landmarks, the anchor is
	///     based on the face that has them (partial set is still handled correctly).
	/// </summary>
	[Fact]
	public async Task CropAsync_MouthAnchor_PartialFaces_UsesOnlyFacesWithMouth()
	{
		// Face1: RightMouth=(110,140), LeftMouth=(130,140) → MouthCenter=(120,140)
		// Face2: no mouth landmarks → excluded from Centroid
		SetFaces(
			new Face(new Rectangle(100, 100, 50, 50),
				RightMouth: new Point(110, 140),
				LeftMouth: new Point(130, 140)),
			new Face(new Rectangle(200, 100, 50, 50))); // no mouth
		var cropResult = Substitute.For<Image>();
		var resizeResult = Substitute.For<Image>();
		var source = FakeSource(cropResult, resizeResult);

		await _cropper.CropAsync(source, new Size(100, 100),
			new AnchorOption { Type = AnchorType.Mouth });

		// centroid = (120,140); window 200x200: x=20, y=40 -> clamped to y=0
		source.Received(1).Crop(new Rectangle(20, 0, 200, 200));
	}

	#endregion
}