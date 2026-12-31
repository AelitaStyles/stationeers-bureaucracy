// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

extern alias DD;

using DD::DelightfulDiegetics.Api;
using UnityEngine;

namespace Bureaucracy.OS.Apps;

/// <summary>
/// Stationpedia OS application embedding Delightful Diegetics' <see cref="DiegeticStationpediaEmbed"/>
/// directly inside the PC OS frame with no kiosk idle timeout.
/// </summary>
internal sealed class StationpediaAppView : IPcAppView {
	private readonly GameObject _root;
	private readonly DiegeticStationpediaEmbed _embed;

	public string AppId => PcAppIds.Stationpedia;
	public string Title => "Stationpedia";
	public GameObject Root => _root;

	public StationpediaAppView(RectTransform stage, PcOsContext ctx) {
		_root = BureaucracyUiHelpers.CreatePage(stage, "StationpediaApp", spacing: 4f);
		_embed = DiegeticEmbedApi.CreateStationpediaEmbed(
			_root.GetComponent<RectTransform>(),
			focusValidator: ctx.IsOperational
		);
	}

	public void Refresh() { }
	public void OnDeactivated() => _embed?.BlurSearch();
	public void OnViewportResized(Vector2 virtualSize) => _embed?.OnViewportResized(virtualSize);
	public void OpenFile(string volumeId, int quotaBytes, string path) { }
	public void Dispose() { }
}
