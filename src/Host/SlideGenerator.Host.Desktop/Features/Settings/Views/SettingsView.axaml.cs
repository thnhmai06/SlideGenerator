/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Desktop
 * File: SettingsView.axaml.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using Avalonia.Controls;

namespace SlideGenerator.Host.Desktop.Features.Settings.Views;

/// <summary>View for <see cref="ViewModels.SettingsViewModel" /> — one scrolling page, three groups.</summary>
public sealed partial class SettingsView : UserControl
{
    /// <summary>Constructs the view and loads its XAML.</summary>
    public SettingsView()
    {
        InitializeComponent();
    }
}
