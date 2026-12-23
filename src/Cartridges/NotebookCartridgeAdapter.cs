// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

extern alias DD;

using System.Collections.Generic;
using Bureaucracy.Core;
using Bureaucracy.Hardware;
using Bureaucracy.OS;
using Bureaucracy.Storage;
using DD::DelightfulDiegetics.Api;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.Cartridges;

/// <summary>
/// Handheld Tablet screen adapter for <see cref="NotebookCartridge"/> (<c>CartridgeNotebook</c>):
/// a self-contained 64 KB Markdown and checklist binder backed by sidecar VFS and lazy loading.
/// </summary>
public sealed class NotebookCartridgeAdapter : IDiegeticCartridgeCallbacks {
	private readonly NotebookCartridge _notebook;
	private ScrollRect _scrollView;
	private GameObject _listPage;
	private GameObject _editPage;
	private RectTransform _listContent;
	private TextMeshProUGUI _quotaLabel;
	private TextMeshProUGUI _noteTitleLabel;
	private ScreenInlineInput _editor;
	private TextMeshProUGUI _statusLabel;

	private string _activePath = string.Empty;
	private string _lastListSig = string.Empty;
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
		BuildListPage(content);
		BuildEditPage(content);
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
		if (_notebook == null || _listPage == null || !_listPage.activeSelf) return;
		VfsDirectoryListing listing = VfsClientCache.GetOrRequestDirectory(_notebook.VolumeId, VfsQuotas.NotebookCartridgeBytes, "/");
		if (listing == null) {
			if (_quotaLabel != null) _quotaLabel.text = "Loading...";
			return;
		}
		if (_quotaLabel != null) _quotaLabel.text = $"{RadioTransferModel.FormatBytes(listing.UsedBytes)} / 64 KB";
		string sig = $"{listing.Revision}|{listing.Entries.Count}";
		if (sig == _lastListSig) return;
		_lastListSig = sig;
		PopulateNoteList(listing.Entries);
	}

	/// <inheritdoc />
	public bool HandleScroll(Vector2 scrollDelta) =>
		_listPage != null && _listPage.activeSelf && BureaucracyUiHelpers.HandleTabletScroll(_scrollView, scrollDelta);

	/// <inheritdoc />
	public void Cleanup() {
		_cleanedUp = true;
		_loadToken++;
		VfsClientCache.OnOperationError -= HandleOperationError;
		_editor?.Blur();
	}

	private void BuildListPage(RectTransform content) {
		_listPage = BureaucracyUiHelpers.CreatePage(content, "NotebookListPage");
		GameObject header = BureaucracyUiHelpers.CreateRow(_listPage.transform, "NbHeader", height: 26f);
		BureaucracyUiHelpers.CreateLabel(header.transform, "NOTEBOOK", 13f, accent: true, bold: true, flexWidth: true);
		_quotaLabel = BureaucracyUiHelpers.CreateLabel(header.transform, "0 / 64 KB", 11f, muted: true);
		BureaucracyUiHelpers.CreateBtn(header.transform, "+Note", OnCreateNoteClicked, width: 54f);
		(_scrollView, _listContent, _) = BureaucracyUiHelpers.CreateScrollList(_listPage.transform);
	}

	private void BuildEditPage(RectTransform content) {
		_editPage = BureaucracyUiHelpers.CreatePage(content, "NotebookEditPage");
		GameObject bar = BureaucracyUiHelpers.CreateRow(_editPage.transform, "NbEditBar", height: 26f);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "Back", ShowListPage, width: 46f);
		_noteTitleLabel = BureaucracyUiHelpers.CreateLabel(bar.transform, string.Empty, 12f, bold: true, flexWidth: true);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "Save", OnSaveNoteClicked, width: 46f);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "Del", OnDeleteNoteClicked, width: 38f);

		_editor = BureaucracyUiHelpers.CreateInput(
			_editPage.transform, "# Note\n- [ ] Item", string.Empty,
			height: -1f, fontSize: 12.5f, unlockCursor: true, focusValidator: IsTabletActive, multiLine: true, markdown: true);
		_statusLabel = BureaucracyUiHelpers.CreateLabel(_editPage.transform, string.Empty, 10.5f, muted: true);
	}

	private void PopulateNoteList(List<VfsEntryInfo> entries) {
		BureaucracyUiHelpers.ClearChildren(_listContent);
		if (entries.Count == 0) {
			BureaucracyUiHelpers.CreateLabel(_listContent, "No notes.", 11.5f, muted: true);
			return;
		}
		for (int i = 0; i < entries.Count; i++) {
			VfsEntryInfo entry = entries[i];
			if (!entry.IsDirectory) {
				BureaucracyUiHelpers.CreateListRow(_listContent, entry.Name, () => OpenNote(entry.FullPath), RadioTransferModel.FormatBytes(entry.SizeBytes), false, 28f);
			}
		}
	}

	private void OnCreateNoteClicked() {
		BureaucracyUiHelpers.PromptText("New Tablet Note", "checklist.md", string.Empty, rawName => {
			if (!VfsPathHelper.TryResolveFilePath(rawName, ".md", "/", out string path, out string pathErr)) {
				if (_statusLabel != null) _statusLabel.text = pathErr;
				return;
			}
			string leaf = VfsPathHelper.GetLeafName(path);
			VfsResult res = VfsClientCache.WriteFile(_notebook.VolumeId, VfsQuotas.NotebookCartridgeBytes, path, "# " + leaf + "\n");
			if (res.Ok) {
				OpenNote(path, fallbackToListIfMissing: false);
			} else if (_statusLabel != null) {
				_statusLabel.text = res.Error;
			}
		});
	}

	private void OpenNote(string path, bool fallbackToListIfMissing = false) {
		_activePath = path;
		_notebook.LastNotePath = path;
		_noteTitleLabel.text = VfsPathHelper.GetLeafName(path);
		_statusLabel.text = "Loading...";
		_listPage.SetActive(false);
		_editPage.SetActive(true);
		int token = ++_loadToken;
		VfsClientCache.RequestFile(_notebook.VolumeId, VfsQuotas.NotebookCartridgeBytes, path, (_, found, body) => {
			if (_cleanedUp || token != _loadToken || _editPage == null) return;
			if (!found && fallbackToListIfMissing) {
				ShowListPage();
				return;
			}
			_editor.SetValue(found ? body : string.Empty);
			_statusLabel.text = found ? "Loaded" : "Empty";
		});
	}

	private void OnSaveNoteClicked() {
		if (string.IsNullOrEmpty(_activePath)) return;
		VfsResult res = VfsClientCache.WriteFile(_notebook.VolumeId, VfsQuotas.NotebookCartridgeBytes, _activePath, _editor.Value ?? string.Empty);
		_statusLabel.text = res.Ok ? "Saved" : res.Error;
	}

	private void OnDeleteNoteClicked() {
		if (string.IsNullOrEmpty(_activePath)) return;
		string target = _activePath;
		BureaucracyUiHelpers.PromptConfirm("Delete Note", $"Delete {VfsPathHelper.GetLeafName(target)}?", "Delete", () => {
			VfsResult res = VfsClientCache.Mutate(VfsMutationKind.Delete, _notebook.VolumeId, VfsQuotas.NotebookCartridgeBytes, target);
			if (res.Ok) {
				ShowListPage();
			} else if (_statusLabel != null) {
				_statusLabel.text = res.Error;
			}
		});
	}

	private void ShowListPage() {
		_loadToken++;
		_activePath = string.Empty;
		if (_notebook != null) _notebook.LastNotePath = string.Empty;
		_editor?.Blur();
		_editPage.SetActive(false);
		_listPage.SetActive(true);
		_lastListSig = string.Empty;
		Refresh();
	}

	private void HandleOperationError(string volumeId, string error) {
		if (_cleanedUp || _notebook == null) return;
		if (!string.Equals(volumeId, _notebook.VolumeId, System.StringComparison.OrdinalIgnoreCase)) return;
		if (_statusLabel != null) _statusLabel.text = error;
	}

	private bool IsTabletActive() =>
		_notebook != null && _notebook.Tablet != null && _notebook.Tablet.OnOff && _notebook.Tablet.Powered;
}
