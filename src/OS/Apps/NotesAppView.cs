// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Text;
using Bureaucracy.Core;
using Bureaucracy.Storage;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS.Apps;

internal readonly struct NotesAppWidgets {
	public readonly GameObject Root;
	public readonly ScreenMenuBar MenuBar;
	public readonly Button SaveBtn;
	public readonly Button ChecksBtn;
	public readonly ScreenInlineInput Editor;
	public readonly GameObject ChecklistPane;
	public readonly ScreenGauge ChecklistGauge;
	public readonly TextMeshProUGUI ChecklistSummary;
	public readonly RectTransform ChecklistContent;
	public readonly TextMeshProUGUI PathLabel;
	public readonly TextMeshProUGUI StatsLabel;
	public readonly TextMeshProUGUI StatusLabel;

	public NotesAppWidgets(
		GameObject root,
		ScreenMenuBar menuBar,
		Button saveBtn,
		Button checksBtn,
		ScreenInlineInput editor,
		GameObject checklistPane,
		ScreenGauge checklistGauge,
		TextMeshProUGUI checklistSummary,
		RectTransform checklistContent,
		TextMeshProUGUI pathLabel,
		TextMeshProUGUI statsLabel,
		TextMeshProUGUI statusLabel
	) {
		Root = root;
		MenuBar = menuBar;
		SaveBtn = saveBtn;
		ChecksBtn = checksBtn;
		Editor = editor;
		ChecklistPane = checklistPane;
		ChecklistGauge = checklistGauge;
		ChecklistSummary = checklistSummary;
		ChecklistContent = checklistContent;
		PathLabel = pathLabel;
		StatsLabel = statsLabel;
		StatusLabel = statusLabel;
	}
}

/// <summary>Builds the checklist drawer and bottom status bar for <see cref="NotesAppLayoutBuilder"/>.</summary>
internal static class NotesChromeBuilder {
	public static (GameObject Pane, ScreenGauge Gauge, TextMeshProUGUI Summary, RectTransform Content) BuildChecklistDrawer(Transform parent) {
		RectTransform panel = ScreenBuilder.CreateFramedPanel(parent, "ChecklistDrawer", padding: 6, spacing: 4f);
		UiPrimitives.SetFixedHeight(panel.GetComponent<LayoutElement>(), 122f, flexibleWidth: 1f);

		GameObject header = BureaucracyUiHelpers.CreateRow(panel, "ChecksHeader", height: 18f, spacing: 6f);
		UiPrimitives.CreateInlineIcon(header.transform, "ChkIcon", BureaucracyIcons.Checklist, 13f, ScreenTheme.TextMuted);
		BureaucracyUiHelpers.CreateLabel(header.transform, "CHECKLIST", 10.5f, muted: true, bold: true);
		ScreenGauge gauge = ScreenDisplayBuilder.CreateGauge(header.transform, initialValue: 0f, variant: ScreenVariant.Success, vertical: false, thickness: 7f);
		TextMeshProUGUI summary = BureaucracyUiHelpers.CreateLabel(header.transform, "0 / 0", 10.5f, bold: true);
		summary.alignment = TextAlignmentOptions.MidlineRight;
		summary.gameObject.AddComponent<LayoutElement>().minWidth = 42f;

		(_, RectTransform listContent, _) = BureaucracyUiHelpers.CreateScrollList(panel, height: -1f, showStepButtons: false, itemSpacing: 2f);
		return (panel.gameObject, gauge, summary, listContent);
	}

	public static (TextMeshProUGUI Path, TextMeshProUGUI Stats, TextMeshProUGUI Status) BuildStatusBar(Transform parent) {
		GameObject row = BureaucracyUiHelpers.CreateRow(parent, "NotesStatusRow", height: 18f, spacing: 6f);
		UiPrimitives.CreateInlineIcon(row.transform, "FileIcon", BureaucracyIcons.FileDocument, 12f, ScreenTheme.TextMuted);

		TextMeshProUGUI path = BureaucracyUiHelpers.CreateLabel(row.transform, string.Empty, 10.5f, bold: true, flexWidth: true);

		TextMeshProUGUI status = BureaucracyUiHelpers.CreateLabel(row.transform, string.Empty, 10.5f, muted: true);
		status.alignment = TextAlignmentOptions.MidlineRight;
		status.enableWordWrapping = false;
		status.overflowMode = TextOverflowModes.Ellipsis;
		LayoutElement statusLe = status.gameObject.AddComponent<LayoutElement>();
		statusLe.minWidth = 40f;
		statusLe.preferredWidth = 110f;

		TextMeshProUGUI stats = BureaucracyUiHelpers.CreateLabel(row.transform, "1L  0 B", 10.5f, muted: true, bold: true);
		stats.alignment = TextAlignmentOptions.MidlineRight;
		stats.enableWordWrapping = false;
		LayoutElement statsLe = stats.gameObject.AddComponent<LayoutElement>();
		statsLe.minWidth = 68f;
		statsLe.preferredWidth = 76f;
		return (path, stats, status);
	}
}

/// <summary>Updates status metrics, dirty Save state, and checklist rows for <see cref="NotesAppView"/>.</summary>
internal static class NotesChromeUpdater {
	public static void PopulateChecklist(
		RectTransform checklistContent,
		List<MarkdownChecklistItem> items,
		Action<int> onToggleLine
	) {
		BureaucracyUiHelpers.ClearChildren(checklistContent);
		if (items.Count == 0) {
			ScreenListBuilder.CreateEmptyState(checklistContent, "No checklist items", "Use Insert > Checklist Item", minHeight: 48f);
			return;
		}
		for (int i = 0; i < items.Count; i++) {
			MarkdownChecklistItem item = items[i];
			string label = (item.IsChecked ? "[X]  " : "[ ]  ") + item.Text;
			BureaucracyUiHelpers.CreateListRow(checklistContent, label, () => onToggleLine(item.LineIndex), selected: false, height: 22f);
		}
	}

	public static void UpdateChrome(NotesAppWidgets ui, string drivePrefix, string path, bool dirty, string body) {
		if (ui.PathLabel != null) {
			ui.PathLabel.text = $"{drivePrefix}{path}{(dirty ? " *" : string.Empty)}";
		}
		if (ui.SaveBtn != null) {
			BureaucracyUiHelpers.SetBtnVariant(ui.SaveBtn, dirty ? ScreenVariant.Accent : ScreenVariant.Neutral);
		}
		if (ui.StatsLabel != null) {
			ui.StatsLabel.text = FormatBodyStats(body);
		}
		UpdateChecklistMetrics(ui, UiTextFormatter.ParseChecklistItems(body));
	}

	public static void UpdateChecklistMetrics(NotesAppWidgets ui, List<MarkdownChecklistItem> items) {
		int total = items.Count;
		int done = 0;
		for (int i = 0; i < total; i++) {
			if (items[i].IsChecked) done++;
		}
		if (ui.ChecksBtn != null) {
			BureaucracyUiHelpers.SetBtnLabel(ui.ChecksBtn, total > 0 ? $"Checks {done}/{total}" : "Checks");
		}
		if (ui.ChecklistSummary != null) {
			ui.ChecklistSummary.text = $"{done} / {total}";
		}
		ui.ChecklistGauge?.SetValue(total > 0 ? (float)done / total : 0f, ScreenVariant.Success);
	}

	public static string FormatBodyStats(string body) {
		int lines = 1;
		if (!string.IsNullOrEmpty(body)) {
			for (int i = 0; i < body.Length; i++) {
				if (body[i] == '\n') lines++;
			}
		}
		int bytes = Encoding.UTF8.GetByteCount(body ?? string.Empty);
		return $"{lines}L  {VfsPathHelper.FormatBytes(bytes)}";
	}
}

/// <summary>Static UI hierarchy builder for <see cref="NotesAppView"/>.</summary>
internal static class NotesAppLayoutBuilder {
	public static NotesAppWidgets Build(
		RectTransform stage,
		Func<bool> canEdit,
		Func<bool> isNotLoading,
		Action onNew,
		Action onOpenFiles,
		Action onSave,
		Action onSaveAs,
		Action<string> onInsertSnippet,
		Action onToggleChecks,
		Action<string> onEditorChanged
	) {
		GameObject root = BureaucracyUiHelpers.CreatePage(stage, "NotesApp", spacing: 4f);
		var (menuBar, saveBtn, checksBtn) = BuildToolbar(
			root.transform, stage, isNotLoading, onNew, onOpenFiles, onSave, onSaveAs, onInsertSnippet, onToggleChecks);

		ScreenInlineInput editor = BureaucracyUiHelpers.CreateInput(
			root.transform, "# Title\n- [ ] Task item...", string.Empty,
			onChanged: onEditorChanged, height: -1f, fontSize: 13.5f, focusValidator: canEdit, multiLine: true, markdown: true);
		editor.OnSaveShortcut = onSave;

		var (checklistPane, checklistGauge, checklistSummary, checklistContent) = NotesChromeBuilder.BuildChecklistDrawer(root.transform);
		checklistPane.SetActive(false);

		var (pathLabel, statsLabel, statusLabel) = NotesChromeBuilder.BuildStatusBar(root.transform);
		return new NotesAppWidgets(
			root, menuBar, saveBtn, checksBtn, editor, checklistPane, checklistGauge,
			checklistSummary, checklistContent, pathLabel, statsLabel, statusLabel);
	}

	private static (ScreenMenuBar Menu, Button SaveBtn, Button ChecksBtn) BuildToolbar(
		Transform parent,
		RectTransform overlayHost,
		Func<bool> isNotLoading,
		Action onNew,
		Action onOpenFiles,
		Action onSave,
		Action onSaveAs,
		Action<string> onInsertSnippet,
		Action onToggleChecks
	) {
		GameObject bar = BureaucracyUiHelpers.CreateRow(parent, "NotesToolbar", height: 24f, spacing: 4f);
		ScreenMenuBar menuBar = ScreenMenuBar.Create(bar.transform, overlayHost);

		menuBar.AddMenu("File", new[] {
			ScreenMenuItem.Command("New Note", onNew),
			ScreenMenuItem.Command("Open in Files...", onOpenFiles),
			ScreenMenuItem.Divider(),
			ScreenMenuItem.Command("Save", onSave, shortcut: "Ctrl+S", isEnabled: isNotLoading),
			ScreenMenuItem.Command("Save As...", onSaveAs, isEnabled: isNotLoading)
		}, width: 46f, height: 23f);

		menuBar.AddMenu("Insert", new[] {
			ScreenMenuItem.Command("Heading", () => onInsertSnippet("# Heading")),
			ScreenMenuItem.Command("Checklist Item", () => onInsertSnippet("- [ ] Task")),
			ScreenMenuItem.Command("Bullet Point", () => onInsertSnippet("- Item")),
			ScreenMenuItem.Divider(),
			ScreenMenuItem.Command("Divider", () => onInsertSnippet("---"))
		}, width: 54f, height: 23f);

		UiPrimitives.AddFlexSpacer(bar.transform, "NotesSpacer");

		Button saveBtn = BureaucracyUiHelpers.CreateIconLabelBtn(
			bar.transform, "Save", BureaucracyIcons.ContentSave, onSave, width: 66f, height: 23f, fontSize: 10.5f);
		Button checksBtn = BureaucracyUiHelpers.CreateIconLabelBtn(
			bar.transform, "Checks", BureaucracyIcons.Checklist, onToggleChecks, width: 84f, height: 23f, fontSize: 10.5f);

		return (menuBar, saveBtn, checksBtn);
	}
}

/// <summary>
/// Markdown Notes app matching Delightful Diegetics' workstation editor standard:
/// <see cref="ScreenMenuBar"/> File/Insert menus, dirty-aware Save button, checklist progress drawer,
/// and structured bottom status bar.
/// </summary>
internal sealed class NotesAppView : IPcAppView {
	private readonly PcOsContext _ctx;
	private readonly NotesAppWidgets _ui;

	private string _volumeId;
	private int _quotaBytes;
	private string _currentPath = "/notes/untitled.md";
	private bool _dirty;
	private bool _showChecklist;
	private bool _isLoading;
	private int _loadToken;

	public string AppId => PcAppIds.Notes;
	public string Title => "Notes";
	public GameObject Root => _ui.Root;

	public NotesAppView(RectTransform stage, PcOsContext ctx) {
		_ctx = ctx;
		_volumeId = ctx.Board.VolumeId;
		_quotaBytes = VfsQuotas.PcInternalBytes;

		_ui = NotesAppLayoutBuilder.Build(
			stage,
			canEdit: CanEditNote,
			isNotLoading: () => !_isLoading,
			onNew: OnNewClicked,
			onOpenFiles: () => _ctx.SwitchToApp?.Invoke(PcAppIds.Files),
			onSave: OnSaveClicked,
			onSaveAs: OnSaveAsClicked,
			onInsertSnippet: AppendSnippet,
			onToggleChecks: ToggleChecklistPane,
			onEditorChanged: OnEditorChanged
		);
		UpdateChrome();
		VfsClientCache.OnOperationError += HandleOperationError;
	}

	public void OpenFile(string volumeId, int quotaBytes, string path) {
		_volumeId = volumeId;
		_quotaBytes = quotaBytes;
		_currentPath = path;
		_isLoading = true;
		_dirty = false;
		_ui.Editor.Blur();
		_ui.Editor.SetValue(string.Empty);
		UpdateChrome();
		SetStatus("Loading...");
		int token = ++_loadToken;
		VfsClientCache.RequestFile(volumeId, quotaBytes, path, (_, found, content) => {
			if (token != _loadToken || _ui.Root == null) return;
			_isLoading = false;
			_ui.Editor.SetValue(found ? content : string.Empty);
			_dirty = false;
			UpdateChrome();
			RebuildChecklists();
			SetStatus(found ? "Loaded" : "New note");
		});
	}

	public void Refresh() { }

	public void OnDeactivated() {
		_ui.MenuBar?.CloseMenu();
		_ui.Editor?.Blur();
	}

	public void OnViewportResized(Vector2 virtualSize) { }

	public void Dispose() {
		_isLoading = false;
		_loadToken++;
		_ui.MenuBar?.CloseMenu();
		VfsClientCache.OnOperationError -= HandleOperationError;
	}

	private void OnEditorChanged(string _) {
		if (_isLoading) return;
		_dirty = true;
		UpdateChrome();
		if (_showChecklist) RebuildChecklists();
	}

	private void AppendSnippet(string snippet) {
		if (_isLoading || !CanEditNote()) return;
		string current = _ui.Editor.Value ?? string.Empty;
		string next = current.Length == 0 || current.EndsWith("\n", StringComparison.Ordinal)
			? current + snippet
			: current + "\n" + snippet;
		_ui.Editor.SetValue(next);
		_dirty = true;
		UpdateChrome();
		if (_showChecklist) RebuildChecklists();
	}

	private void OnNewClicked() {
		_isLoading = false;
		_loadToken++;
		_volumeId = _ctx.Board.VolumeId;
		_quotaBytes = VfsQuotas.PcInternalBytes;
		_currentPath = "/notes/untitled.md";
		_ui.Editor.SetValue(string.Empty);
		_dirty = false;
		UpdateChrome();
		RebuildChecklists();
		SetStatus("New note");
	}

	private void OnSaveClicked() {
		if (_isLoading) return;
		VfsResult res = VfsClientCache.WriteFile(_volumeId, _quotaBytes, _currentPath, _ui.Editor.Value ?? string.Empty);
		if (res.Ok) {
			_dirty = false;
			UpdateChrome();
			SetStatus($"Saved {_ctx.GetDrivePrefix(_volumeId)}{_currentPath}");
		} else {
			SetStatus(res.Error);
		}
	}

	private void OnSaveAsClicked() {
		if (_isLoading) return;
		_ctx.PromptText("Save Note As", "/notes/plan.md", _currentPath, raw => {
			if (_isLoading) return;
			if (!VfsPathHelper.TryResolveFilePath(raw, ".md", "/notes", out string resolved, out string err)) {
				SetStatus(err);
				return;
			}
			_currentPath = resolved;
			OnSaveClicked();
		});
	}

	private void ToggleChecklistPane() {
		_showChecklist = !_showChecklist;
		_ui.ChecklistPane.SetActive(_showChecklist);
		BureaucracyUiHelpers.SetBtnActive(_ui.ChecksBtn, _showChecklist);
		if (_showChecklist) RebuildChecklists();
	}

	private void RebuildChecklists() {
		if (!_showChecklist || _ui.ChecklistContent == null) return;
		List<MarkdownChecklistItem> items = UiTextFormatter.ParseChecklistItems(_ui.Editor.Value);
		NotesChromeUpdater.UpdateChecklistMetrics(_ui, items);
		NotesChromeUpdater.PopulateChecklist(_ui.ChecklistContent, items, ToggleChecklistLine);
	}

	private void ToggleChecklistLine(int lineIndex) {
		if (_isLoading) return;
		string updated = UiTextFormatter.ToggleChecklistLine(_ui.Editor.Value, lineIndex);
		_ui.Editor.SetValue(updated);
		_dirty = true;
		UpdateChrome();
		RebuildChecklists();
	}

	private bool CanEditNote() => !_isLoading && _ctx.IsOperational();

	private void UpdateChrome() {
		string body = _ui.Editor != null ? (_ui.Editor.Value ?? string.Empty) : string.Empty;
		NotesChromeUpdater.UpdateChrome(_ui, _ctx.GetDrivePrefix(_volumeId), _currentPath, _dirty, body);
	}

	private void SetStatus(string msg) {
		if (_ui.StatusLabel != null) _ui.StatusLabel.text = msg ?? string.Empty;
	}

	private void HandleOperationError(string volumeId, string error) {
		if (_ui.Root != null && string.Equals(volumeId, _volumeId, StringComparison.OrdinalIgnoreCase)) {
			SetStatus(error);
		}
	}
}
