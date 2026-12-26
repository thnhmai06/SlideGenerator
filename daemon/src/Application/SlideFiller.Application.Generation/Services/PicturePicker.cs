/*
 * Copyright (C) 2027 Mai Thành (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Generation
 * File: PicturePicker.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideFiller.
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
/// <param name="Skipped">The crops before it that found nothing to go by, such as a face.</param>
/// <param name="Problems">What was wrong with each source that was tried, also with the one that was used.</param>
internal sealed record PickedPicture(
	MemoryStream? Image, string? Column, RoiOption? Crop, IReadOnlyList<RoiOption> Skipped,
	IReadOnlyList<Problem> Problems)
{
	/// <summary>Whether the app itself failed on the way, which is told even when a picture was found.</summary>
	public bool AppFailed => Problems.Any(problem => problem is PictureProblem.ProcessingFailed);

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
	// All worksheets together leave half of the processor to the user.
	private static readonly SemaphoreSlim Places = new(Math.Max(1, Environment.ProcessorCount / 2));

	/// <summary>Gets the first source of a row that gives a picture.</summary>
	/// <param name="instruction">The sources and the crops.</param>
	/// <param name="row">The cells of the row.</param>
	/// <param name="size">The size of the frame the picture is cropped to.</param>
	/// <param name="onDownloading">Told before a download starts.</param>
	/// <param name="onCropping">Told before a picture is cropped.</param>
	/// <param name="log">The log of the row.</param>
	/// <param name="ct">Cancels the wait for a download.</param>
	/// <param name="onWaiting">Told when the wait for a lost network starts and ends.</param>
	public async Task<PickedPicture> PickAsync(
		ImageInstruction instruction, IReadOnlyDictionary<ColumnIdentifier, string> row, Size size,
		Action<Uri>? onDownloading, Action? onCropping, ILog log, CancellationToken ct,
		Action<bool>? onWaiting = null)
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
					var fetched = await cache.FetchAsync(url!, onDownloading, ct, onWaiting).ConfigureAwait(false);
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
			var cut = await CropAsync(path, column.Name, source!, size, instruction.Edit, log, ct).ConfigureAwait(false);
			if (cut.Problem is not null) problems.Add(cut.Problem);
			if (cut.Image is not null)
				return new PickedPicture(cut.Image, column.Name, cut.Crop, cut.Skipped, problems);
		}

		if (instruction.FallbackImagePath is not { } fallback)
			return new PickedPicture(null, null, null, [], problems);
		if (!files.FileExists(fallback))
		{
			problems.Add(new FallbackNotFound(fallback));
			return new PickedPicture(null, null, null, [], problems);
		}

		onCropping?.Invoke();
		var other = await CropAsync(fallback, null, fallback, size, instruction.Edit, log, ct).ConfigureAwait(false);
		if (other.Problem is not null) problems.Add(other.Problem);
		return new PickedPicture(other.Image, null, other.Crop, other.Skipped, problems);
	}

	// A cut picture, a problem, or both when a crop failed and a later one worked.
	private readonly record struct Cut(
		MemoryStream? Image, RoiOption? Crop, IReadOnlyList<RoiOption> Skipped, PictureProblem? Problem);

	private async Task<Cut> CropAsync(string path, string? column, string source, Size size, ImageEditInstruction edit,
		ILog log, CancellationToken ct)
	{
		await Places.WaitAsync(ct).ConfigureAwait(false);
		try
		{
			return await CutAsync(path, column, source, size, edit, log).ConfigureAwait(false);
		}
		finally
		{
			Places.Release();
		}
	}

	private async Task<Cut> CutAsync(
		string path, string? column, string source, Size size, ImageEditInstruction edit, ILog log)
	{
		try
		{
			await using var _ = files.OpenRead(path);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
			                           or NotSupportedException)
		{
			return new Cut(null, null, [], new PictureProblem.LinkUnreachable(column, source));
		}

		Image image;
		try
		{
			image = loader.Open(path);
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			Explain(log, path, ex);
			return new Cut(null, null, [], IImageLoader.IsBroken(ex)
				? new PictureProblem.ProcessingFailed(column, source)
				: new PictureProblem.NotAPicture(column, source));
		}

		using var opened = image;
		// A picture that already has the proportions of the frame has nothing to crop.
		var fits = Fits(image.Metadata.Size, size);
		var skipped = new List<RoiOption>();
		PictureProblem? failure = null;
		// One option a time: to tell which one was used, and so that one that fails does not keep the next from its turn.
		foreach (var option in edit.RoiOptions)
			try
			{
				if (fits) return new Cut(Encode(image), option, skipped, failure);

				using var cropped = await cropper.CropAsync(image, size, option).ConfigureAwait(false);
				if (cropped is not null) return new Cut(Encode(cropped), option, skipped, failure);
				skipped.Add(option);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				Explain(log, path, ex);
				// Pixels that cannot be read are the fault of the file, and no other crop can help.
				if (!IsReadable(image)) break;
				failure = new PictureProblem.ProcessingFailed(column, source);
			}

		return new Cut(null, null, skipped, failure ?? new PictureProblem.CropFailed(column, source));
	}

	private static bool IsReadable(Image image)
	{
		try
		{
			image.Encode(Stream.Null);
			return true;
		}
		catch (Exception ex)
		{
			return IImageLoader.IsBroken(ex);
		}
	}

	private static MemoryStream Encode(Image image)
	{
		var encoded = new MemoryStream();
		image.Encode(encoded);
		encoded.Position = 0;
		return encoded;
	}

	// Less than one pixel would be cut off.
	private static bool Fits(Size picture, Size frame)
	{
		return Math.Max(
			picture.Width - (picture.Height * (double)frame.Width / frame.Height),
			picture.Height - (picture.Width * (double)frame.Height / frame.Width)) < 1;
	}

	// The path of a local file is the text of a cell, and the library puts it in its messages.
	private static void Explain(ILog log, string path, Exception error)
	{
		log.Write(LogLevel.Debug, $"The picture failed: {error.Message.Replace(path, "<file>")}");
	}
}
