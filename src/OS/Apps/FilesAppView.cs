// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Assets.Scripts.Objects.Items;
using Bureaucracy.Core;
using Bureaucracy.Networking;
using Bureaucracy.Storage;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS.Apps;

/// <summary>
/// Built-in VFS File Manager and Data Disk Formatter supporting nested directories on
/// <c>C:</c> (internal 512 KB) and <c>D:</c> (formatted vanilla Data Disk, 128 KB).
/// </summary>
internal sealed class FilesAppView : IPcAppView {
	private readonly PcOsContext _ctx;
	private readonly GameObject _root;
	private readonly Button _driveCBtn;
	private readonly Button _driveDBtn;
	private readonly GameObject _unformattedBanner;
	private readonly GameObject _diskUtilRow;
	private readonly TextMeshProUGUI _pathLabel;
	private readonly TextMeshProUGUI _quotaLabel;
	private readonly RectTransform _listContent;
	private readonly TextMeshProUGUI _statusLabel;

	private bool _onDiskDrive;
	private string _currentDir = "/";
	private string _selectedPath = string.Empty;
	private bool _selectedIsDir;
	private string _lastRenderSig = string.Empty;

	public string AppId => PcAppIds.Files;
	public string Title => "Files";
	public GameObject Root => _root;

	public FilesAppView(RectTransform stage, PcOsContext ctx) {
		_ctx = ctx;
		_root = BureaucracyUiHelpers.CreatePage(stage, "FilesApp");

		GameObject driveRow = BureaucracyUiHelpers.CreateRow(_root.transform, "DriveRow", height: 28f, spacing: 5f);
		_driveCBtn = BureaucracyUiHelpers.CreateBtn(driveRow.transform, "C: Local", () => SelectDrive(false), width: 82f, height: 26f);
		_driveDBtn = BureaucracyUiHelpers.CreateBtn(driveRow.transform, "D: Disk", () => SelectDrive(true), width: 100f, height: 26f);
		BureaucracyUiHelpers.CreateBtn(driveRow.transform, "Up", NavigateUp, width: 40f, height: 26f);
		BureaucracyUiHelpers.CreateBtn(driveRow.transform, "+Dir", OnNewFolderClicked, width: 48f, height: 26f);
		BureaucracyUiHelpers.CreateBtn(driveRow.transform, "+Note", () => CreateFilePrompt("New Note", "notes.md", ".md", "# New Note\n"), width: 54f, height: 26f);
		BureaucracyUiHelpers.CreateBtn(driveRow.transform, "+Sheet", () => CreateFilePrompt("New Sheet", "budget.csv", ".csv", "Item,Value\n"), width: 58f, height: 26f);

		_unformattedBanner = BureaucracyUiHelpers.CreateRow(_root.transform, "FormatBanner", height: 28f, spacing: 6f);
		BureaucracyUiHelpers.CreateLabel(_unformattedBanner.transform, "Unformatted disk", 12f, accent: true, bold: true, flexWidth: true);
		BureaucracyUiHelpers.CreateBtn(_unformattedBanner.transform, "Format Disk", OnFormatDiskClicked, width: 96f, height: 26f);

		_diskUtilRow = BureaucracyUiHelpers.CreateRow(_root.transform, "DiskUtilRow", height: 24f, spacing: 4f);
		BureaucracyUiHelpers.CreateBtn(_diskUtilRow.transform, "Relabel", OnRelabelDiskClicked, width: 64f, height: 22f);
		BureaucracyUiHelpers.CreateBtn(_diskUtilRow.transform, "Wipe", OnWipeDiskClicked, width: 52f, height: 22f);
		BureaucracyUiHelpers.CreateBtn(_diskUtilRow.transform, "Unformat", OnUnformatDiskClicked, width: 72f, height: 22f);

		GameObject infoRow = BureaucracyUiHelpers.CreateRow(_root.transform, "PathRow", height: 20f, spacing: 6f);
		_pathLabel = BureaucracyUiHelpers.CreateLabel(infoRow.transform, "C:/", 12f, bold: true, flexWidth: true);
		_quotaLabel = BureaucracyUiHelpers.CreateLabel(infoRow.transform, "0 / 512 KB", 11f, muted: true);

		(_, _listContent, _) = BureaucracyUiHelpers.CreateScrollList(_root.transform);

		GameObject actionRow = BureaucracyUiHelpers.CreateRow(_root.transform, "FileActions", height: 26f, spacing: 4f);
		BureaucracyUiHelpers.CreateBtn(actionRow.transform, "Open", OnOpenSelected, width: 56f);
		BureaucracyUiHelpers.CreateBtn(actionRow.transform, "Copy C/D", OnCopyAcrossDrives, width: 74f);
		BureaucracyUiHelpers.CreateBtn(actionRow.transform, "Rename", OnRenameSelected, width: 64f);
		BureaucracyUiHelpers.CreateBtn(actionRow.transform, "Delete", OnDeleteSelected, width: 60f);

		_statusLabel = BureaucracyUiHelpers.CreateLabel(_root.transform, string.Empty, 11f, muted: true);
		VfsClientCache.OnOperationError += HandleOperationError;
		Refresh();
	}

	public void Refresh() {
		bool hasFormatted = _ctx.TryGetMountedDisk(out _, out FormattedDiskInfo diskInfo);
		if (_onDiskDrive && !hasFormatted) {
			_onDiskDrive = false;
			_currentDir = "/";
			_selectedPath = string.Empty;
		}
		_unformattedBanner.SetActive(_ctx.GetUnformattedDisk() != null);
		_diskUtilRow.SetActive(_onDiskDrive && hasFormatted);
		_driveDBtn.interactable = hasFormatted;
		BureaucracyUiHelpers.SetBtnLabel(_driveDBtn, hasFormatted ? $"D: {diskInfo.Label}" : "D: (None)");
		BureaucracyUiHelpers.SetBtnActive(_driveCBtn, !_onDiskDrive);
		BureaucracyUiHelpers.SetBtnActive(_driveDBtn, _onDiskDrive);

		string volumeId = GetActiveVolumeId(out int quotaBytes);
		_pathLabel.text = $"{(_onDiskDrive ? "D:" : "C:")}{_currentDir}";

		VfsDirectoryListing listing = VfsClientCache.GetOrRequestDirectory(volumeId, quotaBytes, _currentDir);
		if (listing == null) {
			_quotaLabel.text = "Loading...";
			return;
		}
		_quotaLabel.text = $"{RadioTransferModel.FormatBytes(listing.UsedBytes)} / {quotaBytes / 1024} KB";
		string sig = $"{volumeId}|{_currentDir}|{listing.Revision}|{_selectedPath}|{listing.Entries.Count}";
		if (sig == _lastRenderSig) return;
		_lastRenderSig = sig;
		PopulateList(listing.Entries);
	}

	public void OnDeactivated() { }
	public void OnViewportResized(Vector2 virtualSize) { }
	public void OpenFile(string volumeId, int quotaBytes, string path) { }
	public void Dispose() => VfsClientCache.OnOperationError -= HandleOperationError;

	private void PopulateList(List<VfsEntryInfo> entries) {
		BureaucracyUiHelpers.ClearChildren(_listContent);
		if (entries.Count == 0) {
			BureaucracyUiHelpers.CreateLabel(_listContent, "(Empty folder)", 12f, muted: true);
			return;
		}
		for (int i = 0; i < entries.Count; i++) {
			VfsEntryInfo entry = entries[i];
			string prefix = entry.IsDirectory ? "[DIR] " : "      ";
			string sizeTag = entry.IsDirectory ? null : RadioTransferModel.FormatBytes(entry.SizeBytes);
			bool sel = string.Equals(_selectedPath, entry.FullPath, StringComparison.OrdinalIgnoreCase);
			BureaucracyUiHelpers.CreateListRow(_listContent, prefix + entry.Name, () => OnEntryClicked(entry), sizeTag, sel);
		}
	}

	private void OnEntryClicked(VfsEntryInfo entry) {
		if (string.Equals(_selectedPath, entry.FullPath, StringComparison.OrdinalIgnoreCase)) {
			OpenEntry(entry.FullPath, entry.IsDirectory);
			return;
		}
		_selectedPath = entry.FullPath;
		_selectedIsDir = entry.IsDirectory;
		_lastRenderSig = string.Empty;
		Refresh();
	}

	private void OpenEntry(string fullPath, bool isDir) {
		if (isDir) {
			_currentDir = fullPath;
			_selectedPath = string.Empty;
			_lastRenderSig = string.Empty;
			Refresh();
			return;
		}
		string volId = GetActiveVolumeId(out int quota);
		_ctx.OpenFileInApp?.Invoke(volId, quota, fullPath);
	}

	private void SelectDrive(bool disk) {
		_onDiskDrive = disk;
		_currentDir = "/";
		_selectedPath = string.Empty;
		_lastRenderSig = string.Empty;
		Refresh();
	}

	private void NavigateUp() {
		if (_currentDir == "/") return;
		_currentDir = VfsPathHelper.GetParentDirectory(_currentDir);
		_selectedPath = string.Empty;
		_lastRenderSig = string.Empty;
		Refresh();
	}

	private void OnNewFolderClicked() {
		string volId = GetActiveVolumeId(out int quota);
		FilesDiskActions.PromptNewFolder(_ctx, volId, quota, _currentDir, SetStatus);
	}

	private void CreateFilePrompt(string title, string placeholder, string defaultExt, string initialBody) {
		string volId = GetActiveVolumeId(out int quota);
		FilesDiskActions.PromptNewFile(_ctx, title, placeholder, defaultExt, initialBody, volId, quota, _currentDir, SetStatus);
	}

	private void OnOpenSelected() {
		if (!string.IsNullOrEmpty(_selectedPath)) OpenEntry(_selectedPath, _selectedIsDir);
	}

	private void OnCopyAcrossDrives() {
		if (string.IsNullOrEmpty(_selectedPath) || _selectedIsDir) {
			SetStatus("Select a file to copy.");
			return;
		}
		FilesDiskActions.CopyAcrossDrives(_ctx, _onDiskDrive, _selectedPath, SetStatus);
	}

	private void OnRenameSelected() {
		if (string.IsNullOrEmpty(_selectedPath)) return;
		string volId = GetActiveVolumeId(out int quota);
		FilesDiskActions.PromptRename(_ctx, volId, quota, _selectedPath, newPath => _selectedPath = newPath, SetStatus);
	}

	private void OnDeleteSelected() {
		if (string.IsNullOrEmpty(_selectedPath)) return;
		string volId = GetActiveVolumeId(out int quota);
		FilesDiskActions.PromptDelete(_ctx, volId, quota, _selectedPath, () => _selectedPath = string.Empty, SetStatus);
	}

	private void OnFormatDiskClicked() => FilesDiskActions.PromptFormat(_ctx, SetStatus);
	private void OnRelabelDiskClicked() => FilesDiskActions.PromptRelabel(_ctx, SetStatus);
	private void OnWipeDiskClicked() => FilesDiskActions.PromptWipe(_ctx, () => { _currentDir = "/"; _selectedPath = string.Empty; SetStatus("Disk wiped."); });
	private void OnUnformatDiskClicked() => FilesDiskActions.PromptUnformat(_ctx, () => { _onDiskDrive = false; _currentDir = "/"; _selectedPath = string.Empty; SetStatus("Disk unformatted."); });

	private string GetActiveVolumeId(out int quotaBytes) {
		if (_onDiskDrive && _ctx.TryGetMountedDisk(out _, out FormattedDiskInfo diskInfo)) {
			quotaBytes = VfsQuotas.DataDiskBytes;
			return diskInfo.VolumeId;
		}
		quotaBytes = VfsQuotas.PcInternalBytes;
		return _ctx.Board.VolumeId;
	}

	private void SetStatus(string msg) {
		if (_statusLabel != null) _statusLabel.text = msg ?? string.Empty;
		_lastRenderSig = string.Empty;
	}

	private void HandleOperationError(string volumeId, string error) {
		if (_root == null) return;
		string activeVol = GetActiveVolumeId(out _);
		if (string.Equals(volumeId, activeVol, StringComparison.OrdinalIgnoreCase)) {
			SetStatus(error);
		}
	}
}

/// <summary>File CRUD and Data Disk formatting/copy prompts for <see cref="FilesAppView"/>.</summary>
internal static class FilesDiskActions {
	public static void PromptNewFolder(PcOsContext ctx, string volId, int quota, string currentDir, Action<string> onStatus) {
		ctx.PromptText("New Folder", "Folder name", string.Empty, name => {
			if (!VfsPathHelper.IsValidSegment(name, out string err)) {
				onStatus(err);
				return;
			}
			VfsResult res = VfsClientCache.Mutate(VfsMutationKind.CreateDirectory, volId, quota, VfsPathHelper.Combine(currentDir, name));
			onStatus(res.Ok ? $"Created folder {name}" : res.Error);
		});
	}

	public static void PromptNewFile(PcOsContext ctx, string title, string placeholder, string defaultExt, string initialBody, string volId, int quota, string currentDir, Action<string> onStatus) {
		ctx.PromptText(title, placeholder, string.Empty, rawName => {
			if (!VfsPathHelper.TryResolveFilePath(rawName, defaultExt, currentDir, out string path, out string err)) {
				onStatus(err);
				return;
			}
			VfsResult res = VfsClientCache.WriteFile(volId, quota, path, initialBody);
			onStatus(res.Ok ? $"Created {VfsPathHelper.GetLeafName(path)}" : res.Error);
			if (res.Ok) ctx.OpenFileInApp?.Invoke(volId, quota, path);
		});
	}

	public static void PromptRename(PcOsContext ctx, string volId, int quota, string selectedPath, Action<string> onRenamed, Action<string> onStatus) {
		string oldLeaf = VfsPathHelper.GetLeafName(selectedPath);
		ctx.PromptText("Rename", "New name", oldLeaf, newLeaf => {
			if (!VfsPathHelper.IsValidSegment(newLeaf, out string err)) {
				onStatus(err);
				return;
			}
			string newPath = VfsPathHelper.Combine(VfsPathHelper.GetParentDirectory(selectedPath), newLeaf);
			VfsResult res = VfsClientCache.Mutate(VfsMutationKind.Move, volId, quota, selectedPath, newPath);
			onStatus(res.Ok ? $"Renamed to {newLeaf}" : res.Error);
			if (res.Ok) onRenamed(newPath);
		});
	}

	public static void PromptDelete(PcOsContext ctx, string volId, int quota, string target, Action onDeleted, Action<string> onStatus) {
		ctx.PromptConfirm("Delete", $"Delete {target}?", "Delete", () => {
			VfsResult res = VfsClientCache.Mutate(VfsMutationKind.Delete, volId, quota, target);
			onStatus(res.Ok ? $"Deleted {VfsPathHelper.GetLeafName(target)}" : res.Error);
			if (res.Ok) onDeleted();
		});
	}

	public static void CopyAcrossDrives(PcOsContext ctx, bool fromDisk, string selectedPath, Action<string> onStatus) {
		if (!ctx.TryGetMountedDisk(out _, out FormattedDiskInfo diskInfo)) {
			onStatus("No formatted disk.");
			return;
		}
		string srcVol = fromDisk ? diskInfo.VolumeId : ctx.Board.VolumeId;
		int srcQuota = fromDisk ? VfsQuotas.DataDiskBytes : VfsQuotas.PcInternalBytes;
		string dstVol = fromDisk ? ctx.Board.VolumeId : diskInfo.VolumeId;
		int dstQuota = fromDisk ? VfsQuotas.PcInternalBytes : VfsQuotas.DataDiskBytes;
		string dstPath = VfsPathHelper.Combine(string.Empty, VfsPathHelper.GetLeafName(selectedPath));
		VfsResult res = VfsClientCache.Mutate(VfsMutationKind.CopyToVolume, srcVol, srcQuota, selectedPath, dstPath, dstVol, dstQuota);
		string driveLabel = fromDisk ? "C:" : "D:";
		onStatus(res.Ok ? $"Copied to {driveLabel}{dstPath}" : res.Error);
	}
	public static void PromptFormat(PcOsContext ctx, Action<string> onStatus) {
		DataDisk disk = ctx.GetUnformattedDisk();
		if (disk == null) return;
		ctx.PromptText("Format Disk", "Label", "DATA_DISK", label => {
			BureaucracyNetwork.RequestDiskFormat(disk.ReferenceId, format: true, wipeContents: true, label);
			onStatus($"Formatted as {VfsPathHelper.SanitiseVolumeLabel(label)}");
		});
	}

	public static void PromptRelabel(PcOsContext ctx, Action<string> onStatus) {
		if (!ctx.TryGetMountedDisk(out DataDisk disk, out FormattedDiskInfo info)) return;
		ctx.PromptText("Relabel Data Disk", "New label", info.Label, label => {
			BureaucracyNetwork.RequestDiskFormat(disk.ReferenceId, format: true, wipeContents: false, label);
			onStatus($"Relabelled disk to {VfsPathHelper.SanitiseVolumeLabel(label)}");
		});
	}

	public static void PromptWipe(PcOsContext ctx, Action onDone) {
		if (!ctx.TryGetMountedDisk(out DataDisk disk, out FormattedDiskInfo info)) return;
		ctx.PromptConfirm("Wipe Data Disk", $"Erase all files on {info.Label}?", "Wipe", () => {
			BureaucracyNetwork.RequestDiskFormat(disk.ReferenceId, format: true, wipeContents: true, info.Label);
			onDone();
		});
	}

	public static void PromptUnformat(PcOsContext ctx, Action onDone) {
		if (!ctx.TryGetMountedDisk(out DataDisk disk, out FormattedDiskInfo info)) return;
		ctx.PromptConfirm("Unformat Disk", $"Erase {info.Label} and restore standard config disk?", "Unformat", () => {
			BureaucracyNetwork.RequestDiskFormat(disk.ReferenceId, format: false, wipeContents: true, string.Empty);
			onDone();
		});
	}
}
