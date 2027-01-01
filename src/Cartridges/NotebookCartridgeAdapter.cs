// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

extern alias DD;

using System;
using System.Collections.Generic;
using Bureaucracy.Core;
using Bureaucracy.Hardware;
using Bureaucracy.OS;
using Bureaucracy.Storage;
using DD::DelightfulDiegetics.Api;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.Cartridges;

internal readonly struct NotebookCartridgeWidgets {
	public readonly GameObject ListPage;
	public readonly ScrollRect ScrollView;
	public readonly RectTransform ListContent;
	public readonly ScreenGauge QuotaGauge;
	public readonly TextMeshProUGUI QuotaLabel;
	public readonly TextMeshProUGUI ListStatusLabel;
	public readonly GameObject EditPage;
	public readonly TextMeshProUGUI NoteTitleLabel;
	public readonly Button ChecksBtn;
	public readonly Button SaveBtn;
	public readonly ScreenInlineInput Editor;
	public readonly ScrollRect ChecklistScroll;
	public readonly RectTransform ChecklistContent;
	public readonly GameObject ChecklistPane;
	public readonly TextMeshProUGUI StatusLabel;
	public readonly ScreenDialogOverlay Dialogs;

	public NotebookCartridgeWidgets(
		GameObject listPage,
		ScrollRect scrollView,
		RectTransform listContent,
		ScreenGauge quotaGauge,
		TextMeshProUGUI quotaLabel,
		TextMeshProUGUI listStatusLabel,
		GameObject editPage,
		TextMeshProUGUI noteTitleLabel,
		Button checksBtn,
		Button saveBtn,
		ScreenInlineInput editor,
		ScrollRect checklistScroll,
		RectTransform checklistContent,
		GameObject checklistPane,
		TextMeshProUGUI statusLabel,
		ScreenDialogOverlay dialogs
	) {
		ListPage = listPage;
		ScrollView = scrollView;
		ListContent = listContent;
		QuotaGauge = quotaGauge;
		QuotaLabel = quotaLabel;
		ListStatusLabel = listStatusLabel;
		EditPage = editPage;
		NoteTitleLabel = noteTitleLabel;
		ChecksBtn = checksBtn;
		SaveBtn = saveBtn;
		Editor = editor;
		ChecklistScroll = checklistScroll;
		ChecklistContent = checklistContent;
		ChecklistPane = checklistPane;
		StatusLabel = statusLabel;
		Dialogs = dialogs;
	}
}

/// <summary>Static UI hierarchy builder for <see cref="NotebookCartridgeAdapter"/>.</summary>
internal static class NotebookCartridgeBuilder {
	public static NotebookCartridgeWidgets Build(
		RectTransform content,
		Func<bool> canEdit,
		Func<bool> isTabletActive,
		Action onCreateNote,
		Action onBack,
		Action onToggleChecks,
		Action onSave,
		Action onDelete,
		Action<string> onEditorChanged
	) {
		ScreenDialogOverlay dialogs = ScreenDialogOverlay.Create(content, unlockCursor: true, focusValidator: isTabletActive);
		GameObject listPage = BureaucracyUiHelpers.CreatePage(content, "NotebookListPage", spacing: 5f);
		var (title, quotaLabel) = ScreenLayoutBuilder.CreateIconBadgedHeader(
			listPage.transform, "NOTEBOOK", "0 / 64 KB", BureaucracyIcons.NotebookEdit, height: 26f, titleSize: 14f, badgeSize: 10.5f,
			rowName: "NbHeader");
		BureaucracyUiHelpers.CreateIconLabelBtn(
			title.transform.parent, "New", BureaucracyIcons.FilePlus, onCreateNote, width: 62f, height: 23f, variant: ScreenVariant.Light, fontSize: 10.5f);

		ScreenGauge quotaGauge = ScreenDisplayBuilder.CreateGauge(listPage.transform, initialValue: 0f, variant: ScreenVariant.Info, vertical: false, thickness: 5f);
		var (scrollView, listContent, _) = BureaucracyUiHelpers.CreateScrollList(listPage.transform, height: -1f, showStepButtons: false, itemSpacing: 2f);
		TextMeshProUGUI listStatus = BureaucracyUiHelpers.CreateLabel(listPage.transform, string.Empty, 10.5f, muted: true);

		GameObject editPage = BureaucracyUiHelpers.CreatePage(content, "NotebookEditPage", spacing: 4f);
		GameObject bar = BureaucracyUiHelpers.CreateRow(editPage.transform, "NbEditBar", height: 26f, spacing: 4f);
		BureaucracyUiHelpers.CreateIconBtn(bar.transform, "BackBtn", BureaucracyIcons.ArrowLeft, onBack, size: 24f);
		TextMeshProUGUI noteTitle = BureaucracyUiHelpers.CreateLabel(bar.transform, string.Empty, 12f, bold: true, flexWidth: true);
		Button checksBtn = BureaucracyUiHelpers.CreateIconBtn(bar.transform, "ChecksBtn", BureaucracyIcons.Checklist, onToggleChecks, size: 24f);
		Button saveBtn = BureaucracyUiHelpers.CreateIconBtn(bar.transform, "SaveBtn", BureaucracyIcons.ContentSave, onSave, size: 24f);
		BureaucracyUiHelpers.CreateIconBtn(bar.transform, "DelBtn", BureaucracyIcons.TrashCan, onDelete, size: 24f, variant: ScreenVariant.Danger);

		ScreenInlineInput editor = BureaucracyUiHelpers.CreateInput(
			editPage.transform, "# Note\n- [ ] Item", string.Empty,
			onChanged: onEditorChanged, height: -1f, fontSize: 12.5f, unlockCursor: true, focusValidator: canEdit, multiLine: true, markdown: true);
		editor.OnSaveShortcut = onSave;

		var (checklistScroll, checklistContent, checklistPane) = BureaucracyUiHelpers.CreateScrollList(editPage.transform, height: 108f, showStepButtons: false);
		checklistPane.SetActive(false);
		TextMeshProUGUI statusLabel = BureaucracyUiHelpers.CreateLabel(editPage.transform, string.Empty, 10.5f, muted: true);

		return new NotebookCartridgeWidgets(
			listPage, scrollView, listContent, quotaGauge, quotaLabel, listStatus,
			editPage, noteTitle, checksBtn, saveBtn, editor, checklistScroll, checklistContent, checklistPane, statusLabel, dialogs);
	}

	public static void AddEmptyHint(Transform parent, string text, float minHeight = 40f) =>
		ScreenListBuilder.CreateEmptyState(parent, text, minHeight: minHeight);
}

/// <summary>Populates tablet note lists, checklist rows, and flat-path resolution for <see cref="NotebookCartridgeAdapter"/>.</summary>
internal static class NotebookListHelper {
	public static void UpdateQuota(NotebookCartridgeWidgets ui, int usedBytes) {
		float ratio = Mathf.Clamp01(usedBytes / (float)VfsQuotas.NotebookCartridgeBytes);
		ui.QuotaGauge?.SetValue(ratio, ratio > 0.85f ? ScreenVariant.Warning : ScreenVariant.Info);
		UiPrimitives.SetTextIfChanged(ui.QuotaLabel, $"{VfsPathHelper.FormatBytes(usedBytes)} / 64 KB");
	}

	public static void UpdateEditTitle(NotebookCartridgeWidgets ui, string activePath, bool dirty) {
		if (ui.NoteTitleLabel != null) {
			string formatted = BureaucracyUiHelpers.FormatFileName(VfsPathHelper.GetLeafName(activePath));
			ui.NoteTitleLabel.text = dirty ? formatted + " *" : formatted;
		}
		if (ui.SaveBtn != null) {
			BureaucracyUiHelpers.SetBtnVariant(ui.SaveBtn, dirty ? ScreenVariant.Accent : ScreenVariant.Neutral);
		}
	}

	public static void PopulateNoteList(RectTransform listContent, List<VfsEntryInfo> entries, Action<string> onOpen) {
		BureaucracyUiHelpers.ClearChildren(listContent);
		int count = 0;
		for (int i = 0; i < entries.Count; i++) {
			VfsEntryInfo entry = entries[i];
			if (!entry.IsDirectory) {
				count++;
				string path = entry.FullPath;
				BureaucracyUiHelpers.CreateListRow(
					listContent, BureaucracyUiHelpers.FormatFileName(entry.Name), () => onOpen(path),
					rightTag: VfsPathHelper.FormatBytes(entry.SizeBytes), selected: false, height: 28f,
					icon: BureaucracyIcons.FileDocument, iconColor: ScreenTheme.TextMuted);
			}
		}
		if (count == 0) {
			ScreenListBuilder.CreateEmptyState(listContent, "No notes", null, BureaucracyIcons.NotebookEdit, 72f);
		}
	}

	public static void PopulateChecklists(RectTransform content, string body, Action<int> onToggle) {
		BureaucracyUiHelpers.ClearChildren(content);
		List<MarkdownChecklistItem> items = UiTextFormatter.ParseChecklistItems(body);
		if (items.Count == 0) {
			NotebookCartridgeBuilder.AddEmptyHint(content, "No checklist items", 28f);
			return;
		}
		for (int i = 0; i < items.Count; i++) {
			MarkdownChecklistItem item = items[i];
			string label = (item.IsChecked ? "[X]  " : "[ ]  ") + item.Text;
			BureaucracyUiHelpers.CreateListRow(content, label, () => onToggle(item.LineIndex), height: 24f);
		}
	}

	public static bool TryResolveFlatNotePath(string rawName, out string path, out string error) {
		path = string.Empty;
		string trimmed = rawName?.Trim() ?? string.Empty;
		if (trimmed.IndexOf('/') >= 0 || trimmed.IndexOf('\\') >= 0) {
			error = "Folders not supported.";
			return false;
		}
		if (!VfsPathHelper.IsValidSegment(trimmed, out error)) return false;
		if (!VfsPathHelper.TryResolveFilePath(trimmed, ".md", "/", out path, out error)) return false;
		if (VfsPathHelper.GetParentDirectory(path) != "/") {
			error = "Folders not supported.";
			return false;
		}
		return true;
	}
}

/// <summary>Diegetic in-screen prompt and confirmation flows for <see cref="NotebookCartridgeAdapter"/>.</summary>
internal static class NotebookDialogHelper {
	public static void PromptCreateNote(
		NotebookCartridgeWidgets ui,
		string volumeId,
		Action<string> onCreated,
		Action<string> onError
	) {
		ui.Dialogs?.ShowPrompt("New Note", "checklist.md", string.Empty, rawName => {
			if (!NotebookListHelper.TryResolveFlatNotePath(rawName, out string path, out string pathErr)) {
				onError(pathErr);
				return;
			}
			string leaf = VfsPathHelper.GetLeafName(path);
			VfsResult res = VfsClientCache.WriteFile(volumeId, VfsQuotas.NotebookCartridgeBytes, path, "# " + leaf + "\n");
			if (res.Ok) onCreated(path);
			else onError(res.Error);
		});
	}

	public static void PromptDeleteNote(
		NotebookCartridgeWidgets ui,
		string volumeId,
		string targetPath,
		Action onDeleted,
		Action<string> onError
	) {
		ui.Dialogs?.ShowConfirm("Delete Note", $"Delete {VfsPathHelper.GetLeafName(targetPath)}?", "Delete", () => {
			VfsResult res = VfsClientCache.Mutate(VfsMutationKind.Delete, volumeId, VfsQuotas.NotebookCartridgeBytes, targetPath);
			if (res.Ok) onDeleted();
			else onError(res.Error);
		});
	}

	public static void DismissDialogs(NotebookCartridgeWidgets ui) => ui.Dialogs?.Dismiss();
}

/// <summary>
/// Handheld Tablet screen adapter for <see cref="NotebookCartridge"/> (<c>CartridgeNotebook</c>):
/// a self-contained 64 KB Markdown and checklist binder matching Delightful Diegetics'
/// cartridge header and icon standards.
/// </summary>
public sealed class NotebookCartridgeAdapter : IDiegeticCartridgeCallbacks {
	private readonly NotebookCartridge _notebook;
	private NotebookCartridgeWidgets _ui;

	private string _activePath = string.Empty;
	private string _lastListSig = string.Empty;
	private bool _dirty;
	private bool _showChecklist;
	private bool _isLoading;
	private int _loadToken;
	private bool _cleanedUp;

	/// <summary>Creates an adapter for <paramref name="cartridge"/>.</summary>
	public NotebookCartridgeAdapter(NotebookCartridge cartridge) => _notebook = cartridge;

	/// <inheritdoc />
	public float ReferenceSize => 380f;

	/// <inheritdoc />
	public float RefreshInterval => 0.2f;

	/// <inheritdoc />
	public void BuildScreen(RectTransform content) {
		_cleanedUp = false;
		_ui = NotebookCartridgeBuilder.Build(
			content, CanEditNote, IsTabletActive, OnCreateNoteClicked, ShowListPage, ToggleChecklistPane,
			OnSaveNoteClicked, OnDeleteNoteClicked, OnEditorChanged);
		VfsClientCache.OnOperationError -= HandleOperationError;
		VfsClientCache.OnOperationError += HandleOperationError;
		if (_notebook != null && !string.IsNullOrEmpty(_notebook.LastNotePath)) {
			OpenNote(_notebook.LastNotePath, fallbackToListIfMissing: true);
		} else {
			ShowListPage();
		}
	}

	/// <inheritdoc />
	public void Refresh() {
		if (_notebook == null || _ui.ListPage == null || !_ui.ListPage.activeSelf) return;
		VfsDirectoryListing listing = VfsClientCache.GetOrRequestDirectory(_notebook.VolumeId, VfsQuotas.NotebookCartridgeBytes, "/");
		if (listing == null) {
			if (_ui.QuotaLabel != null) _ui.QuotaLabel.text = "Loading...";
			return;
		}
		NotebookListHelper.UpdateQuota(_ui, listing.UsedBytes);
		string sig = $"{listing.Revision}|{listing.Entries.Count}";
		if (sig == _lastListSig) return;
		_lastListSig = sig;
		NotebookListHelper.PopulateNoteList(_ui.ListContent, listing.Entries, path => OpenNote(path));
	}

	/// <inheritdoc />
	public bool HandleScroll(Vector2 scrollDelta) {
		if (_ui.ListPage != null && _ui.ListPage.activeSelf) {
			return BureaucracyUiHelpers.HandleTabletScroll(_ui.ScrollView, scrollDelta);
		}
		if (_ui.EditPage != null && _ui.EditPage.activeSelf) {
			return BureaucracyUiHelpers.HandleEditScroll(_ui.Editor, _ui.ChecklistScroll, _showChecklist, scrollDelta);
		}
		return false;
	}

	/// <inheritdoc />
	public void Cleanup() {
		_cleanedUp = true;
		_isLoading = false;
		_loadToken++;
		VfsClientCache.OnOperationError -= HandleOperationError;
		NotebookDialogHelper.DismissDialogs(_ui);
		_ui.Editor?.Blur();
	}

	private void OnCreateNoteClicked() => NotebookDialogHelper.PromptCreateNote(
		_ui,
		_notebook.VolumeId,
		path => {
			SetListStatus(string.Empty);
			OpenNote(path, fallbackToListIfMissing: false);
		},
		SetListStatus
	);

	private void OpenNote(string path, bool fallbackToListIfMissing = false) {
		_activePath = path;
		_notebook.LastNotePath = path;
		_isLoading = true;
		_dirty = false;
		_ui.Editor.Blur();
		_ui.Editor.SetValue(string.Empty);
		if (_showChecklist) RebuildChecklists();
		UpdateEditTitle();
		SetEditStatus("Loading...");
		SetListStatus(string.Empty);
		_ui.ListPage.SetActive(false);
		_ui.EditPage.SetActive(true);
		int token = ++_loadToken;
		VfsClientCache.RequestFile(_notebook.VolumeId, VfsQuotas.NotebookCartridgeBytes, path, (_, found, body) => {
			if (_cleanedUp || token != _loadToken || _ui.EditPage == null) return;
			_isLoading = false;
			if (!found && fallbackToListIfMissing) {
				ShowListPage();
				return;
			}
			_ui.Editor.SetValue(found ? body : string.Empty);
			_dirty = false;
			UpdateEditTitle();
			RebuildChecklists();
			SetEditStatus(found ? "Loaded" : "Empty");
		});
	}

	private void OnEditorChanged(string _) {
		if (_isLoading) return;
		_dirty = true;
		UpdateEditTitle();
		if (_showChecklist) RebuildChecklists();
	}

	private void ToggleChecklistPane() {
		_showChecklist = !_showChecklist;
		_ui.ChecklistPane.SetActive(_showChecklist);
		BureaucracyUiHelpers.SetBtnActive(_ui.ChecksBtn, _showChecklist);
		if (_showChecklist) RebuildChecklists();
	}

	private void RebuildChecklists() {
		if (!_showChecklist || _ui.ChecklistContent == null) return;
		NotebookListHelper.PopulateChecklists(_ui.ChecklistContent, _ui.Editor.Value, ToggleChecklistLine);
	}

	private void ToggleChecklistLine(int lineIndex) {
		if (_isLoading) return;
		string updated = UiTextFormatter.ToggleChecklistLine(_ui.Editor.Value, lineIndex);
		_ui.Editor.SetValue(updated);
		RebuildChecklists();
		if (!string.IsNullOrEmpty(_activePath)) {
			VfsResult res = VfsClientCache.WriteFile(_notebook.VolumeId, VfsQuotas.NotebookCartridgeBytes, _activePath, updated);
			_dirty = !res.Ok;
			UpdateEditTitle();
			SetEditStatus(res.Ok ? "Saved" : res.Error);
		}
	}

	private void OnSaveNoteClicked() {
		if (_isLoading || string.IsNullOrEmpty(_activePath)) return;
		VfsResult res = VfsClientCache.WriteFile(_notebook.VolumeId, VfsQuotas.NotebookCartridgeBytes, _activePath, _ui.Editor.Value ?? string.Empty);
		if (res.Ok) _dirty = false;
		UpdateEditTitle();
		SetEditStatus(res.Ok ? "Saved" : res.Error);
	}

	private void OnDeleteNoteClicked() {
		if (_isLoading || string.IsNullOrEmpty(_activePath)) return;
		NotebookDialogHelper.PromptDeleteNote(_ui, _notebook.VolumeId, _activePath, ShowListPage, SetEditStatus);
	}

	private void ShowListPage() {
		NotebookDialogHelper.DismissDialogs(_ui);
		_isLoading = false;
		_dirty = false;
		_loadToken++;
		_activePath = string.Empty;
		if (_notebook != null) _notebook.LastNotePath = string.Empty;
		_ui.Editor?.Blur();
		_showChecklist = false;
		if (_ui.ChecklistPane != null) _ui.ChecklistPane.SetActive(false);
		if (_ui.ChecksBtn != null) BureaucracyUiHelpers.SetBtnActive(_ui.ChecksBtn, false);
		_ui.EditPage.SetActive(false);
		_ui.ListPage.SetActive(true);
		SetListStatus(string.Empty);
		_lastListSig = string.Empty;
		Refresh();
	}

	private void UpdateEditTitle() => NotebookListHelper.UpdateEditTitle(_ui, _activePath, _dirty);

	private void HandleOperationError(string volumeId, string error) {
		if (_cleanedUp || _notebook == null) return;
		if (!string.Equals(volumeId, _notebook.VolumeId, StringComparison.OrdinalIgnoreCase)) return;
		SetEditStatus(error);
		SetListStatus(error);
	}

	private void SetListStatus(string msg) {
		if (_ui.ListStatusLabel != null) _ui.ListStatusLabel.text = msg ?? string.Empty;
	}

	private void SetEditStatus(string msg) {
		if (_ui.StatusLabel != null) _ui.StatusLabel.text = msg ?? string.Empty;
	}

	private bool CanEditNote() => !_isLoading && IsTabletActive();

	private bool IsTabletActive() =>
		_notebook != null && _notebook.Tablet != null && _notebook.Tablet.OnOff && _notebook.Tablet.Powered;
}
