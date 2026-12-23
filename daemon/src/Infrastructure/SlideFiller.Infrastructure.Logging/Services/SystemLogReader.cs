/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Logging
 * File: SystemLogReader.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using System.Text.Json.Serialization;
using SlideFiller.Application.Logging.Models;
using SlideFiller.Application.Logging.Ports;

namespace SlideFiller.Infrastructure.Logging.Services;

internal sealed class SystemLogReader : ISystemLogReader
{
	private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
	{
		Converters = { new JsonStringEnumConverter() }
	};

	public IReadOnlyList<SystemLine> ReadAll(string logPath)
	{
		if (!File.Exists(logPath)) return [];

		using var stream =
			new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		using var reader = new StreamReader(stream);
		// The part after the last line break is empty or a line that is not finished.
		return [.. reader.ReadToEnd().Split('\n')[..^1].Select(l => JsonSerializer.Deserialize<SystemLine>(l, Json)!)];
	}
}
