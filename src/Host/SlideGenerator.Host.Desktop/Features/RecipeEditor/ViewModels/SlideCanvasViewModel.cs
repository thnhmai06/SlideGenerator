/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Desktop
 * File: SlideCanvasViewModel.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideGenerator.Application.Recipes.Models;
using System.Collections.ObjectModel;
using System.Drawing;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Documents.Workbooks;
using SlideGenerator.Domain.Recipes;
using SlideGenerator.Host.Desktop.Features.RecipeEditor.Models;
using Size = Avalonia.Size;

namespace SlideGenerator.Host.Desktop.Features.RecipeEditor.ViewModels;

/// <summary>
///     Owns one slide's preview image and its image-shape overlays (P4.2). <see cref="Load" /> is pure
///     transform over already-fetched <see cref="SlideSummary" />/<see cref="ImageInstruction" /> data — no
///     I/O here, that belongs to <c>ISummaryCache</c> upstream. <see cref="CanvasSize" /> is pushed in by the
///     hosting view (its actual rendered size, since Avalonia doesn't expose that as a bindable source) and
///     drives <see cref="SlideCanvasGeometry.ScaleBounds" /> for every overlay whenever either it or the slide
///     changes.
/// </summary>
public sealed partial class SlideCanvasViewModel : ObservableObject
{
	[ObservableProperty] private Size _canvasSize;

	[ObservableProperty] private Bitmap? _preview;
	[ObservableProperty] private ShapeOverlayViewModel? _selectedOverlay;
	[ObservableProperty] private SizeF _slideSize;
	private readonly IPresentationService? _presentationService;
	private CancellationTokenSource? _previewCts;
	private HashSet<string> _touched = [];

	/// <summary>Constructs the ViewModel; without a <paramref name="presentationService" /> no preview is shown.</summary>
	public SlideCanvasViewModel(IPresentationService? presentationService = null)
	{
		_presentationService = presentationService;
	}

	/// <summary>Gets the image-shape overlays for the currently loaded slide.</summary>
	public ObservableCollection<ShapeOverlayViewModel> Overlays { get; } = [];

	/// <summary>
	///     Gets the count of each <see cref="BindingDisplayState" /> across <see cref="Overlays" /> — the
	///     image-shape half of the Advanced warning strip's summary (text half: <see cref="TextBindingsViewModel.Summary" />).
	/// </summary>
	public (int Assigned, int Suggested, int NeedsSelection, int Unassigned) Summary =>
		BindingDisplayResolver.Summarize(Overlays.Select(o => o.Binding).ToList());

	/// <summary>
	///     Raised when an overlay's column is set via <see cref="SetOverlayColumn" /> (not by <see cref="Load" />)
	///     — the coordinator marks the recipe dirty on this.
	/// </summary>
	public event Action? Changed;

	/// <summary>
	///     Loads a slide's preview and shape overlays. Each shape's state comes from
	///     <see cref="BindingDisplayResolver" />: a real binding in <paramref name="imageInstructions" /> wins
	///     as Assigned; otherwise <paramref name="availableColumns" /> (every column visible to this mapping's
	///     worksheet sources) feeds the same auto-bind suggestion used for text placeholders.
	///     <paramref name="touchedShapeNames" />, when given, is the caller-owned touched set to read/mutate —
	///     pass the same set back in across mapping switches so a confirmed Normalized binding doesn't revert to
	///     Suggested; omit it for a fresh, this-load-only set.
	/// </summary>
	public void Load(SlideSummary slide, IReadOnlyList<ImageInstruction> imageInstructions,
		IReadOnlyList<string> availableColumns, HashSet<string>? touchedShapeNames = null)
	{
		_touched = touchedShapeNames ?? [];
		_previewCts?.Cancel();
		Preview?.Dispose();
		Preview = null;
		SlideSize = slide.Size;

		Overlays.Clear();
		foreach (var shape in slide.ImageShapes)
		{
			var instruction = imageInstructions.FirstOrDefault(i => i.Shapes.Contains(shape.Shape));
			var existingColumn = instruction?.Columns.Select(c => c.Name).FirstOrDefault();
			var touched = _touched.Contains(shape.Shape.Name);
			var binding =
				BindingDisplayResolver.Resolve(shape.Shape.Name, existingColumn, availableColumns, touched);
			var editInstruction = instruction?.Edit ?? new ImageEditInstruction([]);

			var overlay = new ShapeOverlayViewModel(shape, binding, editInstruction, instruction?.FallbackImagePath,
				availableColumns)
			{
				ScreenBounds = SlideCanvasGeometry.ScaleBounds(SlideSize, CanvasSize, shape.Bounds)
			};
			Overlays.Add(overlay);
		}

		OnPropertyChanged(nameof(Summary));
	}

	/// <summary>
	///     Shows the stored preview of <paramref name="slide" /> behind the overlays, rendering it first when it is
	///     not stored yet. A newer <see cref="Load" /> or call supersedes this one; a preview that cannot be
	///     produced leaves the canvas blank.
	/// </summary>
	public async Task LoadPreviewAsync(PresentationIdentifier presentation, SlideIdentifier slide)
	{
		if (_presentationService is null) return;
		_previewCts?.Cancel();
		var cts = _previewCts = new CancellationTokenSource();
		try
		{
			var path = await Task.Run(async () =>
			{
				using var opened = await _presentationService.OpenPresentationReadOnlyAsync(presentation, cts.Token)
					.ConfigureAwait(false);
				return opened.Slides.ElementAtOrDefault(slide.Index - 1)?.GetPreview();
			}, cts.Token).ConfigureAwait(true);
			if (path is null || cts.IsCancellationRequested) return;
			var bitmap = PreviewBitmap.Load(path);
			if (bitmap is null) return;
			Preview?.Dispose();
			Preview = bitmap;
		}
		catch (Exception ex) when (ex is OperationCanceledException or IOException or InvalidOperationException
		                               or UnauthorizedAccessException)
		{
			// Superseded, or the file is unreadable: the preview is cosmetic, the canvas stays blank.
		}
	}

	/// <summary>
	///     Sets (or overrides) an overlay's column via the canvas double-click quick-assign dropdown,
	///     marking it touched so a Suggested state never reappears for it.
	/// </summary>
	public void SetOverlayColumn(ShapeOverlayViewModel overlay, string column)
	{
		_touched.Add(overlay.Shape.Shape.Name);
		overlay.Binding = new BindingDisplay(overlay.Shape.Shape.Name, BindingDisplayState.Assigned, column, []);
		OnPropertyChanged(nameof(Summary));
		Changed?.Invoke();
	}

	/// <summary>
	///     Projects every overlay with a column into the flat <see cref="ImageInstruction" /> list a
	///     <c>Mapping</c> needs, preserving each shape's existing <see cref="ImageEditInstruction" />/fallback
	///     path (see <see cref="ShapeOverlayViewModel" />) since no inspector edits them yet.
	/// </summary>
	public IReadOnlyList<ImageInstruction> ToImageInstructions()
	{
		return Overlays
			.Where(o => o.Binding.Column is not null)
			.Select(o => new ImageInstruction(
				new HashSet<ShapeIdentifier> { o.Shape.Shape },
				[new ColumnIdentifier(o.Binding.Column!)],
				o.EditInstruction,
				o.FallbackImagePath))
			.ToList();
	}

	partial void OnCanvasSizeChanged(Size value)
	{
		RecomputeOverlayBounds();
	}

	private void RecomputeOverlayBounds()
	{
		foreach (var overlay in Overlays)
			overlay.ScreenBounds = SlideCanvasGeometry.ScaleBounds(SlideSize, CanvasSize, overlay.Shape.Bounds);
	}

	[RelayCommand]
	private void Select(ShapeOverlayViewModel overlay)
	{
		if (SelectedOverlay is not null) SelectedOverlay.IsSelected = false;
		SelectedOverlay = overlay;
		overlay.IsSelected = true;
	}
}