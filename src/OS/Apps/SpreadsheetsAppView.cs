// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Bureaucracy.Core;
using Bureaucracy.Storage;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS.Apps;

/// <summary>Builds the toolbar, formula bar, and grid widgets for <see cref="SpreadsheetsAppView"/>.</summary>
internal sealed class SpreadsheetsAppWidgets {
	public const int VisibleCols = 5;
	public const int VisibleRows = 10;

	public GameObject Root;
	public TextMeshProUGUI TitleLabel;
	public TextMeshProUGUI CellRefLabel;
	public ScreenInlineInput FormulaInput;
	public TextMeshProUGUI StatusLabel;
	public readonly TextMeshProUGUI[] ColHeaders = new TextMeshProUGUI[VisibleCols];
	public readonly TextMeshProUGUI[] RowHeaders = new TextMeshProUGUI[VisibleRows];
	public readonly Button[,] CellButtons = new Button[VisibleRows, VisibleCols];

	/// <summary>Constructs the spreadsheet UI hierarchy inside <paramref name="stage"/>.</summary>
	public static SpreadsheetsAppWidgets Build(
		RectTransform stage,
		Func<bool> isOperational,
		Action onNew,
		Action onSave,
		Action onSaveAs,
		Action<int> onPanCols,
		Action<int> onPanRows,
		Action<string> onCommitFormula,
		Action<int, int> onSelectCell
	) {
		SpreadsheetsAppWidgets w = new() { Root = BureaucracyUiHelpers.CreatePage(stage, "SheetsApp", spacing: 4f) };
		w.TitleLabel = BuildToolbar(w.Root.transform, onNew, onSave, onSaveAs, onPanCols, onPanRows);
		(w.CellRefLabel, w.FormulaInput) = BuildFormulaBar(w.Root.transform, isOperational, onCommitFormula);
		BuildGrid(w, onSelectCell);
		w.StatusLabel = BureaucracyUiHelpers.CreateLabel(w.Root.transform, string.Empty, 10.5f, muted: true);
		return w;
	}

	private static TextMeshProUGUI BuildToolbar(
		Transform parent,
		Action onNew,
		Action onSave,
		Action onSaveAs,
		Action<int> onPanCols,
		Action<int> onPanRows
	) {
		GameObject bar = BureaucracyUiHelpers.CreateRow(parent, "SheetBar", height: 26f, spacing: 3f);
		TextMeshProUGUI title = BureaucracyUiHelpers.CreateLabel(bar.transform, "C:/sheets/untitled.csv", 11.5f, bold: true, flexWidth: true);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "New", onNew, width: 38f);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "Save", onSave, width: 42f);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "SaveAs", onSaveAs, width: 52f);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "<C", () => onPanCols(-1), width: 28f);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "C>", () => onPanCols(1), width: 28f);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "^R", () => onPanRows(-5), width: 28f);
		BureaucracyUiHelpers.CreateBtn(bar.transform, "vR", () => onPanRows(5), width: 28f);
		return title;
	}

	private static (TextMeshProUGUI RefLabel, ScreenInlineInput Input) BuildFormulaBar(
		Transform parent,
		Func<bool> isOperational,
		Action<string> onCommitFormula
	) {
		GameObject row = BureaucracyUiHelpers.CreateRow(parent, "FormulaBar", height: 28f);
		TextMeshProUGUI refLbl = BureaucracyUiHelpers.CreateLabel(row.transform, "A1", 12f, accent: true, bold: true);
		refLbl.gameObject.AddComponent<LayoutElement>().minWidth = 34f;
		ScreenInlineInput input = BureaucracyUiHelpers.CreateInput(row.transform, "Value or =SUM(A1:A5)", string.Empty, onSubmitted: onCommitFormula, focusValidator: isOperational);
		BureaucracyUiHelpers.CreateBtn(row.transform, "Set", () => onCommitFormula(input.Value), width: 38f, height: 26f);
		return (refLbl, input);
	}

	private static void BuildGrid(SpreadsheetsAppWidgets w, Action<int, int> onSelectCell) {
		GameObject headerRow = BureaucracyUiHelpers.CreateRow(w.Root.transform, "ColHeaders", height: 20f, spacing: 2f);
		BureaucracyUiHelpers.CreateLabel(headerRow.transform, string.Empty, 11f, muted: true).gameObject.AddComponent<LayoutElement>().minWidth = 26f;
		for (int c = 0; c < VisibleCols; c++) {
			TextMeshProUGUI lbl = BureaucracyUiHelpers.CreateLabel(headerRow.transform, string.Empty, 11f, muted: true, bold: true, flexWidth: true);
			lbl.alignment = TextAlignmentOptions.Center;
			w.ColHeaders[c] = lbl;
		}
		for (int r = 0; r < VisibleRows; r++) {
			GameObject rowGo = BureaucracyUiHelpers.CreateRow(w.Root.transform, $"GridRow{r}", height: 24f, spacing: 2f);
			TextMeshProUGUI rowHdr = BureaucracyUiHelpers.CreateLabel(rowGo.transform, string.Empty, 11f, muted: true, bold: true);
			rowHdr.alignment = TextAlignmentOptions.Right;
			rowHdr.gameObject.AddComponent<LayoutElement>().minWidth = 26f;
			w.RowHeaders[r] = rowHdr;
			for (int c = 0; c < VisibleCols; c++) {
				int vr = r;
				int vc = c;
				w.CellButtons[r, c] = BureaucracyUiHelpers.CreateBtn(rowGo.transform, string.Empty, () => onSelectCell(vr, vc), width: 40f, height: 22f, flexWidth: true);
			}
		}
	}
}

/// <summary>
/// Pure formula spreadsheet application (A-Z by 64 rows, CSV/sheet VFS persistence)
/// with a live formula bar, viewport paging, and Stationeers-focused functions.
/// </summary>
internal sealed class SpreadsheetsAppView : IPcAppView {
	private readonly PcOsContext _ctx;
	private readonly SpreadsheetsAppWidgets _ui;

	private SpreadsheetDocument _doc = new();
	private SpreadsheetEvaluator _eval;
	private string _volumeId;
	private int _quotaBytes;
	private string _currentPath = "/sheets/untitled.csv";
	private CellCoord _selected = new(0, 0);
	private int _colOffset;
	private int _rowOffset;
	private int _loadToken;

	public string AppId => PcAppIds.Sheets;
	public string Title => "Sheets";
	public GameObject Root => _ui.Root;

	public SpreadsheetsAppView(RectTransform stage, PcOsContext ctx) {
		_ctx = ctx;
		_volumeId = ctx.Board.VolumeId;
		_quotaBytes = VfsQuotas.PcInternalBytes;
		_eval = new SpreadsheetEvaluator(_doc);
		_ui = SpreadsheetsAppWidgets.Build(
			stage, ctx.IsOperational, OnNewClicked, OnSaveClicked, OnSaveAsClicked,
			PanCols, PanRows, CommitFormula, SelectVisibleCell);
		VfsClientCache.OnOperationError += HandleOperationError;
		RefreshGrid();
	}

	public void OpenFile(string volumeId, int quotaBytes, string path) {
		_volumeId = volumeId;
		_quotaBytes = quotaBytes;
		_currentPath = path;
		_ui.TitleLabel.text = $"{_ctx.GetDrivePrefix(volumeId)}{path}";
		_ui.StatusLabel.text = "Loading...";
		int token = ++_loadToken;
		VfsClientCache.RequestFile(volumeId, quotaBytes, path, (_, found, content) => {
			if (token != _loadToken || _ui.Root == null) return;
			_doc = found ? SpreadsheetDocument.FromCsv(content) : new SpreadsheetDocument();
			_eval = new SpreadsheetEvaluator(_doc);
			_selected = new CellCoord(0, 0);
			_colOffset = 0;
			_rowOffset = 0;
			SyncFormulaBar();
			RefreshGrid();
			_ui.StatusLabel.text = found ? "Loaded" : "New sheet";
		});
	}

	public void Refresh() { }
	public void OnDeactivated() => _ui.FormulaInput?.Blur();
	public void OnViewportResized(Vector2 virtualSize) { }

	public void Dispose() {
		_loadToken++;
		VfsClientCache.OnOperationError -= HandleOperationError;
	}

	private void SelectVisibleCell(int vr, int vc) {
		_selected = new CellCoord(_colOffset + vc, _rowOffset + vr);
		SyncFormulaBar();
		RefreshGrid();
	}

	private void CommitFormula(string raw) {
		_doc.SetRaw(_selected, raw ?? string.Empty);
		_eval.Invalidate();
		RefreshGrid();
	}

	private void SyncFormulaBar() {
		_ui.CellRefLabel.text = _selected.ToA1();
		_ui.FormulaInput.SetValue(_doc.GetRaw(_selected));
	}

	private void RefreshGrid() {
		for (int c = 0; c < SpreadsheetsAppWidgets.VisibleCols; c++) {
			_ui.ColHeaders[c].text = ((char)('A' + _colOffset + c)).ToString();
		}
		for (int r = 0; r < SpreadsheetsAppWidgets.VisibleRows; r++) {
			int actualRow = _rowOffset + r;
			_ui.RowHeaders[r].text = (actualRow + 1).ToString();
			for (int c = 0; c < SpreadsheetsAppWidgets.VisibleCols; c++) {
				CellCoord coord = new(_colOffset + c, actualRow);
				BureaucracyUiHelpers.SetBtnLabel(_ui.CellButtons[r, c], _eval.Evaluate(coord).Display);
				BureaucracyUiHelpers.SetBtnActive(_ui.CellButtons[r, c], coord.Equals(_selected));
			}
		}
	}

	private void PanCols(int delta) {
		_colOffset = Mathf.Clamp(_colOffset + delta, 0, SpreadsheetDocument.MaxCols - SpreadsheetsAppWidgets.VisibleCols);
		RefreshGrid();
	}

	private void PanRows(int delta) {
		_rowOffset = Mathf.Clamp(_rowOffset + delta, 0, SpreadsheetDocument.MaxRows - SpreadsheetsAppWidgets.VisibleRows);
		RefreshGrid();
	}

	private void OnNewClicked() {
		_loadToken++;
		_doc = new SpreadsheetDocument();
		_eval = new SpreadsheetEvaluator(_doc);
		_volumeId = _ctx.Board.VolumeId;
		_quotaBytes = VfsQuotas.PcInternalBytes;
		_currentPath = "/sheets/untitled.csv";
		_selected = new CellCoord(0, 0);
		_colOffset = 0;
		_rowOffset = 0;
		_ui.TitleLabel.text = "C:/sheets/untitled.csv";
		_ui.StatusLabel.text = "New sheet";
		SyncFormulaBar();
		RefreshGrid();
	}

	private void OnSaveClicked() {
		VfsResult res = VfsClientCache.WriteFile(_volumeId, _quotaBytes, _currentPath, _doc.ToCsv());
		_ui.StatusLabel.text = res.Ok ? $"Saved {_ctx.GetDrivePrefix(_volumeId)}{_currentPath}" : res.Error;
	}

	private void OnSaveAsClicked() {
		_ctx.PromptText("Save Sheet As", "/sheets/alloys.csv", _currentPath, raw => {
			if (!VfsPathHelper.TryResolveFilePath(raw, ".csv", "/sheets", out string resolved, out string err)) {
				_ui.StatusLabel.text = err;
				return;
			}
			_currentPath = resolved;
			_ui.TitleLabel.text = $"{_ctx.GetDrivePrefix(_volumeId)}{_currentPath}";
			OnSaveClicked();
		});
	}

	private void HandleOperationError(string volumeId, string error) {
		if (_ui.Root != null && string.Equals(volumeId, _volumeId, StringComparison.OrdinalIgnoreCase)) {
			_ui.StatusLabel.text = error;
		}
	}
}
