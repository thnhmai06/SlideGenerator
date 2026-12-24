/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: PicturePicker.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Drawing;
using Microsoft.Extensions.Logging;
using SlideFiller.Application.Generation.Logic;
using SlideFiller.Application.Images.Ports;
using SlideFiller.Application.Images.Services;
using SlideFiller.Application.Logging.Ports;
using SlideFiller.Application.Storage.Ports;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Domain.Generation.Recipes;
using SlideFiller.Domain.Images.Cropping;
using SlideFiller.Shared;
using Image = SlideFiller.Domain.Images.Image;

namespace SlideFiller.Application.Generation.Services;

/// <summary>The picture one image instruction gives for one row.</summary>
/// <param name="Image">The cropped picture as PNG, or <see langword="null" /> when the template keeps its own.</param>
/// <param name="Column">The column the picture came from, or <see langword="null" /> without one.</param>
/// <param name="Crop">The crop that was used, or <see langword="null" /> without a picture.</param>
/// <param name="Problems">Why each source that was tried gave no picture.</param>
internal sealed record PickedPicture(
	MemoryStream? Image, string? Column, RoiOption? Crop, IReadOnlyList<Problem> Problems)
{
	/// <summary>Whether the picture is the fallback one.</summary>
	public bool IsFallback => Image is not null && Column is null;
}

/// <summary>Picks a picture: the columns in order, then the fallback.</summary>
internal sealed class PicturePicker(
	IFileStore files,
	IImageLoader loader,
	ICropper cropper,
	ImageCache cache,
	bool allowLocalPaths)
{
	/// <summary>Gets the first source of a row that gives a picture.</summary>
	/// <param name="instruction">The sources and the crops.</param>
	/// <param name="row">The cells of the row.</param>
	/// <param name="size">The size of the frame the picture is cropped to.</param>
	/// <param name="onDownloading">Told before a download starts.</param>
	/// <param name="ct">Cancels the wait for a download.</param>
	public async Task<PickedPicture> PickAsync(
		ImageInstruction instruction, IReadOnlyDictionary<ColumnIdentifier, string> row, Size size,
		Action<Uri>? onDownloading, Action? onCropping, ILog log, CancellationToken ct)
	{
		var problems = new List<Problem>();
		foreach (var column in instruction.Columns)
		{
			var source = row.GetValueOrDefault(column)?.Trim();
			string path;
			switch (ImageSourcePolicy.Classify(source, allowLocalPaths, out var url))
			{
				case ImageSourceKind.LocalFile:
					path = source!;
					break;

				case ImageSourceKind.Url:
					var fetched = await cache.FetchAsync(url!, onDownloading, ct).ConfigureAwait(false);
					if (!fetched.TryGet(out var file, out var failure))
					{
						problems.Add(failure is PictureProblem picture
							? picture with { Column = column.Name, Source = source! }
							: failure);
						continue;
					}

					path = file;
					break;

				case ImageSourceKind.NotAPicture:
					problems.Add(new PictureProblem.NotAPicture(column.Name, source!));
					continue;

				case ImageSourceKind.PathNotFull:
					problems.Add(new PictureProblem.PathNotFull(column.Name, source!));
					continue;

				default:
					continue;
			}

			onCropping?.Invoke();
			var (image, crop, problem) = await CropAsync(path, column.Name, source!, size, instruction.Edit, log)
				.ConfigureAwait(false);
			if (image is not null) return new PickedPicture(image, column.Name, crop, problems);
			problems.Add(problem!);
		}

		if (instruction.FallbackImagePath is not { } fallback) return new PickedPicture(null, null, null, problems);
		if (!files.FileExists(fallback))
		{
			problems.Add(new FallbackNotFound(fallback));
			return new PickedPicture(null, null, null, problems);
		}

		onCropping?.Invoke();
		var (other, used, broken) = await CropAsync(fallback, null, fallback, size, instruction.Edit, log)
			.ConfigureAwait(false);
		if (broken is not null) problems.Add(broken);
		return new PickedPicture(other, null, used, problems);
	}

	// Either the picture and its crop, or the problem.
	private async Task<(MemoryStream? Image, RoiOption? Crop, PictureProblem? Problem)> CropAsync(
		string path, string? column, string source, Size size, ImageEditInstruction edit, ILog log)
	{
		try
		{
			await using var _ = files.OpenRead(path);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
			                           or NotSupportedException)
		{
			return (null, null, new PictureProblem.LinkUnreachable(column, source));
		}

		Image image;
		try
		{
			image = loader.Open(path);
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			Explain(log, path, ex);
			return (null, null, new PictureProblem.NotAPicture(column, source));
		}

		using var opened = image;
		try
		{
			// A picture that already has the proportions of the frame has nothing to crop.
			if (edit.RoiOptions is [var only, ..] && Fits(image.Metadata.Size, size) && image.CanCopy())
			{
				var original = new MemoryStream();
				await using (var file = files.OpenRead(path))
				{
					await file.CopyToAsync(original).ConfigureAwait(false);
				}

				original.Position = 0;
				return (original, only, null);
			}

			// One option a time, to tell which one was used.
			foreach (var option in edit.RoiOptions)
			{
				using var cropped = await cropper.CropAsync(image, size, option).ConfigureAwait(false);
				if (cropped is null) continue;
				var encoded = new MemoryStream();
				cropped.Encode(encoded);
				encoded.Position = 0;
				return (encoded, option, null);
			}
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			Explain(log, path, ex);
		}

		return (null, null, new PictureProblem.CropFailed(column, source));
	}

	// Less than one pixel would be cut off.
	private static bool Fits(Size picture, Size frame)
	{
		return Math.Max(
			picture.Width - picture.Height * (double)frame.Width / frame.Height,
			picture.Height - picture.Width * (double)frame.Height / frame.Width) < 1;
	}

	// The path of a local file is the text of a cell, and the library puts it in its messages.
	private static void Explain(ILog log, string path, Exception error)
	{
		log.Write(LogLevel.Debug, $"The picture failed: {error.Message.Replace(path, "<file>")}");
	}
}
