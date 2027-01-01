// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

extern alias DD;

using System;
using Bureaucracy.Core;
using Bureaucracy.Storage;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS.Apps;

/// <summary>
/// Right-hand inspector and live file preview pane for <see cref="FilesAppView"/>,
/// following Delightful Diegetics' master-detail workstation browser standard.
/// </summary>
internal sealed class FilesPreviewPane {
	private const int MaxPreviewChars = 3600;

	private readonly Image _icon;
	private readonly TextMeshProUGUI _titleLabel;
	private readonly TextMeshProUGUI _metaLabel;
	private readonly Button _openBtn;
	private readonly Button _copyBtn;
	private readonly Button _renameBtn;
	private readonly Button _deleteBtn;
	private readonly ScrollRect _previewScroll;
	private readonly TextMeshProUGUI _previewText;
	private readonly ScreenEmptyState _emptyState;
	private readonly GameObject _diskUtilRow;

	private string _lastSig = string.Empty;
	private int _loadToken;

	public FilesPreviewPane(
		RectTransform rightPanel,
		Action onOpen,
		Action onCopy,
		Action onRename,
		Action onDelete,
		Action onRelabel,
		Action onWipe,
		Action onUnformat
	) {
		GameObject header = BureaucracyUiHelpers.CreateRow(rightPanel, "PreviewHeader", height: 22f, spacing: 6f);
		_icon = UiPrimitives.CreateInlineIcon(header.transform, "SelIcon", BureaucracyIcons.FileDocument, 14f, ScreenTheme.TextMuted);
		_titleLabel = BureaucracyUiHelpers.CreateLabel(header.transform, "Preview", 12.5f, muted: true, bold: true, flexWidth: true);
		_metaLabel = BureaucracyUiHelpers.CreateLabel(header.transform, string.Empty, 10.5f, muted: true);
		_metaLabel.alignment = TextAlignmentOptions.MidlineRight;

		GameObject actions = BureaucracyUiHelpers.CreateRow(rightPanel, "PreviewActions", height: 24f, spacing: 4f);
		_openBtn = BureaucracyUiHelpers.CreateIconLabelBtn(actions.transform, "Open", BureaucracyIcons.OpenInApp, onOpen, width: 64f, height: 23f);
		_copyBtn = BureaucracyUiHelpers.CreateIconLabelBtn(actions.transform, "To D:", BureaucracyIcons.ContentCopy, onCopy, width: 68f, height: 23f);
		UiPrimitives.AddFlexSpacer(actions.transform, "ActSpacer");
		_renameBtn = BureaucracyUiHelpers.CreateIconBtn(actions.transform, "RenameBtn", BureaucracyIcons.Pencil, onRename, size: 23f);
		_deleteBtn = BureaucracyUiHelpers.CreateIconBtn(actions.transform, "DeleteBtn", BureaucracyIcons.TrashCan, onDelete, size: 23f);

		ScreenBuilder.CreateDivider(rightPanel);

		(_previewScroll, RectTransform previewContent, _) = BureaucracyUiHelpers.CreateScrollList(
			rightPanel, height: -1f, showStepButtons: false, itemSpacing: 0f, lcdBackdrop: false, showFrame: false);
		VerticalLayoutGroup contentLayout = previewContent.GetComponent<VerticalLayoutGroup>();
		if (contentLayout != null) {
			contentLayout.padding = new RectOffset(4, 4, 6, 4);
		}

		_previewText = ScreenDisplayBuilder.CreateWrappedText(previewContent, string.Empty, ScreenTheme.TextPrimary, 11.5f);
		_previewText.alignment = TextAlignmentOptions.TopLeft;
		_previewText.lineSpacing = 8f;
		_previewText.gameObject.SetActive(false);

		_emptyState = ScreenListBuilder.CreateEmptyStateHandle(previewContent, "No selection", null, BureaucracyIcons.FileDocument, minHeight: 96f);

		_diskUtilRow = BuildDiskUtilityRow(rightPanel, onRelabel, onWipe, onUnformat);
		_diskUtilRow.SetActive(false);
	}

	public void Invalidate() {
		_lastSig = string.Empty;
		_loadToken++;
	}

	public void UpdateDiskUtilities(bool showDiskTools) {
		if (_diskUtilRow != null && _diskUtilRow.activeSelf != showDiskTools) {
			_diskUtilRow.SetActive(showDiskTools);
		}
	}

	public void UpdateSelection(
		string volumeId,
		int quotaBytes,
		bool onDiskDrive,
		bool hasFormattedDisk,
		VfsEntryInfo selected
	) {
		bool hasSel = selected != null;
		bool isFile = hasSel && !selected.IsDirectory;
		bool canCopy = isFile && hasFormattedDisk;

		_openBtn.interactable = hasSel;
		BureaucracyUiHelpers.SetBtnVariant(_openBtn, hasSel ? ScreenVariant.Light : ScreenVariant.Neutral);

		_copyBtn.interactable = canCopy;
		BureaucracyUiHelpers.SetBtnLabel(_copyBtn, onDiskDrive ? "To C:" : "To D:");

		_renameBtn.interactable = hasSel;
		_deleteBtn.interactable = hasSel;
		BureaucracyUiHelpers.SetBtnVariant(_deleteBtn, hasSel ? ScreenVariant.Danger : ScreenVariant.Neutral);

		string sig = hasSel ? $"{volumeId}|{selected.FullPath}|{selected.SizeBytes}|{selected.IsDirectory}" : "NONE";
		if (sig == _lastSig) return;
		_lastSig = sig;
		_loadToken++;

		if (!hasSel) {
			ShowEmptyState(BureaucracyIcons.FileDocument, "Preview", string.Empty, "No selection");
			return;
		}
		if (selected.IsDirectory) {
			ShowEmptyState(BureaucracyIcons.Folder, selected.Name, "Folder", "Folder");
			return;
		}
		LoadFilePreview(volumeId, quotaBytes, selected);
	}

	private void LoadFilePreview(string volumeId, int quotaBytes, VfsEntryInfo file) {
		Sprite fileIcon = BureaucracyIcons.ForVfsEntry(false, file.FullPath);
		string formattedTitle = BureaucracyUiHelpers.FormatFileName(file.Name);
		_icon.sprite = fileIcon;
		_icon.color = ScreenTheme.TextPrimary;
		_titleLabel.color = ScreenTheme.TextPrimary;
		_titleLabel.text = formattedTitle;
		_metaLabel.text = VfsPathHelper.FormatBytes(file.SizeBytes);
		ShowPreviewBody("Loading...", muted: true);

		int token = ++_loadToken;
		VfsClientCache.RequestFile(volumeId, quotaBytes, file.FullPath, (_, found, content) => {
			if (token != _loadToken || _previewText == null) return;
			if (!found || string.IsNullOrEmpty(content)) {
				ShowEmptyState(fileIcon, formattedTitle, VfsPathHelper.FormatBytes(file.SizeBytes), found ? "Empty file" : "File unavailable", activeTitle: true);
				return;
			}
			string body = content.Length > MaxPreviewChars
				? content.Substring(0, MaxPreviewChars) + "\n\n... (truncated)"
				: content;
			ShowPreviewBody(FilesPreviewFormatter.Format(file.FullPath, body), muted: false, alreadyFormatted: true);
		});
	}

	private void ShowPreviewBody(string body, bool muted, bool alreadyFormatted = false) {
		_emptyState.Hide();
		_previewText.gameObject.SetActive(true);
		_previewText.color = muted ? ScreenTheme.TextMuted : ScreenTheme.TextPrimary;
		_previewText.text = alreadyFormatted ? body : FilesPreviewFormatter.Escape(body);
		if (_previewScroll != null) _previewScroll.verticalNormalizedPosition = 1f;
	}

	private void ShowEmptyState(Sprite icon, string title, string meta, string message, bool activeTitle = false) {
		_icon.sprite = icon;
		_icon.color = activeTitle ? ScreenTheme.TextPrimary : ScreenTheme.TextMuted;
		_titleLabel.color = activeTitle ? ScreenTheme.TextPrimary : ScreenTheme.TextMuted;
		_titleLabel.text = title;
		_metaLabel.text = meta;
		_previewText.gameObject.SetActive(false);
		_emptyState.Show(message, null, icon);
		if (_previewScroll != null) _previewScroll.verticalNormalizedPosition = 1f;
	}

	private static GameObject BuildDiskUtilityRow(Transform parent, Action onRelabel, Action onWipe, Action onUnformat) {
		GameObject row = BureaucracyUiHelpers.CreateRow(parent, "DiskUtilRow", height: 22f, spacing: 4f);
		BureaucracyUiHelpers.CreateLabel(row.transform, "DISK", 9.5f, muted: true, bold: true);
		UiPrimitives.AddFlexSpacer(row.transform, "DiskSpacer");
		BureaucracyUiHelpers.CreateBtn(row.transform, "Relabel", onRelabel, width: 66f, height: 21f, fontSize: 10f);
		BureaucracyUiHelpers.CreateBtn(row.transform, "Wipe", onWipe, width: 50f, height: 21f, fontSize: 10f);
		BureaucracyUiHelpers.CreateBtn(row.transform, "Unformat", onUnformat, width: 76f, height: 21f, variant: ScreenVariant.Danger, fontSize: 10f);
		return row;
	}
}

/// <summary>Formats Markdown, IC10, and plain-text file previews for <see cref="FilesPreviewPane"/>.</summary>
internal static class FilesPreviewFormatter {
	public static string Format(string path, string body) {
		if (!string.IsNullOrEmpty(path)) {
			if (path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) {
				return UiTextFormatter.FormatMarkdown(body);
			}
			if (path.EndsWith(".ic10", StringComparison.OrdinalIgnoreCase)) {
				return "<mspace=0.60em>" + DD::DelightfulDiegetics.Api.DiegeticEmbedApi.HighlightIc10(body) + "</mspace>";
			}
		}
		return UiTextFormatter.EscapeRichText(body);
	}

	public static string Escape(string text) => UiTextFormatter.EscapeRichText(text);
}
