// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

extern alias DD;

using System;
using System.Collections.Generic;
using System.Text;
using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Electrical;
using Assets.Scripts.Objects.Pipes;
using Bureaucracy.Core;
using Bureaucracy.Hardware;
using Bureaucracy.Storage;
using DD::DelightfulDiegetics.Api;
using Stationeers.ModKit;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS.Apps;

/// <summary>Manages the connected IC10 circuit-holder selector dropdown for <see cref="CodeEditorAppView"/>.</summary>
internal sealed class CodeHolderSelector {
	private readonly PcMotherboard _board;
	private readonly TMP_Dropdown _dropdown;
	private List<ICircuitHolder> _holders = new();
	private int _selectedIdx;
	private string _lastSig = string.Empty;

	public CodeHolderSelector(PcMotherboard board, Transform parent) {
		_board = board;
		_dropdown = ScreenInputBuilder.CreateDropdown(parent, Array.Empty<string>(), idx => _selectedIdx = idx, height: 23f, fontSize: 11f);
		_dropdown.GetComponent<LayoutElement>().flexibleWidth = 1f;
	}

	public ICircuitHolder SelectedHolder =>
		_selectedIdx >= 0 && _selectedIdx < _holders.Count ? _holders[_selectedIdx] : null;

	public ProgrammableChip SelectedChip => CircuitHolderHelper.GetChip(SelectedHolder);

	public void Hide() {
		if (_dropdown != null && _dropdown.IsExpanded) _dropdown.Hide();
	}

	public void Refresh() {
		if (_dropdown == null || _dropdown.IsExpanded) return;
		_holders = _board.CollectReachableCircuitHolders();
		string sig = BuildSig(_holders);
		if (sig == _lastSig) return;
		_lastSig = sig;

		_selectedIdx = Mathf.Clamp(_selectedIdx, 0, Math.Max(0, _holders.Count - 1));
		_dropdown.ClearOptions();
		_dropdown.AddOptions(BuildLabels(_holders));
		_dropdown.SetValueWithoutNotify(_selectedIdx);
	}

	private static List<string> BuildLabels(List<ICircuitHolder> holders) {
		List<string> labels = new(holders.Count > 0 ? holders.Count : 1);
		if (holders.Count == 0) {
			labels.Add("(No IC Housing / Slot)");
			return labels;
		}
		for (int i = 0; i < holders.Count; i++) {
			labels.Add(CircuitHolderHelper.FormatHolderOption(holders[i]));
		}
		return labels;
	}

	private static string BuildSig(List<ICircuitHolder> holders) {
		if (holders.Count == 0) return "empty";
		StringBuilder sb = new(64);
		for (int i = 0; i < holders.Count; i++) {
			long id = holders[i] is Thing t ? t.ReferenceId : 0L;
			bool hasChip = CircuitHolderHelper.GetChip(holders[i]) != null;
			sb.Append(id).Append(':').Append(hasChip ? '1' : '0').Append('|');
		}
		return sb.ToString();
	}
}

/// <summary>Builds the target-housing and VFS/library bridge bar for <see cref="CodeEditorAppView"/>.</summary>
internal static class CodeBridgeBarBuilder {
	public static (GameObject Root, CodeHolderSelector Selector, RectTransform EditorHost) Build(
		RectTransform stage,
		PcMotherboard board,
		Action onLibOpen
	) {
		GameObject root = BureaucracyUiHelpers.CreatePage(stage, "CodeEditorApp", spacing: 4f);
		GameObject topBar = BureaucracyUiHelpers.CreateRow(root.transform, "CodeBridgeBar", height: 24f, spacing: 5f);
		UiPrimitives.CreateInlineIcon(topBar.transform, "TargetIcon", BureaucracyIcons.Chip, 14f, ScreenTheme.TextMuted);
		TextMeshProUGUI targetLbl = BureaucracyUiHelpers.CreateLabel(topBar.transform, "TARGET", 10f, muted: true, bold: true);
		targetLbl.gameObject.AddComponent<LayoutElement>().minWidth = 44f;

		CodeHolderSelector selector = new(board, topBar.transform);
		BureaucracyUiHelpers.CreateIconLabelBtn(topBar.transform, "Library", BureaucracyIcons.FolderOpen, onLibOpen, width: 76f, height: 23f, fontSize: 10.5f);

		GameObject editorHost = ScreenLayoutBuilder.CreateFlexColumn(root.transform, "Ic10Host", flexibleWidth: 1f, spacing: 4f);
		return (root, selector, editorHost.GetComponent<RectTransform>());
	}
}

/// <summary>
/// PC Code Editor app embedding Delightful Diegetics' diegetic IC10 editor, optimising compiler,
/// and local <c>scripts/</c> library, bridged to <c>C:</c>/<c>D:</c> VFS <c>.ic10</c> files
/// and any <see cref="ICircuitHolder"/> in the Computer or connected cable data network.
/// </summary>
internal sealed class CodeEditorAppView : IPcAppView {
	private readonly PcOsContext _ctx;
	private readonly GameObject _root;
	private readonly CodeHolderSelector _selector;
	private readonly DiegeticIc10EditorEmbed _embed;

	private string _volumeId;
	private int _quotaBytes;
	private string _currentPath = "/code/script.ic10";
	private int _loadToken;

	public string AppId => PcAppIds.Code;
	public string Title => "Code";
	public GameObject Root => _root;

	public CodeEditorAppView(RectTransform stage, PcOsContext ctx) {
		_ctx = ctx;
		_volumeId = ctx.Board.VolumeId;
		_quotaBytes = VfsQuotas.PcInternalBytes;

		RectTransform editorHost;
		(_root, _selector, editorHost) = CodeBridgeBarBuilder.Build(
			stage,
			ctx.Board,
			onLibOpen: () => _embed?.OpenLocalLibrary(false)
		);

		_embed = DiegeticEmbedApi.CreateIc10EditorEmbed(_ctx.Board, editorHost, new DiegeticIc10HostCallbacks {
			OnNew = OnNewScript,
			OnQuickSave = SaveToVfs,
			OnRequestVfsDialog = OnRequestVfsDialog,
			GetSelectedHolder = () => _selector.SelectedHolder,
			GetSelectedChip = () => _selector.SelectedChip,
			GetBufferName = () => $"{_ctx.GetDrivePrefix(_volumeId)}{_currentPath}"
		});
		_selector.Refresh();
		VfsClientCache.OnOperationError += HandleOperationError;
	}

	public void OpenFile(string volumeId, int quotaBytes, string path) {
		_volumeId = volumeId;
		_quotaBytes = quotaBytes;
		_currentPath = path;
		_embed?.SetStatusMessage("Loading...", 2f);
		int token = ++_loadToken;
		VfsClientCache.RequestFile(volumeId, quotaBytes, path, (_, found, content) => {
			if (token != _loadToken || _root == null) return;
			_embed?.SetBufferCode(found ? content : string.Empty);
			_embed?.SetStatusMessage(found ? $"Opened {VfsPathHelper.GetLeafName(path)}" : "New script", 2f);
		});
	}

	public void Refresh() {
		_selector.Refresh();
		_embed?.RefreshLive();
	}

	public void OnDeactivated() {
		_selector.Hide();
		_embed?.OnDeactivated();
	}

	public void OnViewportResized(Vector2 virtualSize) { }

	public void Dispose() {
		_loadToken++;
		VfsClientCache.OnOperationError -= HandleOperationError;
	}

	private void OnNewScript() {
		_loadToken++;
		_volumeId = _ctx.Board.VolumeId;
		_quotaBytes = VfsQuotas.PcInternalBytes;
		_currentPath = "/code/script.ic10";
		_embed?.SetBufferCode(string.Empty);
		_embed?.SetStatusMessage("New script", 2f);
	}

	private void OnRequestVfsDialog(bool saveAs) {
		if (!saveAs) {
			_ctx.SwitchToApp?.Invoke(PcAppIds.Files);
			return;
		}
		_ctx.PromptText("Save IC10 to VFS", "/code/airlock.ic10", _currentPath, raw => {
			if (!VfsPathHelper.TryResolveFilePath(raw, ".ic10", "/code", out string resolved, out string err)) {
				_embed?.SetStatusMessage(err, 2.5f);
				return;
			}
			_currentPath = resolved;
			SaveToVfs();
		});
	}

	private void SaveToVfs() {
		string code = _embed != null ? _embed.BufferValue : string.Empty;
		VfsResult res = VfsClientCache.WriteFile(_volumeId, _quotaBytes, _currentPath, code);
		_embed?.SetStatusMessage(res.Ok ? $"Saved {_ctx.GetDrivePrefix(_volumeId)}{_currentPath}" : res.Error, 2.5f);
	}

	private void HandleOperationError(string volumeId, string error) {
		if (_root != null && string.Equals(volumeId, _volumeId, StringComparison.OrdinalIgnoreCase)) {
			_embed?.SetStatusMessage(error, 3f);
		}
	}
}
