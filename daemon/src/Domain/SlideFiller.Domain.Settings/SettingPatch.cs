/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Settings
 * File: SettingPatch.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Domain.Settings;

/// <summary>A change to the settings: a field that is <see langword="null" /> keeps its value.</summary>
public sealed record SettingPatch
{
	/// <summary>The network fields to change.</summary>
	public NetworkPatch? Network { get; init; }

	/// <summary>The performance fields to change.</summary>
	public PerformancePatch? Performance { get; init; }

	/// <summary>The preview fields to change.</summary>
	public PreviewPatch? Preview { get; init; }

	/// <summary>The update fields to change.</summary>
	public UpdatePatch? Update { get; init; }

	/// <summary>A change to <see cref="Setting.NetworkSetting" />.</summary>
	public sealed record NetworkPatch
	{
		/// <summary>The proxy fields to change.</summary>
		public ProxyPatch? Proxy { get; init; }

		/// <summary>The retry fields to change.</summary>
		public RetryPatch? Retry { get; init; }

		/// <summary>See <see cref="Setting.NetworkSetting.MaxDownloadBytes" />.</summary>
		public long? MaxDownloadBytes { get; init; }

		/// <summary>See <see cref="Setting.NetworkSetting.MaxBytesPerSecond" />.</summary>
		public long? MaxBytesPerSecond { get; init; }
	}

	/// <summary>A change to <see cref="Setting.Proxy" />.</summary>
	public sealed record ProxyPatch
	{
		/// <summary>See <see cref="Setting.Proxy.UseProxy" />.</summary>
		public bool? UseProxy { get; init; }

		/// <summary>See <see cref="Setting.Proxy.ProxyAddress" />.</summary>
		public string? ProxyAddress { get; init; }

		/// <summary>See <see cref="Setting.Proxy.Domain" />.</summary>
		public string? Domain { get; init; }

		/// <summary>See <see cref="Setting.Proxy.Username" />.</summary>
		public string? Username { get; init; }

		/// <summary>See <see cref="Setting.Proxy.Password" />.</summary>
		public string? Password { get; init; }
	}

	/// <summary>A change to <see cref="Setting.RetrySetting" />.</summary>
	public sealed record RetryPatch
	{
		/// <summary>See <see cref="Setting.RetrySetting.MaxRetries" />.</summary>
		public long? MaxRetries { get; init; }

		/// <summary>See <see cref="Setting.RetrySetting.Timeout" />.</summary>
		public long? Timeout { get; init; }

		/// <summary>See <see cref="Setting.RetrySetting.MaxRetryDelay" />.</summary>
		public long? MaxRetryDelay { get; init; }
	}

	/// <summary>A change to <see cref="Setting.PerformanceSetting" />.</summary>
	public sealed record PerformancePatch
	{
		/// <summary>See <see cref="Setting.PerformanceSetting.MaxConcurrentWorksheets" />.</summary>
		public long? MaxConcurrentWorksheets { get; init; }
	}

	/// <summary>A change to <see cref="Setting.PreviewSetting" />.</summary>
	public sealed record PreviewPatch
	{
		/// <summary>See <see cref="Setting.PreviewSetting.FallbackFont" />.</summary>
		public string? FallbackFont { get; init; }
	}

	/// <summary>A change to <see cref="Setting.UpdateSetting" />.</summary>
	public sealed record UpdatePatch
	{
		/// <summary>See <see cref="Setting.UpdateSetting.AutoUpdate" />.</summary>
		public bool? AutoUpdate { get; init; }
	}
}
