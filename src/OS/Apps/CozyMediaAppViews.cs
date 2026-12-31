// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Bureaucracy.Compat;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;

namespace Bureaucracy.OS.Apps;

/// <summary>
/// Satellite Radio application hosted on desktop Modified PC Motherboards when Cozy Living is installed.
/// Requires linked Passive Speakers and a locked geostationary relay dish on the Computer's cable network.
/// </summary>
internal sealed class RadioAppView : IPcAppView {
	private readonly CozyMediaAppHost _host;

	public string AppId => PcAppIds.Radio;
	public string Title => "Radio";
	public GameObject Root => _host.Root;

	public RadioAppView(RectTransform stage, PcOsContext ctx) {
		_host = new CozyMediaAppHost(stage, ctx, "RadioApp", isTv: false);
	}

	public void Refresh() => _host.Refresh();
	public void OnDeactivated() { }
	public void OnViewportResized(Vector2 virtualSize) { }
	public void OpenFile(string volumeId, int quotaBytes, string path) { }
	public void Dispose() => _host.Dispose();
}

/// <summary>
/// Satellite TV application hosted on desktop Modified PC Motherboards when Cozy Living is installed.
/// Requires linked Passive Speakers and a locked geostationary relay dish on the Computer's cable network.
/// </summary>
internal sealed class TvAppView : IPcAppView {
	private readonly CozyMediaAppHost _host;

	public string AppId => PcAppIds.Tv;
	public string Title => "TV";
	public GameObject Root => _host.Root;

	public TvAppView(RectTransform stage, PcOsContext ctx) {
		_host = new CozyMediaAppHost(stage, ctx, "TvApp", isTv: true);
	}

	public void Refresh() => _host.Refresh();
	public void OnDeactivated() { }
	public void OnViewportResized(Vector2 virtualSize) { }
	public void OpenFile(string volumeId, int quotaBytes, string path) { }
	public void Dispose() => _host.Dispose();
}

/// <summary>Shared mounting, fallback, and refresh host backing <see cref="RadioAppView"/> and <see cref="TvAppView"/>.</summary>
internal sealed class CozyMediaAppHost : IDisposable {
	private readonly PcOsContext _ctx;
	private readonly bool _isTv;
	private readonly RectTransform _viewport;
	private readonly TextMeshProUGUI _fallbackLabel;

	private CozyEmbeddedMediaView _view;
	private object _mountedHandle;
	private long _mountedHostId;
	private bool _disposed;

	public GameObject Root { get; }

	public CozyMediaAppHost(RectTransform stage, PcOsContext ctx, string name, bool isTv) {
		_ctx = ctx;
		_isTv = isTv;
		Root = BureaucracyUiHelpers.CreatePage(stage, name, spacing: 0f);
		_viewport = Root.GetComponent<RectTransform>();

		_fallbackLabel = BureaucracyUiHelpers.CreateLabel(_viewport, "Unsupported Hardware", 13f, muted: true, bold: true);
		UiPrimitives.StretchFull(_fallbackLabel.rectTransform, 12f, 12f);
		_fallbackLabel.alignment = TextAlignmentOptions.Center;

		EnsureMounted();
		Refresh();
	}

	public void Refresh() {
		if (_disposed) return;
		EnsureMounted();
		_view?.Refresh();
	}

	public void Dispose() {
		if (_disposed) return;
		_disposed = true;
		DisposeView();
	}

	private void EnsureMounted() {
		if (_ctx.Board == null || !_ctx.Board.SupportsCozyMedia) {
			DisposeView();
			ShowFallback("Unsupported Hardware\nRequires a desktop Computer with a Modified PC Motherboard.");
			return;
		}
		object handle = _ctx.Board.EnsureCozyMediaHostHandle(out long hostRefId);
		if (handle == null) {
			DisposeView();
			ShowFallback("Cozy Living media host unavailable.");
			return;
		}
		if (_view != null && _mountedHostId == hostRefId && ReferenceEquals(_mountedHandle, handle)) {
			return;
		}

		DisposeView();
		Action<string, string, string, Action<string>> prompt = (title, placeholder, initial, onSubmit) =>
			_ctx.PromptText(title, placeholder, initial, onSubmit);
		_view = _isTv
			? CozyLivingCompat.CreateEmbeddedTvView(_viewport, handle, prompt)
			: CozyLivingCompat.CreateEmbeddedRadioView(_viewport, handle, prompt);
		if (_view == null) {
			ShowFallback("Cozy Living media host unavailable.");
			return;
		}
		_mountedHostId = hostRefId;
		_mountedHandle = handle;
		_fallbackLabel.gameObject.SetActive(false);
	}

	private void DisposeView() {
		_view?.Dispose();
		_view = null;
		_mountedHandle = null;
		_mountedHostId = 0L;
	}

	private void ShowFallback(string text) {
		if (_fallbackLabel != null) {
			_fallbackLabel.text = text;
			_fallbackLabel.gameObject.SetActive(true);
		}
	}
}
