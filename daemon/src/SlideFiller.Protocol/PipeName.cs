/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Protocol
 * File: PipeName.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Shared;

namespace SlideFiller.Protocol;

/// <summary>The name of the pipe the daemon listens on.</summary>
public static class PipeName
{
	/// <summary>
	///     <c>SlideFiller-{hash}</c>. On Unix every user shares the socket directory, so the name must differ per
	///     user. The hash keeps two different user names apart whatever characters they hold, and keeps the name short
	///     enough for the socket path limit.
	/// </summary>
	public static string Current => For(Environment.UserName);

	/// <summary>
	///     Builds the pipe name of <paramref name="userName" />: the first 16 hexadecimal characters of the SHA-256 of
	///     its UTF-8 bytes, in lowercase.
	/// </summary>
	/// <param name="userName">The operating system user name.</param>
	public static string For(string userName)
	{
		return $"SlideFiller-{userName.HashText(16)}";
	}
}