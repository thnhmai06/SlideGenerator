/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Host.Desktop
 * File: TemplatePickerViewModel.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Collections.ObjectModel;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SlideGenerator.Application.Documents.Ports;
using SlideGenerator.Domain.Documents.Presentations;
using SlideGenerator.Domain.Recipes;
using SlideGenerator.Host.Desktop.Features.RecipeEditor.Models;
using SlideGenerator.Host.Desktop.Features.RecipeEditor.Services;
using SlideGenerator.Host.Desktop.Services.Dialogs;
using SlideGenerator.Host.Desktop.Services.Localization;

namespace SlideGenerator.Host.Desktop.Features.RecipeEditor.ViewModels;

/// <summary>
///     Backs the "add mapping" template picker dialog: pick a presentation file, then pick one of its slides
///     as the new mapping's template. The one piece a brand-new mapping genuinely can't exist without — every
///     other P4.4 mapping-list operation (remove/reorder) only touches <c>Sessions</c>, already in place.
/// </summary>
public sealed partial class TemplatePickerViewModel : ObservableObject
{
	private readonly IFilePicker _filePicker;
	private readonly IPresentationService? _presentationService;
	private readonly ISummaryCache _summaryCache;
	[ObservableProperty] private string? _errorMessage;
	[ObservableProperty] private bool _isLoading;
	private PresentationIdentifier? _presentationId;

	[ObservableProperty] private string? _presentationPath;
	[ObservableProperty] private TemplateSlideRow? _selectedSlide;

	/// <summary>Constructs the ViewModel.</summary>
	public TemplatePickerViewModel(IFilePicker filePicker, ISummaryCache summaryCache,
		IPresentationService? presentationService = null)
	{
		_filePicker = filePicker;
		_summaryCache = summaryCache;
		_presentationService = presentationService;
	}

	/// <summary>Gets the slides of the currently picked presentation.</summary>
	public ObservableCollection<TemplateSlideRow> Slides { get; } = [];

	/// <summary>Gets the picked template, set right before <see cref="RequestClose" /> fires with <see langword="true" />.</summary>
	public PresentationSource? Result { get; private set; }

	/// <summary>Raised when the dialog should close — <see langword="true" /> if a template was picked.</summary>
	public event Action<bool>? RequestClose;

	[RelayCommand]
	private async Task PickPresentationAsync()
	{
		var path = await _filePicker.PickFileAsync(
			LocalizationService.Instance["recipeEditor.templatePicker.pickPresentationDialogTitle"],
			[new FilePickerFileType("PowerPoint") { Patterns = ["*.pptx", "*.potx", "*.ppsx"] }]).ConfigureAwait(true);
		if (path is null) return;

		PresentationPath = path;
		_presentationId = new PresentationIdentifier(path);
		SelectedSlide = null;
		ErrorMessage = null;
		foreach (var row in Slides) row.Preview?.Dispose();
		Slides.Clear();

		IsLoading = true;
		try
		{
			var summary = await _summaryCache.GetPresentationAsync(_presentationId!.Value).ConfigureAwait(true);
			var previews = await LoadPreviewsAsync(_presentationId!.Value).ConfigureAwait(true);
			for (var i = 0; i < summary.Slides.Count; i++)
			{
				var preview = i < previews.Count && previews[i] is { } previewPath
					? PreviewBitmap.Load(previewPath)
					: null;
				Slides.Add(new TemplateSlideRow(summary.Slides[i], preview));
			}
		}
		catch (Exception ex)
		{
			ErrorMessage = ex.Message;
		}
		finally
		{
			IsLoading = false;
		}
	}

	// One open of the file serves every slide; a preview that cannot be produced just leaves its row blank.
	private async Task<IReadOnlyList<string?>> LoadPreviewsAsync(PresentationIdentifier id)
	{
		if (_presentationService is null) return [];
		try
		{
			return await Task.Run(async () =>
			{
				using var presentation = await _presentationService.OpenPresentationReadOnlyAsync(id)
					.ConfigureAwait(false);
				return (IReadOnlyList<string?>)presentation.Slides.Select(slide => slide.GetPreview()).ToList();
			}).ConfigureAwait(true);
		}
		catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
		{
			return [];
		}
	}

	private bool CanConfirm()
	{
		return _presentationId is not null && SelectedSlide is not null;
	}

	partial void OnSelectedSlideChanged(TemplateSlideRow? value)
	{
		ConfirmCommand.NotifyCanExecuteChanged();
	}

	[RelayCommand(CanExecute = nameof(CanConfirm))]
	private void Confirm()
	{
		Result = new PresentationSource(_presentationId!.Value, SelectedSlide!.Slide.Slide);
		RequestClose?.Invoke(true);
	}

	[RelayCommand]
	private void Cancel()
	{
		RequestClose?.Invoke(false);
	}
}