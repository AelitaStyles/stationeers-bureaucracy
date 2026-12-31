// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Bureaucracy.Core;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS;

internal enum CalcKeyRole {
	Digit,
	Function,
	Operator,
	Clear,
	Backspace,
	Equals
}

internal readonly struct CalcKeySpec {
	public readonly string Label;
	public readonly string Token;
	public readonly CalcKeyRole Role;
	public readonly float Weight;

	public CalcKeySpec(string label, string token, CalcKeyRole role, float weight = 1f) {
		Label = label;
		Token = token;
		Role = role;
		Weight = weight;
	}
}

internal readonly struct KeypadWidgets {
	public readonly GameObject Root;
	public readonly ScreenInlineInput ExprInput;
	public readonly TextMeshProUGUI ResultLabel;
	public readonly GameObject KeypadBlock;
	public readonly GameObject HistoryPane;
	public readonly ScrollRect HistoryScroll;
	public readonly RectTransform HistoryContent;

	public KeypadWidgets(
		GameObject root,
		ScreenInlineInput exprInput,
		TextMeshProUGUI resultLabel,
		GameObject keypadBlock,
		GameObject historyPane,
		ScrollRect historyScroll,
		RectTransform historyContent
	) {
		Root = root;
		ExprInput = exprInput;
		ResultLabel = resultLabel;
		KeypadBlock = keypadBlock;
		HistoryPane = historyPane;
		HistoryScroll = historyScroll;
		HistoryContent = historyContent;
	}
}

/// <summary>Builds the colour-coded calculator keypad grid for <see cref="CalculatorKeypadBuilder"/>.</summary>
internal static class CalculatorGridBuilder {
	private static readonly ColorBlock SciKeyColors = UiTheme.CreateColorBlock(
		normal: ScreenTheme.WellFill,
		highlighted: ScreenTheme.RowFill,
		pressed: ScreenTheme.LcdBlack,
		disabled: UiTheme.WithAlpha(ScreenTheme.WellFill, 0.4f)
	);

	private static readonly ColorBlock DigitKeyColors = UiTheme.CreateColorBlock(
		normal: ScreenTheme.VariantNeutral,
		highlighted: Color.Lerp(ScreenTheme.VariantNeutral, Color.white, 0.2f),
		pressed: ScreenTheme.RowFill,
		disabled: UiTheme.WithAlpha(ScreenTheme.VariantNeutral, 0.4f)
	);

	private static readonly CalcKeySpec[][] KeypadRows = {
		new[] {
			new CalcKeySpec("sin", "sin(", CalcKeyRole.Function),
			new CalcKeySpec("cos", "cos(", CalcKeyRole.Function),
			new CalcKeySpec("tan", "tan(", CalcKeyRole.Function),
			new CalcKeySpec("log", "log(", CalcKeyRole.Function),
			new CalcKeySpec("sqrt", "sqrt(", CalcKeyRole.Function)
		},
		new[] {
			new CalcKeySpec("(", "(", CalcKeyRole.Function),
			new CalcKeySpec(")", ")", CalcKeyRole.Function),
			new CalcKeySpec("^", "^", CalcKeyRole.Function),
			new CalcKeySpec("pi", "pi", CalcKeyRole.Function),
			new CalcKeySpec("ans", "ans", CalcKeyRole.Function)
		},
		new[] {
			new CalcKeySpec("7", "7", CalcKeyRole.Digit),
			new CalcKeySpec("8", "8", CalcKeyRole.Digit),
			new CalcKeySpec("9", "9", CalcKeyRole.Digit),
			new CalcKeySpec("/", "/", CalcKeyRole.Operator),
			new CalcKeySpec("C", null, CalcKeyRole.Clear)
		},
		new[] {
			new CalcKeySpec("4", "4", CalcKeyRole.Digit),
			new CalcKeySpec("5", "5", CalcKeyRole.Digit),
			new CalcKeySpec("6", "6", CalcKeyRole.Digit),
			new CalcKeySpec("*", "*", CalcKeyRole.Operator),
			new CalcKeySpec("BS", null, CalcKeyRole.Backspace)
		},
		new[] {
			new CalcKeySpec("1", "1", CalcKeyRole.Digit),
			new CalcKeySpec("2", "2", CalcKeyRole.Digit),
			new CalcKeySpec("3", "3", CalcKeyRole.Digit),
			new CalcKeySpec("-", "-", CalcKeyRole.Operator),
			new CalcKeySpec("+", "+", CalcKeyRole.Operator)
		},
		new[] {
			new CalcKeySpec("0", "0", CalcKeyRole.Digit, weight: 2f),
			new CalcKeySpec(".", ".", CalcKeyRole.Digit),
			new CalcKeySpec("=", null, CalcKeyRole.Equals, weight: 2f)
		}
	};

	public static GameObject Build(Transform parent, float spacing, Action<CalcKeySpec> onKeyPressed) {
		GameObject grid = UiPrimitives.CreateChild(parent, "KeypadGrid", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
		UiPrimitives.ConfigureVerticalLayout(grid.GetComponent<VerticalLayoutGroup>(), spacing: spacing, expandHeight: true);
		LayoutElement le = grid.GetComponent<LayoutElement>();
		le.flexibleWidth = 1f;
		le.flexibleHeight = 1f;

		for (int i = 0; i < KeypadRows.Length; i++) {
			AddKeyRow(grid.transform, KeypadRows[i], spacing, onKeyPressed);
		}
		return grid;
	}

	private static void AddKeyRow(Transform parent, CalcKeySpec[] specs, float spacing, Action<CalcKeySpec> onKeyPressed) {
		GameObject row = UiPrimitives.CreateChild(parent, "KeyRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
		UiPrimitives.ConfigureHorizontalLayout(row.GetComponent<HorizontalLayoutGroup>(), spacing: spacing, expandHeight: true);
		LayoutElement rowLe = row.GetComponent<LayoutElement>();
		rowLe.flexibleWidth = 1f;
		rowLe.flexibleHeight = 1f;
		rowLe.minHeight = 24f;

		for (int i = 0; i < specs.Length; i++) {
			CreateKeyButton(row.transform, specs[i], onKeyPressed);
		}
	}

	private static void CreateKeyButton(Transform parent, CalcKeySpec spec, Action<CalcKeySpec> onKeyPressed) {
		if (spec.Role == CalcKeyRole.Backspace) {
			Button bsBtn = BureaucracyUiHelpers.CreateIconBtn(
				parent, "Key_Backspace", BureaucracyIcons.Backspace, () => onKeyPressed(spec), size: 28f, variant: ScreenVariant.Neutral, iconSize: 16f);
			ApplyKeyLayout(bsBtn.GetComponent<LayoutElement>(), spec.Weight);
			return;
		}

		ScreenVariant variant = ResolveKeyVariant(spec.Role);
		float fontSize = spec.Role == CalcKeyRole.Digit || spec.Role == CalcKeyRole.Equals ? 13.5f : 11.5f;
		Button btn = BureaucracyUiHelpers.CreateBtn(
			parent, spec.Label, () => onKeyPressed(spec), width: -1f, height: -1f, variant: variant, fontSize: fontSize);
		if (spec.Role == CalcKeyRole.Function) btn.colors = SciKeyColors;
		else if (spec.Role == CalcKeyRole.Digit) btn.colors = DigitKeyColors;
		ApplyKeyLayout(btn.GetComponent<LayoutElement>(), spec.Weight);
	}

	private static void ApplyKeyLayout(LayoutElement le, float weight) {
		le.minWidth = 0f;
		le.preferredWidth = 0f;
		le.minHeight = 24f;
		le.preferredHeight = -1f;
		le.flexibleWidth = weight;
		le.flexibleHeight = 1f;
	}

	private static ScreenVariant ResolveKeyVariant(CalcKeyRole role) => role switch {
		CalcKeyRole.Operator => ScreenVariant.Info,
		CalcKeyRole.Clear => ScreenVariant.Danger,
		CalcKeyRole.Equals => ScreenVariant.Accent,
		_ => ScreenVariant.Neutral
	};
}

/// <summary>Static UI hierarchy builder for <see cref="CalculatorKeypadPanel"/>.</summary>
internal static class CalculatorKeypadBuilder {
	public static KeypadWidgets Build(
		Transform parent,
		string pageName,
		string placeholder,
		bool unlockCursor,
		Func<bool> focusValidator,
		bool desktopSplit,
		float keySpacing,
		Action<string> onEvaluate,
		Action<CalcKeySpec> onKeyPressed,
		Action onClearHistory
	) {
		GameObject root = BureaucracyUiHelpers.CreatePage(parent, pageName, spacing: 5f);

		Transform calcHost = root.transform;
		Transform histHost = root.transform;
		if (desktopSplit) {
			var (left, right) = ScreenLayoutBuilder.CreateSplitPane(
				root.transform,
				name: "CalcSplit",
				leftWeight: 0.60f,
				leftMinWidth: 230f,
				leftPreferredWidth: 310f,
				rightMinWidth: 160f,
				rightPreferredWidth: 200f,
				panePadding: 7,
				paneSpacing: 6f,
				gap: 6f
			);
			calcHost = left;
			histHost = right;
		}

		var (exprInput, resultLabel) = BuildDisplayWell(calcHost, placeholder, unlockCursor, focusValidator, onEvaluate);
		GameObject keypadBlock = CalculatorGridBuilder.Build(calcHost, keySpacing, onKeyPressed);
		var (historyScroll, historyContent, historyPane) = CalculatorHistoryBuilder.Build(histHost, desktopSplit, onClearHistory);
		if (!desktopSplit) {
			historyPane.SetActive(false);
		}
		return new KeypadWidgets(root, exprInput, resultLabel, keypadBlock, historyPane, historyScroll, historyContent);
	}

	private static (ScreenInlineInput Input, TextMeshProUGUI Result) BuildDisplayWell(
		Transform parent,
		string placeholder,
		bool unlockCursor,
		Func<bool> focusValidator,
		Action<string> onEvaluate
	) {
		GameObject well = ScreenLayoutBuilder.CreateLcdWell(parent, "CalcDisplay", height: 64f, padX: 8, padY: 5, spacing: 3f);
		ScreenInlineInput input = BureaucracyUiHelpers.CreateInput(
			well.transform, placeholder, string.Empty, onSubmitted: onEvaluate,
			height: 24f, fontSize: 12.5f, unlockCursor: unlockCursor, focusValidator: focusValidator);
		Image inputBg = input.GetComponent<Image>();
		if (inputBg != null) {
			inputBg.sprite = ScreenAssets.FlatFill;
			inputBg.color = Color.clear;
		}
		Selectable inputSel = input.GetComponent<Selectable>();
		if (inputSel != null) {
			inputSel.transition = Selectable.Transition.None;
		}

		TextMeshProUGUI result = UiPrimitives.CreateLabel(well.transform, "0", 22f, ScreenTheme.TextPrimary, FontStyles.Bold);
		result.alignment = TextAlignmentOptions.MidlineRight;
		result.enableWordWrapping = false;
		result.enableAutoSizing = true;
		result.fontSizeMin = 13f;
		result.fontSizeMax = 22f;
		result.raycastTarget = false;
		UiPrimitives.SetFixedHeight(result.gameObject.AddComponent<LayoutElement>(), 26f, flexibleWidth: 1f);
		return (input, result);
	}
}

/// <summary>Builds the clickable history tape panel for <see cref="CalculatorKeypadBuilder"/>.</summary>
internal static class CalculatorHistoryBuilder {
	public static (ScrollRect Scroll, RectTransform Content, GameObject RootObj) Build(
		Transform parent,
		bool isEmbeddedSplit,
		Action onClearHistory
	) {
		GameObject container = isEmbeddedSplit
			? parent.gameObject
			: ScreenBuilder.CreateFramedPanel(parent, "HistoryPanel", padding: 6, spacing: 5f).gameObject;
		if (!isEmbeddedSplit) {
			LayoutElement le = container.GetComponent<LayoutElement>();
			le.flexibleWidth = 1f;
			le.flexibleHeight = 1f;
		}

		GameObject header = BureaucracyUiHelpers.CreateRow(container.transform, "HistoryHeader", height: 22f, spacing: 5f);
		UiPrimitives.CreateInlineIcon(header.transform, "HistIcon", BureaucracyIcons.History, 13f, ScreenTheme.TextMuted);
		BureaucracyUiHelpers.CreateLabel(header.transform, "HISTORY", 10.5f, muted: true, bold: true, flexWidth: true);
		BureaucracyUiHelpers.CreateIconBtn(header.transform, "ClearHistBtn", BureaucracyIcons.DeleteSweep, onClearHistory, size: 21f);

		var (scroll, content, _) = BureaucracyUiHelpers.CreateScrollList(container.transform, height: -1f, showStepButtons: false, itemSpacing: 2f, showFrame: false);
		return (scroll, content, container);
	}
}

/// <summary>
/// Reusable Standard and Scientific calculator keypad with unified <c>LcdBlack</c> display,
/// colour-coded key clusters, backspace support, and clickable history tape.
/// </summary>
internal sealed class CalculatorKeypadPanel {
	private readonly CalculatorEngine _engine = new();
	private readonly KeypadWidgets _ui;
	private bool _showingHistoryOnly;

	/// <summary>Root page GameObject containing the calculator panel.</summary>
	public GameObject Root => _ui.Root;

	/// <summary>Scroll view backing the clickable history tape (used for Tablet wheel scrolling).</summary>
	public ScrollRect HistoryScroll => _ui.HistoryScroll;

	/// <summary>Whether the compact handheld layout is currently showing the History tape instead of the keypad.</summary>
	public bool IsShowingHistoryOnly => _showingHistoryOnly;

	/// <summary>Builds the calculator keypad panel inside <paramref name="parent"/>.</summary>
	public CalculatorKeypadPanel(
		Transform parent,
		string pageName,
		string placeholder,
		bool unlockCursor,
		Func<bool> focusValidator,
		bool desktopSplit = true,
		float keySpacing = 4f
	) {
		_ui = CalculatorKeypadBuilder.Build(
			parent, pageName, placeholder, unlockCursor, focusValidator, desktopSplit, keySpacing,
			EvaluateExpr, HandleKeyPressed, ClearHistory);
		RebuildHistory();
	}

	/// <summary>Blurs the expression input field when the enclosing screen deactivates.</summary>
	public void Blur() => _ui.ExprInput?.Blur();

	/// <summary>Toggles between Keypad and History tape in compact handheld mode.</summary>
	public void SetHistoryVisible(bool visible) {
		_showingHistoryOnly = visible;
		if (_ui.KeypadBlock != null) _ui.KeypadBlock.SetActive(!visible);
		if (_ui.HistoryPane != null) _ui.HistoryPane.SetActive(visible);
	}

	private void HandleKeyPressed(CalcKeySpec spec) {
		if (spec.Role == CalcKeyRole.Clear) {
			ClearExpression();
		} else if (spec.Role == CalcKeyRole.Backspace) {
			BackspaceExpression();
		} else if (spec.Role == CalcKeyRole.Equals) {
			EvaluateExpr(_ui.ExprInput.Value);
		} else {
			_ui.ExprInput.SetValue((_ui.ExprInput.Value ?? string.Empty) + spec.Token);
		}
	}

	private void ClearExpression() {
		_ui.ExprInput.SetValue(string.Empty);
		_ui.ResultLabel.color = ScreenTheme.TextPrimary;
		_ui.ResultLabel.text = "0";
	}

	private void BackspaceExpression() {
		string cur = _ui.ExprInput.Value ?? string.Empty;
		if (cur.Length > 0) {
			_ui.ExprInput.SetValue(cur.Substring(0, cur.Length - 1));
		}
	}

	private void ClearHistory() {
		_engine.ClearHistory();
		RebuildHistory();
	}

	private void EvaluateExpr(string expr) {
		if (_engine.TryEvaluate(expr, out _, out string formatted, out string error)) {
			_ui.ResultLabel.color = ScreenTheme.TextPrimary;
			_ui.ResultLabel.text = formatted;
			RebuildHistory();
		} else {
			_ui.ResultLabel.color = ScreenTheme.VariantDanger;
			_ui.ResultLabel.text = "ERR: " + error;
		}
	}

	private void RebuildHistory() {
		BureaucracyUiHelpers.ClearChildren(_ui.HistoryContent);
		if (_engine.History.Count == 0) {
			ScreenListBuilder.CreateEmptyState(_ui.HistoryContent, "No calculations yet", minHeight: 48f);
			return;
		}
		for (int i = _engine.History.Count - 1; i >= 0; i--) {
			CalcHistoryEntry entry = _engine.History[i];
			BureaucracyUiHelpers.CreateListRow(
				_ui.HistoryContent,
				entry.Expression,
				() => {
					_ui.ExprInput.SetValue(entry.Result);
					if (_showingHistoryOnly) SetHistoryVisible(false);
				},
				rightTag: "= " + entry.Result,
				selected: false,
				height: 24f
			);
		}
	}
}
