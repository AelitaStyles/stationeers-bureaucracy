// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

extern alias DD;

using Bureaucracy.Hardware;
using Bureaucracy.OS;
using DD::DelightfulDiegetics.Api;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.Cartridges;

/// <summary>
/// Handheld Tablet screen adapter for <see cref="CalculatorCartridge"/> (<c>CartridgeCalculator</c>):
/// a Standard and Scientific pocket calculator with Delightful Diegetics' standard cartridge header
/// and a toggleable History Tape view.
/// </summary>
public sealed class CalculatorCartridgeAdapter : IDiegeticCartridgeCallbacks {
	private readonly CalculatorCartridge _cart;
	private CalculatorKeypadPanel _keypad;
	private Button _historyBtn;

	/// <summary>Creates an adapter for <paramref name="cartridge"/>.</summary>
	public CalculatorCartridgeAdapter(CalculatorCartridge cartridge) => _cart = cartridge;

	/// <inheritdoc />
	public float ReferenceSize => 380f;

	/// <inheritdoc />
	public float RefreshInterval => 0.25f;

	/// <inheritdoc />
	public void BuildScreen(RectTransform content) {
		GameObject page = BureaucracyUiHelpers.CreatePage(content, "CalcCartRoot", spacing: 5f);

		var (title, badge) = ScreenLayoutBuilder.CreateIconBadgedHeader(
			page.transform, "CALCULATOR", string.Empty, BureaucracyIcons.Calculator, height: 26f, titleSize: 14f, badgeSize: 10.5f,
			rowName: "CalcCartHeader");
		badge.gameObject.SetActive(false);

		_historyBtn = BureaucracyUiHelpers.CreateIconLabelBtn(
			title.transform.parent, "History", BureaucracyIcons.History, ToggleHistory, width: 78f, height: 23f, fontSize: 10.5f);

		GameObject body = ScreenLayoutBuilder.CreateFlexColumn(page.transform, "CalcCartBody", flexibleWidth: 1f, spacing: 0f);
		_keypad = new CalculatorKeypadPanel(
			body.transform,
			"CalcCartPage",
			"Expression...",
			unlockCursor: true,
			focusValidator: IsTabletActive,
			desktopSplit: false,
			keySpacing: 3f
		);
	}

	/// <inheritdoc />
	public void Refresh() {
		if (_historyBtn != null && _keypad != null) {
			BureaucracyUiHelpers.SetBtnActive(_historyBtn, _keypad.IsShowingHistoryOnly);
		}
	}

	/// <inheritdoc />
	public bool HandleScroll(Vector2 scrollDelta) =>
		BureaucracyUiHelpers.HandleTabletScroll(_keypad?.HistoryScroll, scrollDelta);

	/// <inheritdoc />
	public void Cleanup() => _keypad?.Blur();

	private void ToggleHistory() {
		if (_keypad == null) return;
		bool next = !_keypad.IsShowingHistoryOnly;
		_keypad.SetHistoryVisible(next);
		BureaucracyUiHelpers.SetBtnActive(_historyBtn, next);
	}

	private bool IsTabletActive() =>
		_cart != null && _cart.Tablet != null && _cart.Tablet.OnOff && _cart.Tablet.Powered;
}
