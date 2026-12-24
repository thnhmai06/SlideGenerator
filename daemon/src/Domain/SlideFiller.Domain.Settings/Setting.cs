/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Domain.Settings
 * File: Setting.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Numerics;
using SlideFiller.Shared;

namespace SlideFiller.Domain.Settings;

/// <summary>
///     Represents the root configuration entity containing all application settings.
/// </summary>
public sealed partial record Setting
{
	/// <summary>
	///     Gets the configuration settings related to image downloading and resource fetching.
	/// </summary>
	public NetworkSetting Network { get; init; } = new();

	/// <summary>
	///     Gets the configuration settings related to worksheet execution and parallelism.
	/// </summary>
	public PerformanceSetting Performance { get; init; } = new();

	/// <summary>
	///     Gets the configuration settings related to slide previews.
	/// </summary>
	public PreviewSetting Preview { get; init; } = new();

	/// <summary>
	///     Gets the configuration settings related to the updates of the app.
	/// </summary>
	public UpdateSetting Update { get; init; } = new();

	/// <summary>Produces the settings with a change made to them.</summary>
	/// <param name="patch">The fields to change.</param>
	/// <returns>The changed settings, or a <see cref="SettingProblem.OutOfRange" />.</returns>
	public Result<Setting> Apply(SettingPatch patch)
	{
		var refused = new List<string>();
		var proxy = patch.Network?.Proxy;
		var retry = patch.Network?.Retry;
		const string retryPath = $"{nameof(Network)}.{nameof(Network.Retry)}";

		var setting = new Setting
		{
			Network = new NetworkSetting
			{
				Proxy = new Proxy
				{
					UseProxy = proxy?.UseProxy ?? Network.Proxy.UseProxy,
					ProxyAddress = proxy?.ProxyAddress ?? Network.Proxy.ProxyAddress,
					Domain = proxy?.Domain ?? Network.Proxy.Domain,
					Username = proxy?.Username ?? Network.Proxy.Username,
					Password = proxy?.Password ?? Network.Proxy.Password
				},
				Retry = new RetrySetting
				{
					MaxRetries = Number(retry?.MaxRetries, Network.Retry.MaxRetries, 0,
						$"{retryPath}.{nameof(Network.Retry.MaxRetries)}"),
					Timeout = Number(retry?.Timeout, Network.Retry.Timeout, 1,
						$"{retryPath}.{nameof(Network.Retry.Timeout)}"),
					MaxRetryDelay = Number(retry?.MaxRetryDelay, Network.Retry.MaxRetryDelay, 0,
						$"{retryPath}.{nameof(Network.Retry.MaxRetryDelay)}")
				},
				MaxDownloadBytes = Number(patch.Network?.MaxDownloadBytes, Network.MaxDownloadBytes, 0,
					$"{nameof(Network)}.{nameof(Network.MaxDownloadBytes)}"),
				MaxBytesPerSecond = Number(patch.Network?.MaxBytesPerSecond, Network.MaxBytesPerSecond, 0,
					$"{nameof(Network)}.{nameof(Network.MaxBytesPerSecond)}")
			},
			Performance = new PerformanceSetting
			{
				MaxConcurrentWorksheets = Number(patch.Performance?.MaxConcurrentWorksheets, Performance.MaxConcurrentWorksheets, 1,
					$"{nameof(Performance)}.{nameof(Performance.MaxConcurrentWorksheets)}")
			},
			Preview = new PreviewSetting { FallbackFont = patch.Preview?.FallbackFont ?? Preview.FallbackFont },
			Update = new UpdateSetting { AutoUpdate = patch.Update?.AutoUpdate ?? Update.AutoUpdate }
		};

		return refused.Count == 0 ? setting : new SettingProblem.OutOfRange(refused);

		T Number<T>(long? given, T current, long min, string field) where T : IBinaryInteger<T>, IMinMaxValue<T>
		{
			if (given is not { } value) return current;
			if (value >= min && value <= long.CreateChecked(T.MaxValue)) return T.CreateChecked(value);
			refused.Add(field);
			return current;
		}
	}
}