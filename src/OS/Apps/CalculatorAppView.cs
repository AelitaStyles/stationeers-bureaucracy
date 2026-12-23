// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System.Globalization;
using Bureaucracy.Core;
using Stationeers.ModKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS.Apps;

/// <summary>
/// Full Engineer Calculator suite for the PC OS:
/// Standard/Scientific evaluator with clickable history tape, Stationeers Units &amp; <c>PV = nRT</c> solver,
/// and 64-bit Programmer / <c>HASH("...")</c> mode.
/// </summary>
internal sealed class CalculatorAppView : IPcAppView {
	private readonly PcOsContext _ctx;
	private readonly GameObject _root;

	private readonly Button[] _modeTabs = new Button[3];
	private readonly GameObject[] _modePages = new GameObject[3];
	private readonly CalculatorKeypadPanel _keypad;

	private ScreenInlineInput _gasP;
	private ScreenInlineInput _gasV;
	private ScreenInlineInput _gasN;
	private ScreenInlineInput _gasT;
	private TextMeshProUGUI _gasOutput;

	private ScreenInlineInput _progInput;
	private TextMeshProUGUI _progOutput;
	private ScreenInlineInput _hashInput;
	private TextMeshProUGUI _hashOutput;

	public string AppId => PcAppIds.Calc;
	public string Title => "Calc";
	public GameObject Root => _root;

	public CalculatorAppView(RectTransform stage, PcOsContext ctx) {
		_ctx = ctx;
		_root = BureaucracyUiHelpers.CreatePage(stage, "CalcApp");

		GameObject tabs = BureaucracyUiHelpers.CreateRow(_root.transform, "CalcTabs", height: 26f);
		_modeTabs[0] = BureaucracyUiHelpers.CreateBtn(tabs.transform, "Standard / Sci", () => ShowMode(0), width: 112f);
		_modeTabs[1] = BureaucracyUiHelpers.CreateBtn(tabs.transform, "Units & PV=nRT", () => ShowMode(1), width: 118f);
		_modeTabs[2] = BureaucracyUiHelpers.CreateBtn(tabs.transform, "Prog / HASH", () => ShowMode(2), width: 102f);

		_keypad = new CalculatorKeypadPanel(_root.transform, "StdCalcPage", "2 + 3 * sqrt(16)", unlockCursor: false, focusValidator: _ctx.IsOperational);
		_modePages[0] = _keypad.Root;
		_modePages[1] = BuildUnitsAndGasPage(_root.transform);
		_modePages[2] = BuildProgrammerPage(_root.transform);
		ShowMode(0);
	}

	public void Refresh() { }
	public void OnViewportResized(Vector2 virtualSize) { }
	public void OpenFile(string volumeId, int quotaBytes, string path) { }
	public void Dispose() { }

	public void OnDeactivated() {
		_keypad?.Blur();
		_gasP?.Blur();
		_gasV?.Blur();
		_gasN?.Blur();
		_gasT?.Blur();
		_progInput?.Blur();
		_hashInput?.Blur();
	}

	private void ShowMode(int index) {
		for (int i = 0; i < 3; i++) {
			_modePages[i].SetActive(i == index);
			BureaucracyUiHelpers.SetBtnActive(_modeTabs[i], i == index);
		}
	}

	private GameObject BuildUnitsAndGasPage(Transform parent) {
		GameObject page = BureaucracyUiHelpers.CreatePage(parent, "GasPage");
		BureaucracyUiHelpers.CreateLabel(page.transform, "PV = nRT", 11.5f, muted: true, bold: true);
		_gasP = CreateNamedField(page.transform, "P (kPa)", "100");
		_gasV = CreateNamedField(page.transform, "V (L)", "1000");
		_gasN = CreateNamedField(page.transform, "n (mol)", "41.0");
		_gasT = CreateNamedField(page.transform, "T (K)", "293.15");

		GameObject btnRow = BureaucracyUiHelpers.CreateRow(page.transform, "SolveBtns", height: 26f);
		BureaucracyUiHelpers.CreateBtn(btnRow.transform, "Solve P", () => SolveGas(GasSolveTarget.PressureKpa), width: 72f);
		BureaucracyUiHelpers.CreateBtn(btnRow.transform, "Solve V", () => SolveGas(GasSolveTarget.VolumeLitres), width: 72f);
		BureaucracyUiHelpers.CreateBtn(btnRow.transform, "Solve n", () => SolveGas(GasSolveTarget.Moles), width: 72f);
		BureaucracyUiHelpers.CreateBtn(btnRow.transform, "Solve T", () => SolveGas(GasSolveTarget.TemperatureKelvin), width: 72f);

		_gasOutput = BureaucracyUiHelpers.CreateLabel(page.transform, string.Empty, 12f, accent: true, bold: true);
		return page;
	}

	private void SolveGas(GasSolveTarget target) {
		double p = ParseDouble(_gasP.Value);
		double v = ParseDouble(_gasV.Value);
		double n = ParseDouble(_gasN.Value);
		double t = ParseDouble(_gasT.Value);
		if (!EngineerTools.TrySolveIdealGas(target, p, v, n, t, out double res, out string err)) {
			_gasOutput.text = "ERR: " + err;
			return;
		}
		string formatted = res.ToString("G7", CultureInfo.InvariantCulture);
		ApplyGasResult(target, res, formatted);
	}

	private void ApplyGasResult(GasSolveTarget target, double res, string formatted) {
		if (target == GasSolveTarget.PressureKpa) {
			_gasP.SetValue(formatted);
			_gasOutput.text = $"P = {UnitFormatting.FormatPressureCompact(res)} ({EngineerTools.KpaToAtm(res):0.##} atm)";
		} else if (target == GasSolveTarget.VolumeLitres) {
			_gasV.SetValue(formatted);
			_gasOutput.text = $"V = {formatted} L ({EngineerTools.LitresToCubicMetres(res):0.###} m3)";
		} else if (target == GasSolveTarget.Moles) {
			_gasN.SetValue(formatted);
			_gasOutput.text = $"n = {formatted} mol";
		} else {
			_gasT.SetValue(formatted);
			_gasOutput.text = $"T = {formatted} K ({EngineerTools.KelvinToCelsius(res):0.##} C)";
		}
	}

	private GameObject BuildProgrammerPage(Transform parent) {
		GameObject page = BureaucracyUiHelpers.CreatePage(parent, "ProgPage", spacing: 6f);
		BureaucracyUiHelpers.CreateLabel(page.transform, "BASE CONVERTER", 11.5f, muted: true, bold: true);
		_progInput = CreateNamedField(page.transform, "Value", "255");
		BureaucracyUiHelpers.CreateBtn(page.transform, "Convert", EvaluateProgrammer, width: 84f);
		_progOutput = BureaucracyUiHelpers.CreateLabel(page.transform, "DEC: 255 | HEX: 0xFF", 11.5f, accent: true);

		BureaucracyUiHelpers.CreateLabel(page.transform, "PREFAB HASH", 11.5f, muted: true, bold: true);
		_hashInput = CreateNamedField(page.transform, "Prefab", "StructureAirlock");
		BureaucracyUiHelpers.CreateBtn(page.transform, "Compute HASH", EvaluateHash, width: 110f);
		_hashOutput = BureaucracyUiHelpers.CreateLabel(page.transform, $"HASH = {StationeersHash.Compute("StructureAirlock")}", 12f, accent: true, bold: true);
		return page;
	}

	private void EvaluateProgrammer() {
		if (!EngineerTools.TryParseProgrammerInt(_progInput.Value, out long val)) {
			_progOutput.text = "Invalid integer";
			return;
		}
		_progOutput.text = $"DEC: {val}\nHEX: {EngineerTools.FormatHex(val)}\nBIN: {EngineerTools.FormatBinary32(val)}";
	}

	private void EvaluateHash() {
		string text = _hashInput.Value ?? string.Empty;
		int hash = StationeersHash.Compute(text);
		_hashOutput.text = $"HASH(\"{text}\") = {hash} ({EngineerTools.FormatHex(hash)})";
	}

	private ScreenInlineInput CreateNamedField(Transform parent, string label, string initial) {
		GameObject row = BureaucracyUiHelpers.CreateRow(parent, "Field_" + label, height: 26f);
		TextMeshProUGUI lbl = BureaucracyUiHelpers.CreateLabel(row.transform, label, 11.5f, muted: true, bold: true);
		lbl.gameObject.AddComponent<LayoutElement>().minWidth = 76f;
		return BureaucracyUiHelpers.CreateInput(row.transform, label, initial, height: 24f, focusValidator: _ctx.IsOperational);
	}

	private static double ParseDouble(string s) =>
		double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0.0;
}
