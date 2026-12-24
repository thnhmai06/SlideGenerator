/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Documents
 * File: IPictureJoiner.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Application.Documents.Ports;

/// <summary>
///     Joins the pictures that a presentation only refers to into a copy of it, batch by batch, so that neither memory
///     nor disk ever holds all of them twice.
/// </summary>
public interface IPictureJoiner
{
	/// <summary>
	///     Begins a join, or goes on with one that was paused or that the process died in. The first call writes the
	///     presentation without its pictures.
	/// </summary>
	/// <param name="paths">The files of the join.</param>
	/// <returns>
	///     The join, or <see langword="null" /> when it cannot go on and the slides have to be made again: a picture is
	///     nowhere, or the target or the presentation changed after pictures moved into the target.
	/// </returns>
	/// <exception cref="IOException">A file cannot be read or written; what was durable stays.</exception>
	IPictureJoin? Open(PictureJoinPaths paths);

	/// <summary>
	///     Undoes a join that was begun: the pictures that moved into the target are files again and the target is
	///     deleted, so that slides can be added to the presentation.
	/// </summary>
	/// <param name="paths">The files of the join.</param>
	/// <returns><see langword="false" /> in the cases in which <see cref="Open" /> gives <see langword="null" />.</returns>
	/// <exception cref="IOException">A file cannot be read or written; asking again goes on.</exception>
	bool TakeBack(PictureJoinPaths paths);
}

/// <summary>
///     A join under way. It holds no file open between two calls. After a call that threw, only a new
///     <see cref="IPictureJoiner.Open" /> goes on.
/// </summary>
public interface IPictureJoin
{
	/// <summary>Appends the next pictures to the target. They are not safe until <see cref="MakeDurable" />.</summary>
	/// <returns><see langword="false" /> when no picture was left to append.</returns>
	/// <exception cref="InvalidDataException">
	///     A picture is not what its name, the SHA-256 of its bytes, says. It is deleted, so opening again gives
	///     <see langword="null" />.
	/// </exception>
	bool AddChunk();

	/// <summary>
	///     Forces what was appended to the disk, reads it back and only then deletes those pictures. Does nothing when
	///     nothing was appended.
	/// </summary>
	/// <exception cref="InvalidDataException">What was read back is not what was written.</exception>
	void MakeDurable();
}

/// <summary>The files of a join.</summary>
/// <param name="Presentation">The presentation that refers to its pictures.</param>
/// <param name="Pictures">The folder with the pictures it refers to.</param>
/// <param name="Target">The file the whole presentation is written to.</param>
/// <param name="ZipDirectory">Where the join saves the zip directory it needs to go on, in the working folder.</param>
public sealed record PictureJoinPaths(string Presentation, string Pictures, string Target, string ZipDirectory);
