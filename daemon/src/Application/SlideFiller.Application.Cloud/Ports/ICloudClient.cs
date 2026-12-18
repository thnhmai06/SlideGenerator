/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Application.Cloud
 * File: ICloudClient.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Domain.Cloud;

namespace SlideFiller.Application.Cloud.Ports;

/// <summary>
///     Performs HTTP-based cloud resource operations: content inspection and file download.
/// </summary>
public interface ICloudClient
{
	/// <summary>
	///     Resolves <paramref name="uri" /> to a direct download URI through a three-stage pipeline
	///     and returns a <see cref="ContentInformation" /> record with the final URI, content-type, and
	///     content-length.
	///     <list type="number">
	///         <item>
	///             <b>HTTP redirect.</b> Sends HEAD (falling back to a header-only GET when the HEAD
	///             fails for any reason) and follows any redirects to get the final URI.
	///         </item>
	///         <item>
	///             <b>Cloud resolution.</b> If the final URI is recognized by a registered cloud
	///             provider module (e.g., Google Drive), delegates to that module to produce a direct
	///             download URI.  When the module returns <see langword="null" /> (e.g., empty folder,
	///             inaccessible resource), the stage-1 URI is kept unchanged.
	///         </item>
	///         <item>
	///             <b>Re-inspection.</b> Sends a second HEAD/GET to the resolved download URI so that
	///             the returned <see cref="ContentInformation" /> reflects the actual content-type of the
	///             downloadable resource rather than the sharing-page HTML.
	///         </item>
	///     </list>
	/// </summary>
	/// <param name="uri">The starting URI to inspect.</param>
	/// <param name="httpClient">
	///     HTTP client used for all requests in the pipeline.  When <see langword="null" />, a new
	///     instance is created automatically with redirect-following enabled.
	/// </param>
	/// <param name="cancellationToken">Token to cancel the operation.</param>
	/// <exception cref="HttpRequestException">
	///     The resource cannot be reached or answers with a failure, whose status the exception carries. A redirect
	///     status means the redirects were not followed to their end.
	/// </exception>
	Task<ContentInformation> InspectAsync(
		Uri uri,
		HttpClient? httpClient = null,
		CancellationToken cancellationToken = default);

	/// <summary>
	///     Streams the resource at <paramref name="uri" /> into <paramref name="savePath" /> without
	///     buffering it in memory. <paramref name="maxBytes" /> caps the body size (0 = unlimited): a
	///     response whose Content-Length exceeds it is rejected before any byte is read, and a body
	///     that grows past it while streaming is aborted. On ANY failure (HTTP error status, limit
	///     exceeded, I/O error, cancellation) the partial file is deleted and the exception
	///     propagates; the caller chooses the file name (typically a temporary one it moves into
	///     place after validating the content). <paramref name="bytesPerSecond" /> gives the limit on the speed of
	///     all downloads together; it is asked again for every part of the body, so a change applies at once
	///     (0 or <see langword="null" /> = unlimited).
	/// </summary>
	/// <exception cref="TimeoutException">The server stopped sending for longer than the client's timeout.</exception>
	Task DownloadToFileAsync(
		Uri uri,
		string savePath,
		long maxBytes,
		HttpClient? httpClient = null,
		CancellationToken cancellationToken = default,
		Func<uint>? bytesPerSecond = null);
}