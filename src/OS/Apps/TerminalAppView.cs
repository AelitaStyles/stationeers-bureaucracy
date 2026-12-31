// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Bureaucracy.Compat;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS.Apps;

/// <summary>Static UI hierarchy builder for <see cref="TerminalAppView"/>.</summary>
internal static class TerminalAppBuilder {
	public static (GameObject Root, RectTransform Viewport, TextMeshProUGUI FallbackLabel) Build(RectTransform stage) {
		GameObject root = BureaucracyUiHelpers.CreatePage(stage, "TerminalApp", spacing: 0f);

		GameObject viewportGo = UiPrimitives.CreateChild(root.transform, "Vt10Viewport", typeof(RectTransform), typeof(LayoutElement));
		LayoutElement viewportLe = viewportGo.GetComponent<LayoutElement>();
		viewportLe.flexibleWidth = 1f;
		viewportLe.flexibleHeight = 1f;
		RectTransform viewport = viewportGo.GetComponent<RectTransform>();

		TextMeshProUGUI fallbackLabel = BureaucracyUiHelpers.CreateLabel(viewport, "VT10 host unavailable.", 12f, muted: true);
		UiPrimitives.StretchFull(fallbackLabel.rectTransform, 8f, 8f);
		fallbackLabel.alignment = TextAlignmentOptions.Center;

		return (root, viewport, fallbackLabel);
	}
}

/// <summary>
/// Optional VT10 serial terminal application mounting a live terminal view bound
/// to the host desktop Computer's external VT10 host handle.
/// </summary>
internal sealed class TerminalAppView : IPcAppView {
	private readonly PcOsContext _ctx;
	private readonly GameObject _root;
	private readonly RectTransform _viewport;
	private readonly TextMeshProUGUI _fallbackLabel;

	private Vt10EmbeddedView _embeddedView;
	private object _mountedHandle;
	private long _mountedHostId;
	private bool _disposed;

	public string AppId => PcAppIds.Terminal;
	public string Title => "VT10";
	public GameObject Root => _root;

	public TerminalAppView(RectTransform stage, PcOsContext ctx) {
		_ctx = ctx;
		(_root, _viewport, _fallbackLabel) = TerminalAppBuilder.Build(stage);
		EnsureMounted();
		Refresh();
	}

	public void Refresh() {
		if (_disposed) return;
		EnsureMounted();
		_embeddedView?.Refresh();
	}

	public void OnDeactivated() { }
	public void OnViewportResized(Vector2 virtualSize) { }
	public void OpenFile(string volumeId, int quotaBytes, string path) { }

	public void Dispose() {
		if (_disposed) return;
		_disposed = true;
		DisposeEmbeddedView();
	}

	private void EnsureMounted() {
		if (_ctx.Board == null || !_ctx.Board.SupportsVt10) {
			DisposeEmbeddedView();
			ShowFallback("VT10 requires a desktop Computer.");
			return;
		}
		object hostHandle = _ctx.Board.EnsureVt10HostHandle(out long hostRefId);
		if (hostHandle == null) {
			DisposeEmbeddedView();
			ShowFallback("VT10 host unavailable.");
			return;
		}
		if (_embeddedView != null && _mountedHostId == hostRefId && ReferenceEquals(_mountedHandle, hostHandle)) {
			return;
		}

		DisposeEmbeddedView();
		_embeddedView = Vt10Compat.CreateEmbeddedView(_viewport, hostHandle);
		if (_embeddedView == null) {
			ShowFallback("VT10 host unavailable.");
			return;
		}

		_mountedHostId = hostRefId;
		_mountedHandle = hostHandle;
		SetFallbackVisible(false);
	}

	private void DisposeEmbeddedView() {
		_embeddedView?.Dispose();
		_embeddedView = null;
		_mountedHandle = null;
		_mountedHostId = 0L;
	}

	private void ShowFallback(string message) {
		if (_fallbackLabel != null) {
			_fallbackLabel.text = message;
			_fallbackLabel.gameObject.SetActive(true);
		}
	}

	private void SetFallbackVisible(bool visible) {
		if (_fallbackLabel != null) {
			_fallbackLabel.gameObject.SetActive(visible);
		}
	}
}
