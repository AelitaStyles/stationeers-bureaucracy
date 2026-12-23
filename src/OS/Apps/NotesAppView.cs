// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Bureaucracy.Core;
using Bureaucracy.Storage;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;

namespace Bureaucracy.OS.Apps;

/// <summary>
/// Markdown Notes app with live formatting via UIKit's <see cref="ScreenInlineInput"/>,
/// clickable checklist toggling (<c>- [ ]</c> / <c>- [x]</c>), and <c>C:</c>/<c>D:</c> VFS persistence.
/// </summary>
internal sealed class NotesAppView : IPcAppView {
	private readonly PcOsContext _ctx;
	private readonly GameObject _root;
	private readonly TextMeshProUGUI _titleLabel;
	private readonly TextMeshProUGUI _statusLabel;
	private readonly ScreenInlineInput _editor;
	private readonly RectTransform _checklistContent;
	private readonly GameObject _checklistPane;

	private string _volumeId;
	private int _quotaBytes;
	private string _currentPath = "/notes/untitled.md";
	private bool _dirty;
	private bool _showChecklist;
	private int _loadToken;

	public string AppId => PcAppIds.Notes;
	public string Title => "Notes";
	public GameObject Root => _root;

	public NotesAppView(RectTransform stage, PcOsContext ctx) {
		_ctx = ctx;
		_volumeId = ctx.Board.VolumeId;
		_quotaBytes = VfsQuotas.PcInternalBytes;

		_root = BureaucracyUiHelpers.CreatePage(stage, "NotesApp");
		GameObject bar = BureaucracyUiHelpers.CreateRow(_root.transform, "NotesBar", height: 26f);
		_titleLabel = BureaucracyUiHelpers.CreateLabel(bar.transform, "C:/notes/untitled.md", 12f, bold: true, flexWidth: true);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "New", OnNewClicked, width: 42f);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "Save", OnSaveClicked, width: 46f);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "SaveAs", OnSaveAsClicked, width: 56f);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "Checks", ToggleChecklistPane, width: 56f);

		_editor = BureaucracyUiHelpers.CreateInput(
			_root.transform, "# Title\n- [ ] Task item...", string.Empty,
			onChanged: OnEditorChanged, height: -1f, fontSize: 13f, focusValidator: _ctx.IsOperational, multiLine: true, markdown: true);

		(_, _checklistContent, _checklistPane) = BureaucracyUiHelpers.CreateScrollList(_root.transform, height: 110f);
		_checklistPane.SetActive(false);
		_statusLabel = BureaucracyUiHelpers.CreateLabel(_root.transform, string.Empty, 11f, muted: true);
		VfsClientCache.OnOperationError += HandleOperationError;
	}

	public void OpenFile(string volumeId, int quotaBytes, string path) {
		_volumeId = volumeId;
		_quotaBytes = quotaBytes;
		_currentPath = path;
		_dirty = false;
		UpdateTitle();
		SetStatus("Loading...");
		int token = ++_loadToken;
		VfsClientCache.RequestFile(volumeId, quotaBytes, path, (_, found, content) => {
			if (token != _loadToken || _root == null) return;
			_editor.SetValue(found ? content : string.Empty);
			_dirty = false;
			UpdateTitle();
			RebuildChecklists();
			SetStatus(found ? "Loaded" : "New note");
		});
	}

	public void Refresh() { }
	public void OnDeactivated() => _editor?.Blur();
	public void OnViewportResized(Vector2 virtualSize) { }

	public void Dispose() {
		_loadToken++;
		VfsClientCache.OnOperationError -= HandleOperationError;
	}

	private void OnEditorChanged(string _) {
		_dirty = true;
		UpdateTitle();
		if (_showChecklist) RebuildChecklists();
	}

	private void OnNewClicked() {
		_loadToken++;
		_volumeId = _ctx.Board.VolumeId;
		_quotaBytes = VfsQuotas.PcInternalBytes;
		_currentPath = "/notes/untitled.md";
		_editor.SetValue(string.Empty);
		_dirty = false;
		UpdateTitle();
		RebuildChecklists();
		SetStatus("New note");
	}

	private void OnSaveClicked() {
		VfsResult res = VfsClientCache.WriteFile(_volumeId, _quotaBytes, _currentPath, _editor.Value ?? string.Empty);
		if (res.Ok) {
			_dirty = false;
			UpdateTitle();
			SetStatus($"Saved {_ctx.GetDrivePrefix(_volumeId)}{_currentPath}");
		} else {
			SetStatus(res.Error);
		}
	}

	private void OnSaveAsClicked() {
		_ctx.PromptText("Save Note As", "/notes/plan.md", _currentPath, raw => {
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
		_checklistPane.SetActive(_showChecklist);
		if (_showChecklist) RebuildChecklists();
	}

	private void RebuildChecklists() {
		if (!_showChecklist || _checklistContent == null) return;
		BureaucracyUiHelpers.ClearChildren(_checklistContent);
		string[] lines = (_editor.Value ?? string.Empty).Split('\n');
		int count = 0;
		for (int i = 0; i < lines.Length; i++) {
			string trimmed = lines[i].TrimStart();
			bool uncheckedItem = trimmed.StartsWith("- [ ] ", StringComparison.Ordinal);
			bool checkedItem = trimmed.StartsWith("- [x] ", StringComparison.OrdinalIgnoreCase);
			if (!uncheckedItem && !checkedItem) continue;
			int lineIndex = i;
			string label = (checkedItem ? "[X] " : "[ ] ") + trimmed.Substring(6);
			BureaucracyUiHelpers.CreateListRow(_checklistContent, label, () => ToggleChecklistLine(lineIndex), height: 22f);
			count++;
		}
		if (count == 0) BureaucracyUiHelpers.CreateLabel(_checklistContent, "No checklist items.", 11f, muted: true);
	}

	private void ToggleChecklistLine(int lineIndex) {
		string[] lines = (_editor.Value ?? string.Empty).Split('\n');
		if (lineIndex < 0 || lineIndex >= lines.Length) return;
		lines[lineIndex] = FlipCheckboxToken(lines[lineIndex]);
		_editor.SetValue(string.Join("\n", lines));
		_dirty = true;
		UpdateTitle();
		RebuildChecklists();
	}

	private static string FlipCheckboxToken(string line) {
		int idx = line.IndexOf("- [ ] ", StringComparison.Ordinal);
		if (idx >= 0) return line.Substring(0, idx) + "- [x] " + line.Substring(idx + 6);
		int idxX = line.IndexOf("- [x] ", StringComparison.OrdinalIgnoreCase);
		return idxX >= 0 ? line.Substring(0, idxX) + "- [ ] " + line.Substring(idxX + 6) : line;
	}

	private void UpdateTitle() {
		if (_titleLabel != null) _titleLabel.text = $"{_ctx.GetDrivePrefix(_volumeId)}{_currentPath}{(_dirty ? " *" : string.Empty)}";
	}

	private void SetStatus(string msg) {
		if (_statusLabel != null) _statusLabel.text = msg ?? string.Empty;
	}

	private void HandleOperationError(string volumeId, string error) {
		if (_root != null && string.Equals(volumeId, _volumeId, StringComparison.OrdinalIgnoreCase)) {
			SetStatus(error);
		}
	}
}
