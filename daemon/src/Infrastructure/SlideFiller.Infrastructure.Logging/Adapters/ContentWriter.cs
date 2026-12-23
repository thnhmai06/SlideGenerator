/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Logging
 * File: ContentWriter.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;

namespace SlideFiller.Infrastructure.Logging.Adapters;

/// <summary>Writes the content of a run log line as one JSON value. The host registers it.</summary>
/// <param name="writer">Where the value goes.</param>
/// <param name="content">A <c>LogContent</c> or a <c>Problem</c>.</param>
public delegate void ContentWriter(Utf8JsonWriter writer, object content);
