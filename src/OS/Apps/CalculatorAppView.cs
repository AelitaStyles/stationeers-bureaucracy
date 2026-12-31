// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Globalization;
using Bureaucracy.Core;
using Stationeers.ModKit;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS.Apps;

internal readonly struct GasUnitsWidgets {
	public readonly GameObject Root;
	public readonly ScreenInlineInput GasP;
	public readonly ScreenInlineInput GasV;
	public readonly ScreenInlineInput GasN;
	public readonly ScreenInlineInput GasT;
	public readonly TextMeshProUGUI GasOutput;
	public readonly ScreenInlineInput ConvInput;
	public readonly TextMeshProUGUI ConvOutput;

	public GasUnitsWidgets(
		GameObject root,
		ScreenInlineInput gasP,
		ScreenInlineInput gasV,
		ScreenInlineInput gasN,
		ScreenInlineInput gasT,
		TextMeshProUGUI gasOutput,
		ScreenInlineInput convInput,
		TextMeshProUGUI convOutput
	) {
		Root = root;
		GasP = gasP;
		GasV = gasV;
		GasN = gasN;
		GasT = gasT;
		GasOutput = gasOutput;
		ConvInput = convInput;
		ConvOutput = convOutput;
	}
}

internal readonly struct ProgHashWidgets {
	public readonly GameObject Root;
	public readonly ScreenInlineInput ProgInput;
	public readonly TextMeshProUGUI ProgOutput;
	public readonly ScreenInlineInput HashInput;
	public readonly TextMeshProUGUI HashOutput;

	public ProgHashWidgets(
		GameObject root,
		ScreenInlineInput progInput,
		TextMeshProUGUI progOutput,
		ScreenInlineInput hashInput,
		TextMeshProUGUI hashOutput
	) {
		Root = root;
		ProgInput = progInput;
		ProgOutput = progOutput;
		HashInput = hashInput;
		HashOutput = hashOutput;
	}
}

/// <summary>Builds shared header tabs for <see cref="CalculatorAppView"/>.</summary>
internal static class CalculatorFieldWidgets {
	public static ScreenTabBar BuildHeaderWithTabs(Transform parent) {
		var (title, badge) = ScreenLayoutBuilder.CreateIconBadgedHeader(
			parent, "CALCULATOR", string.Empty, BureaucracyIcons.Calculator, height: 26f, titleSize: 13f, badgeSize: 10.5f,
			iconColor: ScreenTheme.TextMuted, rowName: "CalcHeader");
		badge.gameObject.SetActive(false);
		return ScreenTabBar.Create(
			title.transform.parent,
			new[] { "STANDARD", "UNITS & GAS", "PROG / HASH" },
			height: 24f,
			tabWidth: 94f,
			spacing: 4f
		);
	}
}

/// <summary>Builds the Units &amp; Ideal Gas and Programmer / HASH split-pane tabs for <see cref="CalculatorAppView"/>.</summary>
internal static class CalculatorEngineeringBuilder {
	private static readonly (string Label, UnitConversionKind Kind)[][] UnitButtonRows = {
		new[] {
			("°C -> K", UnitConversionKind.CelsiusToKelvin),
			("K -> °C", UnitConversionKind.KelvinToCelsius)
		},
		new[] {
			("kPa -> MPa", UnitConversionKind.KpaToMpa),
			("MPa -> kPa", UnitConversionKind.MpaToKpa)
		},
		new[] {
			("kPa -> atm", UnitConversionKind.KpaToAtm),
			("atm -> kPa", UnitConversionKind.AtmToKpa)
		},
		new[] {
			("W -> kW", UnitConversionKind.WattsToKilowatts),
			("kW -> W", UnitConversionKind.KilowattsToWatts)
		},
		new[] {
			("J -> kJ", UnitConversionKind.JoulesToKilojoules),
			("kJ -> J", UnitConversionKind.KilojoulesToJoules)
		},
		new[] {
			("L -> m3", UnitConversionKind.LitresToCubicMetres),
			("m3 -> L", UnitConversionKind.CubicMetresToLitres)
		}
	};

	public static GasUnitsWidgets BuildUnitsAndGasPage(
		Transform parent,
		Func<bool> focusValidator,
		Action<GasSolveTarget> onSolveGas,
		Action<UnitConversionKind> onConvertUnit
	) {
		GameObject page = BureaucracyUiHelpers.CreatePage(parent, "GasPage", spacing: 0f);
		var (left, right) = ScreenLayoutBuilder.CreateSplitPane(
			page.transform,
			name: "GasUnitsSplit",
			leftWeight: 0.50f,
			leftMinWidth: 200f,
			leftPreferredWidth: 260f,
			rightMinWidth: 200f,
			rightPreferredWidth: 260f,
			panePadding: 8,
			paneSpacing: 5f,
			gap: 6f
		);

		BureaucracyUiHelpers.CreateLabel(left, "IDEAL GAS  (PV = nRT)", 11f, muted: true, bold: true);
		ScreenInlineInput gasP = ScreenFormHelpers.CreateHorizontalField(left, "P (kPa)", "100", focusValidator);
		ScreenInlineInput gasV = ScreenFormHelpers.CreateHorizontalField(left, "V (L)", "1000", focusValidator);
		ScreenInlineInput gasN = ScreenFormHelpers.CreateHorizontalField(left, "n (mol)", "41.0", focusValidator);
		ScreenInlineInput gasT = ScreenFormHelpers.CreateHorizontalField(left, "T (K)", "293.15", focusValidator);

		GameObject solveRow1 = BureaucracyUiHelpers.CreateRow(left, "SolveRow1", height: 26f, spacing: 4f);
		BureaucracyUiHelpers.CreateBtn(solveRow1.transform, "Solve P", () => onSolveGas(GasSolveTarget.PressureKpa), width: -1f, height: 25f, flexWidth: true, variant: ScreenVariant.Info);
		BureaucracyUiHelpers.CreateBtn(solveRow1.transform, "Solve V", () => onSolveGas(GasSolveTarget.VolumeLitres), width: -1f, height: 25f, flexWidth: true, variant: ScreenVariant.Info);

		GameObject solveRow2 = BureaucracyUiHelpers.CreateRow(left, "SolveRow2", height: 26f, spacing: 4f);
		BureaucracyUiHelpers.CreateBtn(solveRow2.transform, "Solve n", () => onSolveGas(GasSolveTarget.Moles), width: -1f, height: 25f, flexWidth: true, variant: ScreenVariant.Info);
		BureaucracyUiHelpers.CreateBtn(solveRow2.transform, "Solve T", () => onSolveGas(GasSolveTarget.TemperatureKelvin), width: -1f, height: 25f, flexWidth: true, variant: ScreenVariant.Info);

		TextMeshProUGUI gasOutput = ScreenDisplayBuilder.CreateResultWell(left, "RESULT", "Choose a variable to solve", height: -1f);

		BureaucracyUiHelpers.CreateLabel(right, "UNIT CONVERTER", 11f, muted: true, bold: true);
		ScreenInlineInput convInput = ScreenFormHelpers.CreateHorizontalField(right, "Value", "20", focusValidator);
		for (int r = 0; r < UnitButtonRows.Length; r++) {
			AddUnitRow(right, UnitButtonRows[r], onConvertUnit);
		}
		TextMeshProUGUI convOutput = ScreenDisplayBuilder.CreateResultWell(
			right, "CONVERTED", EngineerTools.FormatUnitConversion(UnitConversionKind.CelsiusToKelvin, 20.0), height: -1f);

		return new GasUnitsWidgets(page, gasP, gasV, gasN, gasT, gasOutput, convInput, convOutput);
	}

	public static ProgHashWidgets BuildProgrammerPage(
		Transform parent,
		Func<bool> focusValidator,
		Action onEvaluateProg,
		Action onEvaluateHash
	) {
		GameObject page = BureaucracyUiHelpers.CreatePage(parent, "ProgPage", spacing: 0f);
		var (left, right) = ScreenLayoutBuilder.CreateSplitPane(
			page.transform,
			name: "ProgHashSplit",
			leftWeight: 0.52f,
			leftMinWidth: 200f,
			leftPreferredWidth: 270f,
			rightMinWidth: 190f,
			rightPreferredWidth: 250f,
			panePadding: 8,
			paneSpacing: 6f,
			gap: 6f
		);

		BureaucracyUiHelpers.CreateLabel(left, "BASE CONVERTER (64-BIT)", 11f, muted: true, bold: true);
		ScreenInlineInput progInput = ScreenFormHelpers.CreateHorizontalField(left, "Value", "255", focusValidator, _ => onEvaluateProg());
		progInput.OnValueChanged = _ => onEvaluateProg();
		TextMeshProUGUI progOutput = ScreenDisplayBuilder.CreateResultWell(left, "DEC / HEX / BIN", "---", height: -1f, fontSize: 12f);

		BureaucracyUiHelpers.CreateLabel(right, "PREFAB HASH", 11f, muted: true, bold: true);
		ScreenInlineInput hashInput = ScreenFormHelpers.CreateHorizontalField(right, "Prefab", "StructureAirlock", focusValidator, _ => onEvaluateHash());
		hashInput.OnValueChanged = _ => onEvaluateHash();
		TextMeshProUGUI hashOutput = ScreenDisplayBuilder.CreateResultWell(right, "CRC32 HASH", string.Empty, height: -1f, fontSize: 13f);

		return new ProgHashWidgets(page, progInput, progOutput, hashInput, hashOutput);
	}

	private static void AddUnitRow(Transform parent, (string Label, UnitConversionKind Kind)[] items, Action<UnitConversionKind> onConvert) {
		GameObject row = BureaucracyUiHelpers.CreateRow(parent, "UnitRow", height: 23f, spacing: 4f);
		for (int i = 0; i < items.Length; i++) {
			UnitConversionKind kind = items[i].Kind;
			BureaucracyUiHelpers.CreateBtn(row.transform, items[i].Label, () => onConvert(kind), width: -1f, height: 22f, flexWidth: true);
		}
	}
}

/// <summary>
/// Calculator suite for the PC OS using Delightful Diegetics' inline header <see cref="ScreenTabBar"/>
/// and framed split-pane layout across Standard/Scientific, Units &amp; Ideal Gas, and Programmer/HASH modes.
/// </summary>
internal sealed class CalculatorAppView : IPcAppView {
	private readonly GameObject _root;
	private readonly CalculatorKeypadPanel _keypad;
	private readonly GasUnitsWidgets _gas;
	private readonly ProgHashWidgets _prog;

	public string AppId => PcAppIds.Calc;
	public string Title => "Calc";
	public GameObject Root => _root;

	public CalculatorAppView(RectTransform stage, PcOsContext ctx) {
		_root = BureaucracyUiHelpers.CreatePage(stage, "CalcApp", spacing: 5f);
		ScreenTabBar tabBar = CalculatorFieldWidgets.BuildHeaderWithTabs(_root.transform);

		_keypad = new CalculatorKeypadPanel(
			_root.transform, "StdCalcPage", "2 + 3 * sqrt(16)",
			unlockCursor: false, focusValidator: ctx.IsOperational, desktopSplit: true);
		_gas = CalculatorEngineeringBuilder.BuildUnitsAndGasPage(_root.transform, ctx.IsOperational, SolveGas, ConvertUnit);
		_prog = CalculatorEngineeringBuilder.BuildProgrammerPage(_root.transform, ctx.IsOperational, EvaluateProgrammer, EvaluateHash);

		EvaluateProgrammer();
		EvaluateHash();
		tabBar.BindPanels(_keypad.Root, _gas.Root, _prog.Root);
	}

	public void Refresh() { }
	public void OnViewportResized(Vector2 virtualSize) { }
	public void OpenFile(string volumeId, int quotaBytes, string path) { }
	public void Dispose() { }

	public void OnDeactivated() {
		_keypad?.Blur();
		_gas.GasP?.Blur();
		_gas.GasV?.Blur();
		_gas.GasN?.Blur();
		_gas.GasT?.Blur();
		_gas.ConvInput?.Blur();
		_prog.ProgInput?.Blur();
		_prog.HashInput?.Blur();
	}

	private void ConvertUnit(UnitConversionKind kind) {
		if (!double.TryParse(_gas.ConvInput.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double val)) {
			_gas.ConvOutput.color = ScreenTheme.VariantDanger;
			_gas.ConvOutput.text = "Invalid number";
			return;
		}
		_gas.ConvOutput.color = ScreenTheme.TextPrimary;
		_gas.ConvOutput.text = EngineerTools.FormatUnitConversion(kind, val);
	}

	private void SolveGas(GasSolveTarget target) {
		double p = ParseDouble(_gas.GasP.Value);
		double v = ParseDouble(_gas.GasV.Value);
		double n = ParseDouble(_gas.GasN.Value);
		double t = ParseDouble(_gas.GasT.Value);
		if (!EngineerTools.TrySolveIdealGas(target, p, v, n, t, out double res, out string err)) {
			_gas.GasOutput.color = ScreenTheme.VariantDanger;
			_gas.GasOutput.text = "ERR: " + err;
			return;
		}
		_gas.GasOutput.color = ScreenTheme.TextPrimary;
		ApplyGasResult(target, res, res.ToString("G7", CultureInfo.InvariantCulture));
	}

	private void ApplyGasResult(GasSolveTarget target, double res, string formatted) {
		if (target == GasSolveTarget.PressureKpa) {
			_gas.GasP.SetValue(formatted);
			_gas.GasOutput.text = $"P = {UnitFormatting.FormatPressureCompact(res)} ({EngineerTools.KpaToAtm(res):0.##} atm)";
		} else if (target == GasSolveTarget.VolumeLitres) {
			_gas.GasV.SetValue(formatted);
			_gas.GasOutput.text = $"V = {formatted} L ({EngineerTools.LitresToCubicMetres(res):0.###} m3)";
		} else if (target == GasSolveTarget.Moles) {
			_gas.GasN.SetValue(formatted);
			_gas.GasOutput.text = $"n = {formatted} mol";
		} else {
			_gas.GasT.SetValue(formatted);
			_gas.GasOutput.text = $"T = {formatted} K ({EngineerTools.KelvinToCelsius(res):0.##} °C)";
		}
	}

	private void EvaluateProgrammer() {
		if (!EngineerTools.TryParseProgrammerInt(_prog.ProgInput.Value, out long val)) {
			_prog.ProgOutput.color = ScreenTheme.VariantDanger;
			_prog.ProgOutput.text = "Invalid integer";
			return;
		}
		_prog.ProgOutput.color = ScreenTheme.TextPrimary;
		string bin = EngineerTools.FormatBinary(val);
		string binSection = bin.IndexOf('\n') >= 0 ? $"BIN:\n{bin}" : $"BIN: {bin}";
		_prog.ProgOutput.text = $"DEC: {val}\nHEX: {EngineerTools.FormatHex(val)}\n{binSection}";
	}

	private void EvaluateHash() {
		string text = _prog.HashInput.Value ?? string.Empty;
		int hash = StationeersHash.Compute(text);
		_prog.HashOutput.color = ScreenTheme.TextPrimary;
		_prog.HashOutput.text = $"HASH(\"{text}\")\n\nDEC: {hash}\nHEX: {EngineerTools.FormatHex(hash)}";
	}

	private static double ParseDouble(string s) =>
		double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0.0;
}
