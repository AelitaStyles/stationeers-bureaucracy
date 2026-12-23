// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

extern alias DD;

using Bureaucracy.Hardware;
using Bureaucracy.OS;
using DD::DelightfulDiegetics.Api;
using UnityEngine;

namespace Bureaucracy.Cartridges;

/// <summary>
/// Handheld Tablet screen adapter for <see cref="CalculatorCartridge"/> (<c>CartridgeCalculator</c>):
/// a crisp Standard and Scientific pocket calculator with clickable history tape.
/// </summary>
public sealed class CalculatorCartridgeAdapter : IDiegeticCartridgeCallbacks {
	private readonly CalculatorCartridge _cart;
	private CalculatorKeypadPanel _keypad;

	/// <summary>Creates an adapter for <paramref name="cartridge"/>.</summary>
	public CalculatorCartridgeAdapter(CalculatorCartridge cartridge) => _cart = cartridge;

	/// <inheritdoc />
	public float ReferenceSize => 380f;

	/// <inheritdoc />
	public float RefreshInterval => 0.25f;

	/// <inheritdoc />
	public void BuildScreen(RectTransform content) {
		_keypad = new CalculatorKeypadPanel(
			content,
			"CalcCartPage",
			"Expression...",
			unlockCursor: true,
			focusValidator: IsTabletActive,
			keySpacing: 2f,
			keyWidth: 38f
		);
	}

	/// <inheritdoc />
	public void Refresh() { }

	/// <inheritdoc />
	public bool HandleScroll(Vector2 scrollDelta) =>
		BureaucracyUiHelpers.HandleTabletScroll(_keypad?.HistoryScroll, scrollDelta);

	/// <inheritdoc />
	public void Cleanup() => _keypad?.Blur();

	private bool IsTabletActive() =>
		_cart != null && _cart.Tablet != null && _cart.Tablet.OnOff && _cart.Tablet.Powered;
}
