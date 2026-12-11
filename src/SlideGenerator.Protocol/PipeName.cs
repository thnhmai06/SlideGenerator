/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Protocol
 * File: PipeName.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text;

namespace SlideGenerator.Protocol;

/// <summary>The name of the pipe the daemon listens on.</summary>
public static class PipeName
{
	/// <summary>
	///     <c>SlideGenerator-{user}</c>. On Unix every user shares the socket directory, so the name must differ per
	///     user; characters outside <c>[A-Za-z0-9_-]</c> in the user name become <c>_</c>.
	/// </summary>
	public static string Current => For(Environment.UserName);

	/// <summary>Builds the pipe name of <paramref name="userName" />.</summary>
	/// <param name="userName">The operating system user name.</param>
	public static string For(string userName)
	{
		var clean = new StringBuilder(userName.Length);
		foreach (var c in userName)
			clean.Append(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-' ? c : '_');
		return $"SlideGenerator-{clean}";
	}
}
