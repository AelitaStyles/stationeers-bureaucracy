// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Bureaucracy.Compat;
using Bureaucracy.Core;
using Bureaucracy.Hardware;
using Bureaucracy.Storage;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS;

internal sealed class PcTaskbarController {
	private readonly PcOsContext _ctx;
	private readonly Button _homeBtn;
	private readonly Transform _tabStrip;
	private readonly Button _diskPill;
	private string _lastTabSig = string.Empty;
	private string _lastDiskSig = string.Empty;

	public PcTaskbarController(PcOsContext ctx, Button homeBtn, Transform tabStrip, Button diskPill) {
		_ctx = ctx;
		_homeBtn = homeBtn;
		_tabStrip = tabStrip;
		_diskPill = diskPill;
	}

	public void RebuildTabs(string activeAppId, List<string> tabOrder, Dictionary<string, IPcAppView> openApps, Action<string> onSwitch, Action<string> onClose) {
		if (_homeBtn != null) {
			ScreenButtonBuilder.SetVariant(_homeBtn, activeAppId == PcAppIds.Home ? ScreenVariant.Light : ScreenVariant.Neutral);
		}
		string sig = $"{activeAppId}|{string.Join(",", tabOrder)}";
		if (sig == _lastTabSig) return;
		_lastTabSig = sig;
		BureaucracyUiHelpers.ClearChildren(_tabStrip);
		for (int i = 0; i < tabOrder.Count; i++) {
			string id = tabOrder[i];
			if (!openApps.TryGetValue(id, out IPcAppView app)) continue;
			PcOsShellChrome.CreateAppTab(_tabStrip, id, app.Title, id == activeAppId, () => onSwitch(id), () => onClose(id));
		}
	}

	public void RefreshBadges() {
		if (_diskPill == null) return;
		var (label, icon, variant) = ResolveDiskPillState();
		string sig = $"{label}|{(int)variant}";
		if (sig == _lastDiskSig) return;
		_lastDiskSig = sig;
		ScreenButtonBuilder.SetLabel(_diskPill, label);
		ScreenButtonBuilder.SetIcon(_diskPill, icon);
		ScreenButtonBuilder.SetVariant(_diskPill, variant);
	}

	private (string Label, Sprite Icon, ScreenVariant Variant) ResolveDiskPillState() {
		if (_ctx.TryGetMountedDisk(out _, out FormattedDiskInfo info)) {
			string shortLabel = info.Label.Length > 10 ? $"{info.Label.Substring(0, 9)}.." : info.Label;
			return ($"D:{shortLabel}", BureaucracyIcons.Floppy, ScreenVariant.Info);
		}
		if (_ctx.GetUnformattedDisk() != null) {
			return ("DISK*", BureaucracyIcons.Floppy, ScreenVariant.Warning);
		}
		return ("C:", BureaucracyIcons.Harddisk, ScreenVariant.Neutral);
	}
}

/// <summary>
/// Fullscreen-app OS shell with persistent top taskbar, Home launcher, disk indicator,
/// and session restoration across save/load.
/// </summary>
internal sealed class PcOsShell : IDisposable {
	private readonly PcMotherboard _board;
	private readonly PcOsContext _ctx;
	private readonly RectTransform _stage;
	private readonly PcLauncherView _launcher;
	private readonly PcTaskbarController _taskbar;

	private readonly Dictionary<string, IPcAppView> _openApps = new(StringComparer.OrdinalIgnoreCase);
	private readonly List<string> _tabOrder = new();
	private string _activeAppId = PcAppIds.Home;
	private bool _disposed;

	public PcOsShell(PcMotherboard board, RectTransform content) {
		_board = board;
		_ctx = new PcOsContext(board) {
			OpenFileInApp = OpenFileByExtension,
			SwitchToApp = OpenOrFocusApp
		};
		_ctx.AttachDialogHost(content);

		ShellChromeHandles chrome = PcOsShellChrome.BuildShellFrame(
			content,
			onHome: () => SwitchView(PcAppIds.Home),
			onOpenFiles: () => OpenOrFocusApp(PcAppIds.Files)
		);
		_stage = chrome.Stage;
		_taskbar = new PcTaskbarController(_ctx, chrome.HomeBtn, chrome.TabStrip, chrome.DiskPillBtn);
		_launcher = new PcLauncherView(_stage, _ctx, OpenOrFocusApp, IsVt10Supported(), ShouldShowCozyMedia(), IsCozyMediaSupported());

		RestoreLastSession();
	}

	public void Refresh() {
		if (_disposed || _board == null) return;
		_taskbar.RefreshBadges();
		if (_activeAppId == PcAppIds.Home) {
			_launcher.Refresh();
		} else if (_openApps.TryGetValue(_activeAppId, out IPcAppView app)) {
			app.Refresh();
		}
	}

	public void OnViewportResized(Vector2 virtualSize) {
		foreach (IPcAppView app in _openApps.Values) app.OnViewportResized(virtualSize);
	}

	public void OnDeactivated() {
		_ctx.DismissDialogs();
		foreach (IPcAppView app in _openApps.Values) app.OnDeactivated();
	}

	public void Dispose() {
		if (_disposed) return;
		_disposed = true;
		_ctx.DismissDialogs();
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
			if (_openApps.TryGetValue(_board.LastActiveApp, out IPcAppView app)) {
				if (!string.IsNullOrEmpty(_board.LastOpenPath)) {
					app.OpenFile(_board.VolumeId, VfsQuotas.PcInternalBytes, _board.LastOpenPath);
				}
				return;
			}
		}
		SwitchView(PcAppIds.Home);
	}

	private void OpenOrFocusApp(string appId) {
		if (appId == PcAppIds.Home) { SwitchView(PcAppIds.Home); return; }
		if (appId == PcAppIds.Chat && !LoudAndClearCompat.IsAvailable) return;
		if (appId == PcAppIds.Terminal && !IsVt10Supported()) return;
		if ((appId == PcAppIds.Radio || appId == PcAppIds.Tv) && !IsCozyMediaSupported()) return;
		if (!_openApps.ContainsKey(appId)) {
			IPcAppView created = PcOsAppFactory.Create(appId, _stage, _ctx);
			if (created == null) return;
			_openApps[appId] = created;
			_tabOrder.Add(appId);
		}
		SwitchView(appId);
	}

	private void CloseApp(string appId) {
		if (!_openApps.TryGetValue(appId, out IPcAppView app)) return;
		app.OnDeactivated();
		app.Dispose();
		if (app.Root != null) UnityEngine.Object.Destroy(app.Root);
		_openApps.Remove(appId);
		_tabOrder.Remove(appId);
		if (_activeAppId == appId) {
			SwitchView(_tabOrder.Count > 0 ? _tabOrder[_tabOrder.Count - 1] : PcAppIds.Home);
		} else {
			_taskbar.RebuildTabs(_activeAppId, _tabOrder, _openApps, SwitchView, CloseApp);
		}
	}

	private void SwitchView(string appId) {
		_ctx.DismissDialogs();
		if (_activeAppId != appId && _openApps.TryGetValue(_activeAppId, out IPcAppView prev)) prev.OnDeactivated();
		_activeAppId = appId;
		_board.LastActiveApp = appId;
		_launcher.Root.SetActive(appId == PcAppIds.Home);
		foreach (KeyValuePair<string, IPcAppView> pair in _openApps) {
			if (pair.Value.Root != null) pair.Value.Root.SetActive(pair.Key == appId);
		}
		_taskbar.RebuildTabs(_activeAppId, _tabOrder, _openApps, SwitchView, CloseApp);
	}

	private bool IsVt10Supported() =>
		Vt10Compat.IsAvailable && _board != null && _board.SupportsVt10;

	private bool ShouldShowCozyMedia() =>
		CozyLivingCompat.IsAvailable && _board != null && _board.IsModded;

	private bool IsCozyMediaSupported() =>
		CozyLivingCompat.IsAvailable && _board != null && _board.SupportsCozyMedia;

	private void OpenFileByExtension(string volumeId, int quotaBytes, string path) {
		string targetApp = PcOsAppFactory.ResolveAppForPath(path);
		OpenOrFocusApp(targetApp);
		if (_openApps.TryGetValue(targetApp, out IPcAppView app)) {
			app.OpenFile(volumeId, quotaBytes, path);
			if (string.Equals(volumeId, _board.VolumeId, StringComparison.OrdinalIgnoreCase)) _board.LastOpenPath = path;
		}
	}
}
