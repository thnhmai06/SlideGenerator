/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Documents
 * File: IPresentationStore.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Documents.Presentations;
using SlideFiller.Shared;

namespace SlideFiller.Application.Documents.Ports;

/// <summary>Saves a growing presentation again and again, so that what is new costs and what is there stays.</summary>
public interface IPresentationStore
{
	/// <summary>
	///     Undoes a save the process died in: the presentation is again what the save before left, and gone when there
	///     was none. Does nothing without such a save, when the presentation is whole, and while its folder is not there.
	/// </summary>
	/// <param name="paths">The files of the presentation.</param>
	/// <returns>Whether nothing is left to undo; until then the working folder has to stay.</returns>
	/// <exception cref="IOException">The file cannot be reached; asking again goes on.</exception>
	/// <exception cref="UnauthorizedAccessException">The file cannot be written to.</exception>
	bool Recover(PresentationPaths paths);

	/// <summary>
	///     Keeps a presentation to this process until the result is disposed, after <see cref="Recover" />. The file does
	///     not have to exist.
	/// </summary>
	/// <param name="paths">The files of the presentation.</param>
	/// <exception cref="IOException">Another program has the file open.</exception>
	/// <exception cref="UnauthorizedAccessException">The file cannot be written to.</exception>
	IPresentationFile Open(PresentationPaths paths);
}

/// <summary>
///     The file of a presentation, held against other programs. Disposing undoes a save that failed; after one, only
///     opening the file again goes on.
/// </summary>
public interface IPresentationFile : IDisposable
{
	/// <summary>Gets whether there is a file with anything in it.</summary>
	bool Exists { get; }

	/// <summary>Reads the presentation without its saved pictures, which stay where they are when it is saved.</summary>
	/// <returns>The presentation, or a <see cref="TemplateProblem" /> about the file when it cannot be read.</returns>
	Result<Presentation> Read();

	/// <summary>Empties the file, or creates it with its folder, for a first save. An older file is lost.</summary>
	/// <exception cref="IOException">The file cannot be created.</exception>
	/// <exception cref="UnauthorizedAccessException">The file cannot be created.</exception>
	void Replace();

	/// <summary>
	///     Adds what is new in the presentation, with the pictures it names, and deletes those pictures from their folder
	///     once they are durable.
	/// </summary>
	/// <param name="presentation">What <see cref="Read" /> gave, or any other one after <see cref="Replace" />.</param>
	/// <exception cref="IOException">The file cannot be written.</exception>
	/// <exception cref="InvalidDataException">A picture is not what its name, the SHA-256 of its bytes, says.</exception>
	void Save(Presentation presentation);
}

/// <summary>The files of a presentation that is being made.</summary>
/// <param name="Presentation">The presentation.</param>
/// <param name="Folder">The folder with the pictures that wait for a save, and with what undoes one.</param>
public sealed record PresentationPaths(string Presentation, string Folder);
