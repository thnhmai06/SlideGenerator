/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Infrastructure.Cloud
 * File: CloudClient.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.Immutable;
using Microsoft.Extensions.Logging;

using SlideGenerator.Application.Cloud;
using SlideGenerator.Infrastructure.Cloud.Resolvers;

namespace SlideGenerator.Infrastructure.Cloud;

/// <summary>
///     HTTP client facade that follows redirects, resolves cloud provider sharing links,
///     inspects resource metadata, and downloads files.
///     All methods accept an optional <see cref="HttpClient" />; a new auto-redirect instance is
///     created automatically when <see langword="null" /> is supplied.
/// </summary>
internal sealed class CloudClient(ILogger<CloudClient>? logger = null) : ICloudClient
{
    private readonly ImmutableArray<CloudResolver> _resolvers = [new GoogleDriveResolver()];

    /// <inheritdoc />
    /// <remarks>
    ///     Execution flow:
    ///     <list type="number">
    ///         <item>
    ///             Sends a HEAD request (falling back to a header-only GET when the HEAD fails for any
    ///             reason) and follows any redirects to get the final URI, content-type, and
    ///             content-length.
    ///         </item>
    ///         <item>
    ///             Checks whether the final URI is handled by a registered cloud provider module
    ///             (e.g., Google Drive).  If no module matches, returns the <see cref="ContentInfo" />
    ///             from the first request unchanged.
    ///         </item>
    ///         <item>
    ///             When a module matches, delegates to it to produce a direct download URI.
    ///             If the module returns <see langword="null" /> (e.g., empty folder, inaccessible
    ///             resource), the original final URI is returned unchanged.
    ///         </item>
    ///         <item>
    ///             Re-inspects the resolved download URI so that the returned
    ///             <see cref="ContentInfo" /> reflects the actual content-type and content-length of
    ///             the downloadable resource (not the sharing-page HTML).
    ///         </item>
    ///     </list>
    ///     Returns <see langword="null" /> only when the initial HTTP request fails entirely
    ///     (network error, timeout, DNS failure).
    /// </remarks>
    public async Task<ContentInfo?> InspectAsync(
        Uri uri,
        HttpClient? httpClient = null,
        CancellationToken cancellationToken = default)
    {
        var ownsClient = httpClient is null;
        httpClient ??= DefaultClient();
        try
        {
            logger?.LogDebug("HTTP inspect start | Uri: {Uri}", uri);

            // First Collect
            var info = await CollectContentInfo(uri, httpClient, cancellationToken).ConfigureAwait(false);
            if (info is null)
            {
                logger?.LogWarning("HTTP inspect failed, skipped | Uri: {Uri}", uri);
                return null;
            }

            // Resolve
            var finalUri = info.Uri;
            var resolver = FindResolver(finalUri);
            if (resolver is null)
            {
                logger?.LogDebug("No cloud provider matched, return direct URI | Uri: {Uri}", finalUri);
                return info;
            }

            logger?.LogDebug("Cloud provider matched | Uri: {Uri}", finalUri);

            Uri? resolvedUri;
            try
            {
                resolvedUri = await resolver.ResolveAsync(finalUri, httpClient, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Cloud module resolve failed, returning final URI | Uri: {Uri}", finalUri);
                return info;
            }

            if (resolvedUri is null)
            {
                logger?.LogDebug("Cloud module returned null, return final URI | Uri: {Uri}", finalUri);
                return info;
            }

            // Second Collect
            logger?.LogDebug("Cloud resolve completed, re-inspecting | ResolvedUri: {ResolvedUri}", resolvedUri);
            return await CollectContentInfo(resolvedUri, httpClient, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (ownsClient) httpClient.Dispose();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    ///     The body is copied from the network stream to the file with a fixed-size buffer, so memory
    ///     usage does not grow with the resource size. The caller is responsible for ensuring the
    ///     directory exists.
    /// </remarks>
    public async Task DownloadToFileAsync(
        Uri uri,
        string savePath,
        long maxBytes,
        HttpClient? httpClient = null,
        CancellationToken cancellationToken = default)
    {
        savePath = Path.GetFullPath(savePath);
        var ownsClient = httpClient is null;
        httpClient ??= DefaultClient();
        try
        {
            logger?.LogDebug("Download start (streamed) | Uri: {Uri}, Path: {Path}", uri, savePath);

            using var response = await httpClient
                .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            if (maxBytes > 0 && response.Content.Headers.ContentLength > maxBytes)
            {
                throw new InvalidDataException($"Download exceeds the {maxBytes} byte limit: {uri}");
            }

            try
            {
                await using var source = await response.Content
                    .ReadAsStreamAsync(cancellationToken)
                    .ConfigureAwait(false);
                await using var target = new FileStream(savePath, FileMode.Create, FileAccess.Write, FileShare.None);

                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (maxBytes > 0 && total > maxBytes)
                    {
                        throw new InvalidDataException($"Download exceeds the {maxBytes} byte limit: {uri}");
                    }

                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }
            }
            catch
            {
                TryDelete(savePath);
                throw;
            }

            logger?.LogDebug("Download completed (streamed) | Uri: {Uri}, Path: {Path}", uri, savePath);
        }
        finally
        {
            if (ownsClient) httpClient.Dispose();
        }
    }

    #region Private helpers

    /// <summary>
    ///     Sends a HEAD request to <paramref name="uri" />, falling back to a header-only GET when the
    ///     HEAD fails for any reason, and returns a <see cref="ContentInfo" /> with the final URI,
    ///     content-type, and content-length. Returns <see langword="null" /> when no request succeeds.
    /// </summary>
    private static async Task<ContentInfo?> CollectContentInfo(
        Uri uri,
        HttpClient httpClient,
        CancellationToken cancellationToken)
    {
        // Many servers reject HEAD (403/404/405/501) or drop the connection, so any failed HEAD falls back to a GET
        // that reads only the response headers.
        var response = await TrySendAsync(httpClient, HttpMethod.Head, uri, cancellationToken).ConfigureAwait(false);
        if (response is null || !response.IsSuccessStatusCode)
        {
            response?.Dispose();
            response = await TrySendAsync(httpClient, HttpMethod.Get, uri, cancellationToken).ConfigureAwait(false);
        }

        if (response is null) return null;

        using (response)
        {
            if (!response.IsSuccessStatusCode) return null;

            var finalUri = response.RequestMessage?.RequestUri ?? uri;
            var mimeType = response.Content.Headers.ContentType?.MediaType;
            var rawLength = response.Content.Headers.ContentLength;
            var length = rawLength is > 0 ? (uint)rawLength.Value : (uint?)null;
            return new ContentInfo(finalUri, mimeType, length);
        }
    }

    /// <summary>
    ///     Sends a single request reading only the response headers. Returns <see langword="null" />
    ///     for any transport failure; a cancellation requested through
    ///     <paramref name="cancellationToken" /> is rethrown instead of being swallowed.
    /// </summary>
    private static async Task<HttpResponseMessage?> TrySendAsync(
        HttpClient httpClient,
        HttpMethod method,
        Uri uri,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, uri);
        try
        {
            return await httpClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Includes HttpClient timeouts, which surface as TaskCanceledException while the token is not cancelled.
            return null;
        }
    }

    /// <summary>
    ///     Deletes <paramref name="path" /> on a best-effort basis, ignoring missing-file and access
    ///     errors so that the original failure keeps propagating.
    /// </summary>
    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Best effort: the original exception is more useful to the caller.
        }
        catch (UnauthorizedAccessException)
        {
            // Best effort: the original exception is more useful to the caller.
        }
    }

    /// <summary>
    ///     Returns the first registered module that can handle <paramref name="uri" />,
    ///     or <see langword="null" /> when none matches.
    /// </summary>
    private CloudResolver? FindResolver(Uri uri)
    {
        return _resolvers.FirstOrDefault(module => module.IsResolvable(uri));
    }

    /// <summary>Creates a new <see cref="HttpClient" /> with auto-redirect enabled (the default).</summary>
    private static HttpClient DefaultClient()
    {
        return new HttpClient(new HttpClientHandler { AllowAutoRedirect = true });
    }

    #endregion
}
