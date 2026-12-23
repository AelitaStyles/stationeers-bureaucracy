// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Bureaucracy.Core;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS;

/// <summary>
/// Reusable Standard and Scientific calculator keypad with expression input, result readout,
/// and clickable history tape shared by <see cref="Apps.CalculatorAppView"/> and
/// <see cref="Cartridges.CalculatorCartridgeAdapter"/>.
/// </summary>
internal sealed class CalculatorKeypadPanel {
	private static readonly string[][] KeypadRows = {
		new[] { "7", "8", "9", "/", "sqrt(" },
		new[] { "4", "5", "6", "*", "^" },
		new[] { "1", "2", "3", "-", "(" },
		new[] { "0", ".", "pi", "+", ")" },
		new[] { "sin(", "cos(", "tan(", "log(", "ans" }
	};

	private readonly CalculatorEngine _engine = new();
	private readonly ScreenInlineInput _exprInput;
	private readonly TextMeshProUGUI _resultLabel;
	private readonly RectTransform _historyContent;

	/// <summary>Root page GameObject containing the keypad and history tape.</summary>
	public GameObject Root { get; }

	/// <summary>Scroll view backing the clickable history tape (used for Tablet wheel scrolling).</summary>
	public ScrollRect HistoryScroll { get; }

	/// <summary>Builds the calculator keypad panel inside <paramref name="parent"/>.</summary>
	public CalculatorKeypadPanel(
		Transform parent,
		string pageName,
		string placeholder,
		bool unlockCursor,
		Func<bool> focusValidator,
		float keySpacing = 3f,
		float keyWidth = 42f
	) {
		Root = BureaucracyUiHelpers.CreatePage(parent, pageName, spacing: 4f);

		GameObject inputRow = BureaucracyUiHelpers.CreateRow(Root.transform, "ExprRow", height: 28f, spacing: keySpacing);
		_exprInput = BureaucracyUiHelpers.CreateInput(
			inputRow.transform,
			placeholder,
			string.Empty,
			onSubmitted: EvaluateExpr,
			height: 26f,
			fontSize: 13f,
			unlockCursor: unlockCursor,
			focusValidator: focusValidator
		);
		BureaucracyUiHelpers.CreateBtn(inputRow.transform, "=", () => EvaluateExpr(_exprInput.Value), width: 32f, height: 26f);
		BureaucracyUiHelpers.CreateBtn(inputRow.transform, "C", () => _exprInput.SetValue(string.Empty), width: 26f, height: 26f);

		_resultLabel = BureaucracyUiHelpers.CreateLabel(Root.transform, "= 0", 16f, accent: true, bold: true);

		for (int i = 0; i < KeypadRows.Length; i++) {
			AddKeyRow(Root.transform, KeypadRows[i], keySpacing, keyWidth);
		}

		(HistoryScroll, _historyContent, _) = BureaucracyUiHelpers.CreateScrollList(Root.transform);
	}

	/// <summary>Blurs the expression input field when the enclosing screen deactivates.</summary>
	public void Blur() => _exprInput?.Blur();

	private void AddKeyRow(Transform parent, string[] tokens, float spacing, float keyWidth) {
		GameObject row = BureaucracyUiHelpers.CreateRow(parent, "KeyRow", height: 24f, spacing: spacing);
		for (int i = 0; i < tokens.Length; i++) {
			string tok = tokens[i];
			BureaucracyUiHelpers.CreateBtn(
				row.transform,
				tok,
				() => _exprInput.SetValue((_exprInput.Value ?? string.Empty) + tok),
				width: keyWidth,
				height: 22f,
				flexWidth: true
			);
		}
	}

	private void EvaluateExpr(string expr) {
		if (_engine.TryEvaluate(expr, out _, out string formatted, out string error)) {
			_resultLabel.text = "= " + formatted;
			RebuildHistory();
		} else {
			_resultLabel.text = "ERR: " + error;
		}
	}

	private void RebuildHistory() {
		BureaucracyUiHelpers.ClearChildren(_historyContent);
		for (int i = _engine.History.Count - 1; i >= 0; i--) {
			CalcHistoryEntry entry = _engine.History[i];
			BureaucracyUiHelpers.CreateListRow(
				_historyContent,
				$"{entry.Expression} = {entry.Result}",
				() => _exprInput.SetValue(entry.Result),
				height: 20f
			);
		}
	}
}
