// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Assets.Scripts.Objects.Items;
using Bureaucracy.Core;
using Bureaucracy.Networking;
using Bureaucracy.Storage;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS.Apps;

internal readonly struct FilesAppWidgets {
	public readonly GameObject Root;
	public readonly Button DriveCBtn;
	public readonly Button DriveDBtn;
	public readonly Button UpBtn;
	public readonly ScreenBreadcrumbBar Breadcrumbs;
	public readonly GameObject UnformattedBanner;
	public readonly RectTransform ListContent;
	public readonly ScreenGauge QuotaGauge;
	public readonly TextMeshProUGUI QuotaLabel;
	public readonly FilesPreviewPane PreviewPane;
	public readonly TextMeshProUGUI SummaryLabel;
	public readonly TextMeshProUGUI StatusLabel;

	public FilesAppWidgets(
		GameObject root,
		Button driveCBtn,
		Button driveDBtn,
		Button upBtn,
		ScreenBreadcrumbBar breadcrumbs,
		GameObject unformattedBanner,
		RectTransform listContent,
		ScreenGauge quotaGauge,
		TextMeshProUGUI quotaLabel,
		FilesPreviewPane previewPane,
		TextMeshProUGUI summaryLabel,
		TextMeshProUGUI statusLabel
	) {
		Root = root;
		DriveCBtn = driveCBtn;
		DriveDBtn = driveDBtn;
		UpBtn = upBtn;
		Breadcrumbs = breadcrumbs;
		UnformattedBanner = unformattedBanner;
		ListContent = listContent;
		QuotaGauge = quotaGauge;
		QuotaLabel = quotaLabel;
		PreviewPane = previewPane;
		SummaryLabel = summaryLabel;
		StatusLabel = statusLabel;
	}
}

/// <summary>Builds the address bar and unformatted Data Disk banner for <see cref="FilesAppView"/>.</summary>
internal static class FilesAddressBarBuilder {
	public static (Button DriveC, Button DriveD, Button Up, ScreenBreadcrumbBar Breadcrumbs) BuildAddressBar(
		Transform parent,
		Action<bool> onSelectDrive,
		Action onUp,
		Action onNewFolder,
		Action onNewNote
	) {
		GameObject bar = BureaucracyUiHelpers.CreateRow(parent, "FilesAddressBar", height: 26f, spacing: 4f);
		Button driveC = BureaucracyUiHelpers.CreateIconLabelBtn(bar.transform, "C:", BureaucracyIcons.Harddisk, () => onSelectDrive(false), width: 46f, height: 25f, fontSize: 10.5f);
		Button driveD = BureaucracyUiHelpers.CreateIconLabelBtn(bar.transform, "D: None", BureaucracyIcons.Floppy, () => onSelectDrive(true), width: 80f, height: 25f, fontSize: 10.5f);
		Button upBtn = BureaucracyUiHelpers.CreateIconBtn(bar.transform, "UpBtn", BureaucracyIcons.ArrowUp, onUp, size: 25f);
		ScreenBreadcrumbBar breadcrumbs = ScreenBreadcrumbBar.Create(bar.transform, height: 25f, minWidth: 70f);
		BureaucracyUiHelpers.CreateIconBtn(bar.transform, "NewDirBtn", BureaucracyIcons.FolderPlus, onNewFolder, size: 25f);
		BureaucracyUiHelpers.CreateIconBtn(bar.transform, "NewNoteBtn", BureaucracyIcons.FilePlus, onNewNote, size: 25f);
		return (driveC, driveD, upBtn, breadcrumbs);
	}

	public static GameObject BuildUnformattedBanner(Transform parent, Action onFormat) {
		GameObject banner = UiPrimitives.CreateChild(
			parent, "FormatBanner", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
		UiPrimitives.ConfigureSlicedImage(banner.GetComponent<Image>(), ScreenAssets.FlatFill, ScreenTheme.WellFill, raycastTarget: false);
		UiPrimitives.ConfigureHorizontalLayout(
			banner.GetComponent<HorizontalLayoutGroup>(), spacing: 6f, padding: new RectOffset(8, 6, 3, 3), expandHeight: false, alignment: TextAnchor.MiddleLeft);
		UiPrimitives.SetFixedHeight(banner.GetComponent<LayoutElement>(), 28f, flexibleWidth: 1f);

		UiPrimitives.CreateInlineIcon(banner.transform, "DiskIcon", BureaucracyIcons.Floppy, 14f, ScreenTheme.VariantWarning);
		TextMeshProUGUI msg = UiPrimitives.CreateLabel(banner.transform, "Unformatted Data Disk inserted", 11.5f, ScreenTheme.VariantWarning, FontStyles.Bold);
		msg.enableWordWrapping = false;
		msg.raycastTarget = false;
		msg.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
		BureaucracyUiHelpers.CreateBtn(banner.transform, "Format Disk", onFormat, width: 104f, height: 22f, variant: ScreenVariant.Light, fontSize: 10.5f);
		banner.SetActive(false);
		return banner;
	}
}

/// <summary>Static layout builder for <see cref="FilesAppView"/>.</summary>
internal static class FilesAppLayoutBuilder {
	public static FilesAppWidgets Build(
		RectTransform stage,
		Action<bool> onSelectDrive,
		Action onUp,
		Action onNewFolder,
		Action onNewNote,
		Action onFormat,
		Action onOpen,
		Action onCopy,
		Action onRename,
		Action onDelete,
		Action onRelabel,
		Action onWipe,
		Action onUnformat
	) {
		GameObject root = BureaucracyUiHelpers.CreatePage(stage, "FilesApp", spacing: 5f);
		var (driveC, driveD, upBtn, breadcrumbs) = FilesAddressBarBuilder.BuildAddressBar(root.transform, onSelectDrive, onUp, onNewFolder, onNewNote);
		GameObject banner = FilesAddressBarBuilder.BuildUnformattedBanner(root.transform, onFormat);

		var (leftPanel, rightPanel) = ScreenLayoutBuilder.CreateSplitPane(
			root.transform,
			name: "FilesSplit",
			leftWeight: 0.48f,
			leftMinWidth: 190f,
			leftPreferredWidth: 250f,
			rightMinWidth: 200f,
			rightPreferredWidth: 270f,
			panePadding: 7,
			paneSpacing: 5f,
			gap: 6f
		);

		(_, RectTransform listContent, _) = BureaucracyUiHelpers.CreateScrollList(leftPanel, height: -1f, showStepButtons: false, itemSpacing: 2f, showFrame: false);
		var (summaryLabel, quotaGauge, quotaLabel) = BuildLeftFooter(leftPanel);

		FilesPreviewPane previewPane = new(
			rightPanel, onOpen, onCopy, onRename, onDelete, onRelabel, onWipe, onUnformat);
		TextMeshProUGUI statusLabel = BuildStatusFooter(rightPanel);

		return new FilesAppWidgets(
			root, driveC, driveD, upBtn, breadcrumbs, banner, listContent,
			quotaGauge, quotaLabel, previewPane, summaryLabel, statusLabel);
	}

	private static (TextMeshProUGUI Summary, ScreenGauge Gauge, TextMeshProUGUI Label) BuildLeftFooter(Transform parent) {
		GameObject row = BureaucracyUiHelpers.CreateRow(parent, "QuotaMetaRow", height: 15f, spacing: 6f);
		TextMeshProUGUI summary = BureaucracyUiHelpers.CreateLabel(row.transform, string.Empty, 10f, muted: true, flexWidth: true);
		TextMeshProUGUI label = BureaucracyUiHelpers.CreateLabel(row.transform, "0 B / 512 KB", 10f, muted: true, bold: true);
		label.alignment = TextAlignmentOptions.MidlineRight;
		label.enableWordWrapping = false;
		LayoutElement le = label.gameObject.AddComponent<LayoutElement>();
		le.minWidth = 80f;
		le.preferredWidth = 86f;

		ScreenGauge gauge = ScreenDisplayBuilder.CreateGauge(parent, initialValue: 0f, variant: ScreenVariant.Info, vertical: false, thickness: 5f);
		return (summary, gauge, label);
	}

	private static TextMeshProUGUI BuildStatusFooter(Transform parent) {
		TextMeshProUGUI status = BureaucracyUiHelpers.CreateLabel(parent, string.Empty, 10f, muted: true);
		status.alignment = TextAlignmentOptions.MidlineRight;
		status.enableWordWrapping = false;
		status.overflowMode = TextOverflowModes.Ellipsis;
		UiPrimitives.SetFixedHeight(status.gameObject.AddComponent<LayoutElement>(), 15f, flexibleWidth: 1f);
		status.gameObject.SetActive(false);
		return status;
	}
}

/// <summary>Updates drive-bar state and quota gauge readouts for <see cref="FilesAppView"/>.</summary>
internal static class FilesChromeUpdater {
	public static void SetLoading(TextMeshProUGUI label) =>
		UiPrimitives.SetTextIfChanged(label, "Loading...");

	public static void UpdateQuotaDisplay(ScreenGauge gauge, TextMeshProUGUI label, int usedBytes, int quotaBytes) {
		float ratio = quotaBytes > 0 ? Mathf.Clamp01(usedBytes / (float)quotaBytes) : 0f;
		gauge?.SetValue(ratio, ratio > 0.85f ? ScreenVariant.Warning : ScreenVariant.Info);
		UiPrimitives.SetTextIfChanged(label, $"{VfsPathHelper.FormatBytes(usedBytes)} / {quotaBytes / 1024} KB");
	}

	public static void UpdateDriveChrome(
		FilesAppWidgets ui,
		bool onDiskDrive,
		bool hasFormatted,
		string diskLabel,
		bool hasUnformatted,
		bool canGoUp
	) {
		ui.UnformattedBanner.SetActive(hasUnformatted);
		ui.PreviewPane.UpdateDiskUtilities(onDiskDrive && hasFormatted);
		ui.DriveDBtn.interactable = hasFormatted;
		string shortLabel = diskLabel != null && diskLabel.Length > 10 ? $"{diskLabel.Substring(0, 9)}.." : diskLabel;
		BureaucracyUiHelpers.SetBtnLabel(ui.DriveDBtn, hasFormatted ? $"D:{shortLabel}" : "D: None");
		BureaucracyUiHelpers.SetBtnActive(ui.DriveCBtn, !onDiskDrive);
		BureaucracyUiHelpers.SetBtnActive(ui.DriveDBtn, onDiskDrive);
		ui.UpBtn.interactable = canGoUp;
	}
}

/// <summary>Populates icon directory rows and empty-state graphics for <see cref="FilesAppView"/>.</summary>
internal static class FilesListRenderer {
	private static readonly Color FolderIconTint = UiTheme.Rgb(236, 184, 72);

	public static VfsEntryInfo FindSelectedEntry(List<VfsEntryInfo> entries, ref string selectedPath) {
		if (string.IsNullOrEmpty(selectedPath)) return null;
		for (int i = 0; i < entries.Count; i++) {
			if (string.Equals(entries[i].FullPath, selectedPath, StringComparison.OrdinalIgnoreCase)) {
				return entries[i];
			}
		}
		selectedPath = string.Empty;
		return null;
	}

	public static string Populate(
		RectTransform listContent,
		string currentDir,
		string selectedPath,
		List<VfsEntryInfo> entries,
		Action onUp,
		Action<VfsEntryInfo> onEntryClicked
	) {
		BureaucracyUiHelpers.ClearChildren(listContent);
		int folders = 0;
		int files = 0;

		if (currentDir != "/") {
			BureaucracyUiHelpers.CreateListRow(
				listContent, "..", onUp, selected: false, height: 24f,
				icon: BureaucracyIcons.ArrowUp, iconColor: ScreenTheme.TextMuted);
		}

		if (entries.Count == 0 && currentDir == "/") {
			ScreenListBuilder.CreateEmptyState(listContent, "Empty folder", "Use + buttons above to add files", BureaucracyIcons.FolderOpen, 96f);
			return "Empty drive";
		}

		for (int i = 0; i < entries.Count; i++) {
			VfsEntryInfo entry = entries[i];
			if (entry.IsDirectory) folders++;
			else files++;
			bool sel = string.Equals(selectedPath, entry.FullPath, StringComparison.OrdinalIgnoreCase);
			Sprite icon = BureaucracyIcons.ForVfsEntry(entry.IsDirectory, entry.FullPath);
			Color iconTint = ResolveEntryTint(sel, entry.IsDirectory);
			string sizeTag = entry.IsDirectory ? null : VfsPathHelper.FormatBytes(entry.SizeBytes);
			BureaucracyUiHelpers.CreateListRow(
				listContent, entry.Name, () => onEntryClicked(entry),
				rightTag: sizeTag, selected: sel, height: 25f, icon: icon, iconColor: iconTint);
		}

		if (entries.Count == 0) {
			ScreenListBuilder.CreateEmptyState(listContent, "Empty folder", "Use + buttons above to add files", BureaucracyIcons.FolderOpen, 96f);
		}
		return FormatSummary(folders, files);
	}

	private static Color ResolveEntryTint(bool selected, bool isDirectory) {
		if (selected) return ScreenTheme.TextDark;
		return isDirectory ? FolderIconTint : ScreenTheme.TextMuted;
	}

	private static string FormatSummary(int folders, int files) {
		if (folders == 0 && files == 0) return "Empty folder";
		string fPart = folders == 1 ? "1 folder" : $"{folders} folders";
		string nPart = files == 1 ? "1 file" : $"{files} files";
		if (folders == 0) return nPart;
		if (files == 0) return fPart;
		return $"{fPart}, {nPart}";
	}
}

/// <summary>
/// Built-in VFS File Manager and Data Disk Formatter using Delightful Diegetics'
/// master-detail split-pane workstation browser pattern.
/// </summary>
internal sealed class FilesAppView : IPcAppView {
	private readonly PcOsContext _ctx;
	private readonly FilesAppWidgets _ui;

	private bool _onDiskDrive;
	private string _currentDir = "/";
	private string _selectedPath = string.Empty;
	private VfsEntryInfo _selectedEntry;
	private string _lastRenderSig = string.Empty;

	public string AppId => PcAppIds.Files;
	public string Title => "Files";
	public GameObject Root => _ui.Root;

	public FilesAppView(RectTransform stage, PcOsContext ctx) {
		_ctx = ctx;
		_ui = FilesAppLayoutBuilder.Build(
			stage,
			onSelectDrive: SelectDrive,
			onUp: NavigateUp,
			onNewFolder: OnNewFolderClicked,
			onNewNote: () => CreateFilePrompt("New Note", "notes.md", ".md", "# New Note\n"),
			onFormat: OnFormatDiskClicked,
			onOpen: OnOpenSelected,
			onCopy: OnCopyAcrossDrives,
			onRename: OnRenameSelected,
			onDelete: OnDeleteSelected,
			onRelabel: OnRelabelDiskClicked,
			onWipe: OnWipeDiskClicked,
			onUnformat: OnUnformatDiskClicked
		);
		VfsClientCache.OnOperationError += HandleOperationError;
		Refresh();
	}

	public void Refresh() {
		bool hasFormatted = _ctx.TryGetMountedDisk(out _, out FormattedDiskInfo diskInfo);
		if (_onDiskDrive && !hasFormatted) {
			_onDiskDrive = false;
			_currentDir = "/";
			ClearSelection();
		}

		FilesChromeUpdater.UpdateDriveChrome(
			_ui, _onDiskDrive, hasFormatted, diskInfo?.Label, _ctx.GetUnformattedDisk() != null, _currentDir != "/");

		_ui.Breadcrumbs.SetPath("/", _currentDir, NavigateToDir);

		string volumeId = GetActiveVolumeId(out int quotaBytes);
		VfsDirectoryListing listing = VfsClientCache.GetOrRequestDirectory(volumeId, quotaBytes, _currentDir);
		if (listing == null) {
			FilesChromeUpdater.SetLoading(_ui.QuotaLabel);
			_ui.PreviewPane.UpdateSelection(volumeId, quotaBytes, _onDiskDrive, hasFormatted, null);
			return;
		}

		FilesChromeUpdater.UpdateQuotaDisplay(_ui.QuotaGauge, _ui.QuotaLabel, listing.UsedBytes, quotaBytes);
		_selectedEntry = FilesListRenderer.FindSelectedEntry(listing.Entries, ref _selectedPath);

		string sig = $"{volumeId}|{_currentDir}|{listing.Revision}|{_selectedPath}|{listing.Entries.Count}";
		if (sig != _lastRenderSig) {
			_lastRenderSig = sig;
			_ui.SummaryLabel.text = FilesListRenderer.Populate(_ui.ListContent, _currentDir, _selectedPath, listing.Entries, NavigateUp, OnEntryClicked);
		}
		_ui.PreviewPane.UpdateSelection(volumeId, quotaBytes, _onDiskDrive, hasFormatted, _selectedEntry);
	}

	public void OnDeactivated() { }
	public void OnViewportResized(Vector2 virtualSize) { }
	public void OpenFile(string volumeId, int quotaBytes, string path) { }

	public void Dispose() {
		_ui.PreviewPane.Invalidate();
		VfsClientCache.OnOperationError -= HandleOperationError;
	}

	private void OnEntryClicked(VfsEntryInfo entry) {
		if (string.Equals(_selectedPath, entry.FullPath, StringComparison.OrdinalIgnoreCase)) {
			OpenEntry(entry.FullPath, entry.IsDirectory);
			return;
		}
		_selectedPath = entry.FullPath;
		_selectedEntry = entry;
		_lastRenderSig = string.Empty;
		Refresh();
	}

	private void OpenEntry(string fullPath, bool isDir) {
		if (isDir) {
			NavigateToDir(fullPath);
			return;
		}
		string volId = GetActiveVolumeId(out int quota);
		_ctx.OpenFileInApp?.Invoke(volId, quota, fullPath);
	}

	private void NavigateToDir(string dir) {
		_currentDir = string.IsNullOrEmpty(dir) ? "/" : dir;
		ClearSelection();
		Refresh();
	}

	private void SelectDrive(bool disk) {
		_onDiskDrive = disk;
		_currentDir = "/";
		ClearSelection();
		Refresh();
	}

	private void NavigateUp() {
		if (_currentDir == "/") return;
		NavigateToDir(VfsPathHelper.GetParentDirectory(_currentDir));
	}

	private void ClearSelection() {
		_selectedPath = string.Empty;
		_selectedEntry = null;
		_lastRenderSig = string.Empty;
		_ui.PreviewPane.Invalidate();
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
		if (_selectedEntry != null) OpenEntry(_selectedEntry.FullPath, _selectedEntry.IsDirectory);
	}

	private void OnCopyAcrossDrives() {
		if (_selectedEntry == null || _selectedEntry.IsDirectory) {
			SetStatus("Select a file to copy.");
			return;
		}
		FilesDiskActions.CopyAcrossDrives(_ctx, _onDiskDrive, _selectedEntry.FullPath, SetStatus);
	}

	private void OnRenameSelected() {
		if (_selectedEntry == null) return;
		string volId = GetActiveVolumeId(out int quota);
		FilesDiskActions.PromptRename(_ctx, volId, quota, _selectedEntry.FullPath, newPath => {
			_selectedPath = newPath;
			_ui.PreviewPane.Invalidate();
		}, SetStatus);
	}

	private void OnDeleteSelected() {
		if (_selectedEntry == null) return;
		string volId = GetActiveVolumeId(out int quota);
		FilesDiskActions.PromptDelete(_ctx, volId, quota, _selectedEntry.FullPath, ClearSelection, SetStatus);
	}

	private void OnFormatDiskClicked() => FilesDiskActions.PromptFormat(_ctx, SetStatus);
	private void OnRelabelDiskClicked() => FilesDiskActions.PromptRelabel(_ctx, SetStatus);
	private void OnWipeDiskClicked() => FilesDiskActions.PromptWipe(_ctx, () => { _currentDir = "/"; ClearSelection(); SetStatus("Disk wiped."); });
	private void OnUnformatDiskClicked() => FilesDiskActions.PromptUnformat(_ctx, () => { _onDiskDrive = false; _currentDir = "/"; ClearSelection(); SetStatus("Disk unformatted."); });

	private string GetActiveVolumeId(out int quotaBytes) {
		if (_onDiskDrive && _ctx.TryGetMountedDisk(out _, out FormattedDiskInfo diskInfo)) {
			quotaBytes = VfsQuotas.DataDiskBytes;
			return diskInfo.VolumeId;
		}
		quotaBytes = VfsQuotas.PcInternalBytes;
		return _ctx.Board.VolumeId;
	}

	private void SetStatus(string msg) {
		if (_ui.StatusLabel != null) {
			_ui.StatusLabel.text = msg ?? string.Empty;
			_ui.StatusLabel.gameObject.SetActive(!string.IsNullOrEmpty(msg));
		}
		_lastRenderSig = string.Empty;
	}

	private void HandleOperationError(string volumeId, string error) {
		if (_ui.Root == null) return;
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
