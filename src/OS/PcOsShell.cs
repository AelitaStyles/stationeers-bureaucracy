// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Assets.Scripts.Networking;
using Bureaucracy.Compat;
using Bureaucracy.Core;
using Bureaucracy.Hardware;
using Bureaucracy.Networking;
using Bureaucracy.Storage;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS;

/// <summary>Manages the optional 4-digit PIN lock overlay and PIN configuration prompts.</summary>
internal sealed class PcPinController : IDisposable {
	private readonly PcMotherboard _board;
	private readonly PcOsContext _ctx;
	private readonly GameObject _root;
	private readonly TextMeshProUGUI _display;
	private readonly TextMeshProUGUI _error;
	private string _entered = string.Empty;

	/// <summary>Builds the PIN lock overlay and subscribes to host rejection feedback.</summary>
	public PcPinController(PcMotherboard board, PcOsContext ctx, RectTransform stage) {
		_board = board;
		_ctx = ctx;
		(_root, _display, _error) = PcOsShellChrome.BuildPinOverlay(stage, AppendDigit, () => SetEntry(string.Empty), SubmitUnlock);
		if (_board != null) {
			_board.OnPinActionRejected += HandlePinRejected;
		}
	}

	/// <summary>Toggles visibility of the fullscreen PIN keypad overlay.</summary>
	public void SetOverlayVisible(bool visible) {
		if (_root != null) _root.SetActive(visible);
		if (!visible) SetEntry(string.Empty);
	}

	/// <summary>Requests locking the workstation if a PIN is configured.</summary>
	public void LockNow() {
		if (_board.HasPin) BureaucracyNetwork.RequestPinAction(_board.ReferenceId, 3, string.Empty);
	}

	/// <summary>Opens the UIKit prompt to configure or clear the workstation PIN.</summary>
	public void OpenPinSettings() {
		if (_board == null || _board.IsPinLocked) return;
		if (_board.HasPin) {
			_ctx.PromptText("Clear PIN", "Enter current 4-digit PIN", string.Empty, pin =>
				BureaucracyNetwork.RequestPinAction(_board.ReferenceId, 2, pin));
		} else {
			_ctx.PromptText("Set 4-Digit PIN", "Enter new 4-digit PIN", string.Empty, pin => {
				if (PinLockHelper.IsValidPin(pin)) {
					BureaucracyNetwork.RequestPinAction(_board.ReferenceId, 1, pin);
				}
			});
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		if (_board != null) {
			_board.OnPinActionRejected -= HandlePinRejected;
		}
	}

	private void AppendDigit(string digit) {
		if (_entered.Length < 4) SetEntry(_entered + digit);
	}

	private void SetEntry(string value) {
		_entered = value;
		if (_display != null) _display.text = new string('*', _entered.Length).PadRight(4, '-');
		if (_error != null) _error.text = string.Empty;
	}

	private void SubmitUnlock() {
		if (!PinLockHelper.IsValidPin(_entered)) {
			if (_error != null) _error.text = "Enter 4 digits.";
			return;
		}
		string candidate = _entered;
		SetEntry(string.Empty);
		if (NetworkManager.IsClient && _error != null) {
			_error.text = "Checking PIN...";
		}
		BureaucracyNetwork.RequestPinAction(_board.ReferenceId, 4, candidate);
	}

	private void HandlePinRejected(string reason) {
		if (_error != null && _root != null && _root.activeSelf) {
			_error.text = reason;
		}
	}
}

/// <summary>Manages the top taskbar's switchable app tabs, mounted disk badge, and active radio transfer badge.</summary>
internal sealed class PcTaskbarController {
	private readonly PcOsContext _ctx;
	private readonly Transform _tabStrip;
	private readonly TextMeshProUGUI _diskBadge;
	private readonly TextMeshProUGUI _radioBadge;
	private readonly Button _lockBtn;
	private string _lastTabSig = string.Empty;

	/// <summary>Creates a taskbar controller for the OS shell header.</summary>
	public PcTaskbarController(PcOsContext ctx, Transform tabStrip, TextMeshProUGUI radioBadge, TextMeshProUGUI diskBadge, Button lockBtn) {
		_ctx = ctx;
		_tabStrip = tabStrip;
		_radioBadge = radioBadge;
		_diskBadge = diskBadge;
		_lockBtn = lockBtn;
	}

	/// <summary>Rebuilds the switchable app tab strip when the active tab or open set changes.</summary>
	public void RebuildTabs(string activeAppId, List<string> tabOrder, Dictionary<string, IPcAppView> openApps, Action<string> onSwitch, Action<string> onClose) {
		string sig = $"{activeAppId}|{string.Join(",", tabOrder)}";
		if (sig == _lastTabSig) return;
		_lastTabSig = sig;
		BureaucracyUiHelpers.ClearChildren(_tabStrip);
		for (int i = 0; i < tabOrder.Count; i++) {
			string id = tabOrder[i];
			if (!openApps.TryGetValue(id, out IPcAppView app)) continue;
			Button tab = BureaucracyUiHelpers.CreateBtn(_tabStrip, app.Title, () => onSwitch(id), width: 64f, height: 24f);
			BureaucracyUiHelpers.SetBtnActive(tab, id == activeAppId);
			BureaucracyUiHelpers.CreateBtn(_tabStrip, "x", () => onClose(id), width: 18f, height: 24f);
		}
	}

	/// <summary>Refreshes the lock button, mounted disk badge, and active radio transfer badge.</summary>
	public void RefreshBadges() {
		PcMotherboard board = _ctx.Board;
		if (_lockBtn != null) _lockBtn.gameObject.SetActive(board.HasPin && !board.IsPinLocked);
		if (_diskBadge != null) _diskBadge.text = ResolveDiskBadgeText();
		if (_radioBadge == null) return;

		RadioTransferStatus tx = RadioFileTransferService.GetStatus(board.ReferenceId);
		bool active = tx != null && tx.IsActive;
		_radioBadge.gameObject.SetActive(active);
		if (active) {
			int pct = RadioTransferModel.ComputePercent(tx.BytesSent, tx.TotalBytes);
			_radioBadge.text = tx.IsSending ? $"TX {pct}%" : $"RX {pct}%";
		}
	}

	private string ResolveDiskBadgeText() {
		if (_ctx.TryGetMountedDisk(out _, out FormattedDiskInfo info)) return $"D:{info.Label}";
		return _ctx.GetUnformattedDisk() != null ? "DISK*" : "C:";
	}
}

/// <summary>
/// Fullscreen-app OS shell with persistent top taskbar, Home launcher, optional 4-digit PIN lock screen,
/// disk/radio status indicators, and session restoration across save/load.
/// </summary>
internal sealed class PcOsShell : IDisposable {
	private readonly PcMotherboard _board;
	private readonly PcOsContext _ctx;
	private readonly GameObject _topBar;
	private readonly RectTransform _stage;
	private readonly GameObject _launcherRoot;
	private readonly PcPinController _pinCtrl;
	private readonly PcTaskbarController _taskbar;

	private readonly Dictionary<string, IPcAppView> _openApps = new(StringComparer.OrdinalIgnoreCase);
	private readonly List<string> _tabOrder = new();
	private string _activeAppId = PcAppIds.Home;
	private bool _disposed;

	/// <summary>Constructs the OS shell inside <paramref name="content"/>.</summary>
	public PcOsShell(PcMotherboard board, RectTransform content) {
		_board = board;
		_ctx = new PcOsContext(board) {
			OpenFileInApp = OpenFileByExtension,
			SwitchToApp = OpenOrFocusApp
		};

		var (topBar, tabStrip, radioBadge, diskBadge, lockBtn, stage) = PcOsShellChrome.BuildShellFrame(
			content, () => SwitchViewIfUnlocked(PcAppIds.Home), () => _pinCtrl.LockNow(), () => _pinCtrl.OpenPinSettings());
		_topBar = topBar;
		_stage = stage;
		_taskbar = new PcTaskbarController(_ctx, tabStrip, radioBadge, diskBadge, lockBtn);
		_launcherRoot = PcOsShellChrome.BuildLauncher(_stage, OpenOrFocusApp);
		_pinCtrl = new PcPinController(board, _ctx, _stage);

		_board.OnPinStateChanged += ApplyLockVisibility;
		RestoreLastSession();
		ApplyLockVisibility();
	}

	/// <summary>Refreshes taskbar badges and ticks the active application when unlocked.</summary>
	public void Refresh() {
		if (_disposed || _board == null) return;
		_taskbar.RefreshBadges();
		if (!_board.IsPinLocked && _activeAppId != PcAppIds.Home && _openApps.TryGetValue(_activeAppId, out IPcAppView app)) {
			app.Refresh();
		}
	}

	/// <summary>Propagates viewport resize events to all open applications.</summary>
	public void OnViewportResized(Vector2 virtualSize) {
		foreach (IPcAppView app in _openApps.Values) app.OnViewportResized(virtualSize);
	}

	/// <summary>Deactivates all open applications when the workstation loses focus or power.</summary>
	public void OnDeactivated() {
		foreach (IPcAppView app in _openApps.Values) app.OnDeactivated();
	}

	/// <summary>Disposes the shell, unsubscribes from board events, and disposes all open apps.</summary>
	public void Dispose() {
		if (_disposed) return;
		_disposed = true;
		if (_board != null) _board.OnPinStateChanged -= ApplyLockVisibility;
		_pinCtrl?.Dispose();
		foreach (IPcAppView app in _openApps.Values) {
			app.OnDeactivated();
			app.Dispose();
		}
		_openApps.Clear();
		_tabOrder.Clear();
	}

	private void RestoreLastSession() {
		if (!string.IsNullOrEmpty(_board.LastActiveApp) && _board.LastActiveApp != PcAppIds.Home) {
			OpenOrFocusApp(_board.LastActiveApp);
			if (!string.IsNullOrEmpty(_board.LastOpenPath) && _openApps.TryGetValue(_board.LastActiveApp, out IPcAppView app)) {
				app.OpenFile(_board.VolumeId, VfsQuotas.PcInternalBytes, _board.LastOpenPath);
			}
		} else {
			SwitchView(PcAppIds.Home);
		}
	}

	private void OpenOrFocusApp(string appId) {
		if (appId == PcAppIds.Home) { SwitchView(PcAppIds.Home); return; }
		if (appId == PcAppIds.Chat && !LoudAndClearCompat.IsAvailable) return;
		if (!_openApps.ContainsKey(appId)) {
			IPcAppView created = PcOsAppFactory.Create(appId, _stage, _ctx);
			if (created == null) return;
			_openApps[appId] = created;
			_tabOrder.Add(appId);
		}
		SwitchView(appId);
	}

	private void CloseApp(string appId) {
		if (_board != null && _board.IsPinLocked) return;
		if (!_openApps.TryGetValue(appId, out IPcAppView app)) return;
		app.OnDeactivated();
		app.Dispose();
		if (app.Root != null) UnityEngine.Object.Destroy(app.Root);
		_openApps.Remove(appId);
		_tabOrder.Remove(appId);
		if (_activeAppId == appId) {
			SwitchView(_tabOrder.Count > 0 ? _tabOrder[_tabOrder.Count - 1] : PcAppIds.Home);
		} else {
			_taskbar.RebuildTabs(_activeAppId, _tabOrder, _openApps, SwitchViewIfUnlocked, CloseApp);
		}
	}

	private void SwitchViewIfUnlocked(string appId) {
		if (_board == null || !_board.IsPinLocked) SwitchView(appId);
	}

	private void SwitchView(string appId) {
		if (_activeAppId != appId && _openApps.TryGetValue(_activeAppId, out IPcAppView prev)) prev.OnDeactivated();
		_activeAppId = appId;
		_board.LastActiveApp = appId;
		_launcherRoot.SetActive(appId == PcAppIds.Home);
		foreach (KeyValuePair<string, IPcAppView> pair in _openApps) {
			if (pair.Value.Root != null) pair.Value.Root.SetActive(pair.Key == appId);
		}
		_taskbar.RebuildTabs(_activeAppId, _tabOrder, _openApps, SwitchViewIfUnlocked, CloseApp);
	}

	private void OpenFileByExtension(string volumeId, int quotaBytes, string path) {
		string targetApp = PcOsAppFactory.ResolveAppForPath(path);
		OpenOrFocusApp(targetApp);
		if (_openApps.TryGetValue(targetApp, out IPcAppView app)) {
			app.OpenFile(volumeId, quotaBytes, path);
			if (string.Equals(volumeId, _board.VolumeId, StringComparison.OrdinalIgnoreCase)) _board.LastOpenPath = path;
		}
	}

	private void ApplyLockVisibility() {
		bool locked = _board != null && _board.IsPinLocked;
		if (_topBar != null) _topBar.SetActive(!locked);
		_pinCtrl.SetOverlayVisible(locked);
		if (locked) {
			_launcherRoot.SetActive(false);
			HideAllOpenApps();
		} else {
			SwitchView(_activeAppId);
		}
	}

	private void HideAllOpenApps() {
		foreach (IPcAppView app in _openApps.Values) {
			app.OnDeactivated();
			app.Root?.SetActive(false);
		}
	}
}
