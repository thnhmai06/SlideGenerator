/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Images
 * File: YuNet.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideFiller.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using OpenCvSharp;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Domain.Images;
using SlideFiller.Domain.Images.Faces;
using Point = System.Drawing.Point;
using Size = OpenCvSharp.Size;

namespace SlideFiller.Infrastructure.Images.Adapters;

/// <summary>
///     Provides domain rules and constants for the SlideFiller Image processing.
/// </summary>
internal static class Rules
{
	/// <summary>
	///     The confidence threshold for face detection.
	/// </summary>
	public const float FaceConfidence = 0.8f;

	/// <summary>
	///     The expected input size for the face detection model.
	/// </summary>
	public static readonly System.Drawing.Size FaceInputSize = new(416, 416);
}

/// <summary>
///     Asynchronous wrapper for <see cref="FaceDetectorYN" />.
/// </summary>
internal sealed class YuNet : IFaceDetector
{
	private static readonly string ModelPath =
		Path.Combine(AppContext.BaseDirectory, "ML", "YuNet.onnx");

	private readonly FaceDetectorYN _core;
	private readonly Lock _detectLock = new();
	private readonly Size _inputSize;

	/// <summary>
	///     Initializes a new <see cref="YuNet" /> instance, loading the ONNX model from disk.
	/// </summary>
	public YuNet()
	{
		_inputSize = Rules.FaceInputSize.ToOpenCv();
		_core = FaceDetectorYN.Create(ModelPath, string.Empty, _inputSize, Rules.FaceConfidence);
	}

	public Task<IReadOnlyList<DetectedFace>> DetectAsync(Image image)
	{
		var faces = new List<DetectedFace>();
		var size = image.Metadata.Size;
		if (size.Width <= 0 || size.Height <= 0) return Task.FromResult<IReadOnlyList<DetectedFace>>(faces);

		// The model sees a small copy, so the picture is never held here at its own size.
		var scale = Math.Min(1.0f, Math.Min((float)_inputSize.Width / size.Width, (float)_inputSize.Height / size.Height));
		using var mat = FromPixels(image.ToPixels(new System.Drawing.Size(
			Math.Max(1, RoundToIntAwayFromZero(size.Width * scale)),
			Math.Max(1, RoundToIntAwayFromZero(size.Height * scale)))));
		if (mat == null || mat.Empty()) return Task.FromResult<IReadOnlyList<DetectedFace>>(faces);

		var padInfo = Pad(mat, scale, size);
		using var processedMat = padInfo.ProcessedMat;
		using var result = new Mat();

		lock (_detectLock)
		{
			_core.Detect(processedMat, result);
		}

		if (result.Empty() || result.Rows == 0 || result.Cols < 15)
			return Task.FromResult<IReadOnlyList<DetectedFace>>(faces);

		var matBorder = new Rectangle(Point.Empty, size);

		var rows = result.Rows;
		for (var i = 0; i < rows; i++)
		{
			var score = GetFloat(14);
			var rawBbox = new Rectangle(GetInt(0), GetInt(1), GetInt(2), GetInt(3));

			var mappedRect = UnmapBoundingBox(rawBbox, padInfo);
			var rect = Rectangle.Intersect(mappedRect, matBorder);

			if (rect.Width <= 0 || rect.Height <= 0) continue;

			faces.Add(new DetectedFace(new Face(
				rect,
				UnmapLandmark(GetPoint(4, 5), padInfo), // Right Eye
				UnmapLandmark(GetPoint(6, 7), padInfo), // Left Eye
				UnmapLandmark(GetPoint(8, 9), padInfo), // Nose
				UnmapLandmark(GetPoint(10, 11), padInfo), // Right Mouth
				UnmapLandmark(GetPoint(12, 13), padInfo) // Left Mouth
			), score));
			continue;

			float GetFloat(int col)
			{
				return result.At<float>(i, col);
			}

			int GetInt(int col)
			{
				return RoundToIntAwayFromZero(GetFloat(col));
			}

			Point GetPoint(int colX, int colY)
			{
				return new Point(GetInt(colX), GetInt(colY));
			}
		}

		return Task.FromResult<IReadOnlyList<DetectedFace>>(faces);
	}

	public void Dispose()
	{
		_core.Dispose();
	}

	/// <summary>Builds a BGR matrix from raw pixels.</summary>
	private static Mat? FromPixels(ImagePixels pixels)
	{
		var (width, height, bands) = (pixels.Metadata.Size.Width, pixels.Metadata.Size.Height, pixels.Metadata.Bands);
		if (bands is not (1 or 3 or 4)) return null;
		var type = bands switch { 1 => MatType.CV_8UC1, 4 => MatType.CV_8UC4, _ => MatType.CV_8UC3 };
		if (width <= 0 || height <= 0 || pixels.Data.Length < (long)width * height * bands) return null;
		using var raw = Mat.FromPixelData(height, width, type, pixels.ToArray());
		var bgr = new Mat();
		var code = bands switch
		{
			1 => ColorConversionCodes.GRAY2BGR,
			4 => ColorConversionCodes.RGBA2BGR,
			_ => ColorConversionCodes.RGB2BGR
		};
		Cv2.CvtColor(raw, bgr, code);
		return bgr;
	}

	private PaddingInfo Pad(Mat mat, float scale, System.Drawing.Size originalSize)
	{
		var padLeft = (_inputSize.Width - mat.Width) / 2;
		var padTop = (_inputSize.Height - mat.Height) / 2;

		var processedMat = new Mat(_inputSize, mat.Type(), Scalar.Black);
		var roi = new Rect(padLeft, padTop, mat.Width, mat.Height);

		using var subMat = processedMat[roi];
		mat.CopyTo(subMat);

		return new PaddingInfo
		{
			ProcessedMat = processedMat,
			Scale = scale,
			PadLeft = padLeft,
			PadTop = padTop,
			OriginalSize = originalSize
		};
	}

	private static Rectangle UnmapBoundingBox(Rectangle rect, PaddingInfo info)
	{
		var x = Math.Max(0, Unmap(rect.X, info.PadLeft));
		var y = Math.Max(0, Unmap(rect.Y, info.PadTop));

		return new Rectangle(x, y, UnmapLen(rect.Width), UnmapLen(rect.Height));

		int Unmap(int val, int pad)
		{
			return RoundToIntAwayFromZero((val - pad) / info.Scale);
		}

		int UnmapLen(int val)
		{
			return RoundToIntAwayFromZero(val / info.Scale);
		}
	}

	private static Point? UnmapLandmark(Point point, PaddingInfo info)
	{
		var x = RoundToIntAwayFromZero((point.X - info.PadLeft) / info.Scale);
		var y = RoundToIntAwayFromZero((point.Y - info.PadTop) / info.Scale);

		if (x >= 0 && x < info.OriginalSize.Width && y >= 0 && y < info.OriginalSize.Height)
			return new Point(x, y);

		return null;
	}

	private static int RoundToIntAwayFromZero(float value)
	{
		return (int)Math.Round(value, MidpointRounding.AwayFromZero);
	}

	private sealed record PaddingInfo
	{
		public required Mat ProcessedMat { get; init; }
		public required float Scale { get; init; }
		public required int PadLeft { get; init; }
		public required int PadTop { get; init; }
		public required System.Drawing.Size OriginalSize { get; init; }
	}
}