/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Desktop
 * File: TextBindingsViewModel.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SlideGenerator.Host.Desktop.Features.RecipeEditor.Models;

using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Recipes;

namespace SlideGenerator.Host.Desktop.Features.RecipeEditor.ViewModels;

/// <summary>
///     Owns one mapping's placeholder-to-column bindings (plan §5.2 "CHỮ" list) and the count summary shown in
///     Guided step ④ and the Advanced warning strip. Each placeholder gets exactly one column here — the
///     multi-column fallback chain <c>TextInstruction.Columns</c> actually supports is an inspector-only
///     "advanced" feature (plan: "chuỗi fallback là advanced, mở trong inspector"), out of scope for this list.
/// </summary>
public sealed partial class TextBindingsViewModel : ObservableObject
{
    private HashSet<string> _touched = [];

    /// <summary>Raised when a row's column is set by the user (not by <see cref="Load" />) — the coordinator
    ///     marks the recipe dirty on this.</summary>
    public event Action? Changed;

    /// <summary>Gets the current placeholder rows.</summary>
    public ObservableCollection<TextBindingRowViewModel> Rows { get; } = [];

    /// <summary>Gets the count of each <see cref="BindingDisplayState" /> across <see cref="Rows" />.</summary>
    public (int Assigned, int Suggested, int NeedsSelection, int Unassigned) Summary =>
        BindingDisplayResolver.Summarize(Rows.Select(r => r.Binding).ToList());

    /// <summary>Loads one row per placeholder, deriving its <see cref="BindingDisplay" /> from any existing
    ///     <see cref="TextInstruction" /> and, failing that, an auto-bind suggestion against <paramref name="allColumns" />.
    ///     <paramref name="touched" />, when given, is the caller-owned touched set to read/mutate — pass the
    ///     same set back in across mapping switches so a confirmed Normalized binding doesn't revert to
    ///     Suggested; omit it for a fresh, this-load-only set.</summary>
    public void Load(IReadOnlyList<string> placeholders, IReadOnlyList<TextInstruction> textInstructions,
        IReadOnlyList<string> allColumns, HashSet<string>? touched = null)
    {
        _touched = touched ?? [];
        Rows.Clear();
        foreach (var placeholder in placeholders)
        {
            var instruction = textInstructions.FirstOrDefault(i => i.Placeholders.Contains(placeholder));
            var existingColumn = instruction?.Columns.Select(c => c.ColumnName).FirstOrDefault();
            var binding = BindingDisplayResolver.Resolve(placeholder, existingColumn, allColumns, _touched.Contains(placeholder));
            Rows.Add(new TextBindingRowViewModel(placeholder, binding, allColumns));
        }

        OnPropertyChanged(nameof(Summary));
    }

    /// <summary>Sets (or overrides) a row's column, marking it touched so a Suggested state never reappears for it.</summary>
    public void SetColumn(TextBindingRowViewModel row, string column)
    {
        _touched.Add(row.Placeholder);
        row.Binding = new BindingDisplay(row.Placeholder, BindingDisplayState.Assigned, column, []);
        OnPropertyChanged(nameof(Summary));
        Changed?.Invoke();
    }

    /// <summary>Projects every row with a column into the flat <see cref="TextInstruction" /> list a <c>Mapping</c> needs.</summary>
    public IReadOnlyList<TextInstruction> ToTextInstructions()
    {
        return Rows
            .Where(r => r.Binding.Column is not null)
            .Select(r => new TextInstruction(new HashSet<string> { r.Placeholder }, [new ColumnIdentifier(r.Binding.Column!)]))
            .ToList();
    }
}
