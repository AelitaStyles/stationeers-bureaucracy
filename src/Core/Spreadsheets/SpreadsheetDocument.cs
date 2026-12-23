// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Bureaucracy.Core;

/// <summary>Grid coordinate (<c>0..25</c> for A..Z, <c>0..63</c> for rows 1..64).</summary>
public readonly struct CellCoord : IEquatable<CellCoord> {
	/// <summary>Zero-based column index (0 = A, 25 = Z).</summary>
	public int Col { get; }

	/// <summary>Zero-based row index (0 = row 1, 63 = row 64).</summary>
	public int Row { get; }

	/// <summary>Creates a cell coordinate.</summary>
	public CellCoord(int col, int row) {
		Col = col;
		Row = row;
	}

	/// <summary>Formats as an A1-style reference (for example <c>B12</c>).</summary>
	public string ToA1() => $"{(char)('A' + Col)}{Row + 1}";

	/// <summary>Attempts to parse an A1-style reference such as <c>C4</c> within bounds.</summary>
	public static bool TryParse(string text, out CellCoord coord) {
		coord = default;
		if (string.IsNullOrWhiteSpace(text) || text.Length < 2 || text.Length > 3) {
			return false;
		}
		char c = char.ToUpperInvariant(text[0]);
		if (c < 'A' || c > 'Z') {
			return false;
		}
		if (!int.TryParse(text.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int rowNum)) {
			return false;
		}
		if (rowNum < 1 || rowNum > SpreadsheetDocument.MaxRows) {
			return false;
		}
		coord = new CellCoord(c - 'A', rowNum - 1);
		return true;
	}

	/// <inheritdoc />
	public bool Equals(CellCoord other) => Col == other.Col && Row == other.Row;
	/// <inheritdoc />
	public override bool Equals(object obj) => obj is CellCoord other && Equals(other);
	/// <inheritdoc />
	public override int GetHashCode() => (Row * 31) + Col;
	/// <inheritdoc />
	public override string ToString() => ToA1();
}

/// <summary>
/// Sparse A-Z by 64-row spreadsheet document storing raw cell text/formulas
/// with compact CSV-compatible serialisation.
/// </summary>
public sealed class SpreadsheetDocument {
	/// <summary>Number of columns (A through Z).</summary>
	public const int MaxCols = 26;

	/// <summary>Number of rows (1 through 64).</summary>
	public const int MaxRows = 64;

	private readonly Dictionary<CellCoord, string> _cells = new();

	/// <summary>Gets the raw formula or text stored at <paramref name="coord"/>.</summary>
	public string GetRaw(CellCoord coord) => _cells.TryGetValue(coord, out string val) ? val : string.Empty;

	/// <summary>Gets the raw formula or text stored at <paramref name="col"/>, <paramref name="row"/>.</summary>
	public string GetRaw(int col, int row) => GetRaw(new CellCoord(col, row));

	/// <summary>Sets or clears the raw formula or text at <paramref name="coord"/>.</summary>
	public void SetRaw(CellCoord coord, string rawValue) {
		if (coord.Col < 0 || coord.Col >= MaxCols || coord.Row < 0 || coord.Row >= MaxRows) {
			return;
		}
		if (string.IsNullOrEmpty(rawValue)) {
			_cells.Remove(coord);
		} else {
			_cells[coord] = rawValue;
		}
	}

	/// <summary>Sets or clears the raw formula or text at <paramref name="col"/>, <paramref name="row"/>.</summary>
	public void SetRaw(int col, int row, string rawValue) => SetRaw(new CellCoord(col, row), rawValue);

	/// <summary>All currently populated cell coordinates.</summary>
	public IEnumerable<CellCoord> PopulatedCoords => _cells.Keys;

	/// <summary>Serialises the sheet to standard RFC-4180 CSV text (preserving formulas).</summary>
	public string ToCsv() {
		if (_cells.Count == 0) {
			return string.Empty;
		}
		int maxRow = 0;
		int maxCol = 0;
		foreach (CellCoord c in _cells.Keys) {
			if (c.Row > maxRow) maxRow = c.Row;
			if (c.Col > maxCol) maxCol = c.Col;
		}

		StringBuilder sb = new(256);
		for (int r = 0; r <= maxRow; r++) {
			if (r > 0) sb.Append('\n');
			for (int c = 0; c <= maxCol; c++) {
				if (c > 0) sb.Append(',');
				AppendCsvField(sb, GetRaw(c, r));
			}
		}
		return sb.ToString();
	}

	/// <summary>Parses RFC-4180 CSV text into a <see cref="SpreadsheetDocument"/>.</summary>
	public static SpreadsheetDocument FromCsv(string csv) {
		SpreadsheetDocument doc = new();
		if (string.IsNullOrEmpty(csv)) {
			return doc;
		}
		List<List<string>> rows = ParseCsvRows(csv);
		int rowCount = Math.Min(rows.Count, MaxRows);
		for (int r = 0; r < rowCount; r++) {
			int colCount = Math.Min(rows[r].Count, MaxCols);
			for (int c = 0; c < colCount; c++) {
				if (!string.IsNullOrEmpty(rows[r][c])) {
					doc.SetRaw(c, r, rows[r][c]);
				}
			}
		}
		return doc;
	}

	private static void AppendCsvField(StringBuilder sb, string value) {
		if (string.IsNullOrEmpty(value)) {
			return;
		}
		bool needsQuotes = value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0;
		if (!needsQuotes) {
			sb.Append(value);
			return;
		}
		sb.Append('"');
		for (int i = 0; i < value.Length; i++) {
			if (value[i] == '"') sb.Append("\"\"");
			else sb.Append(value[i]);
		}
		sb.Append('"');
	}

	private static List<List<string>> ParseCsvRows(string csv) {
		List<List<string>> rows = new();
		List<string> row = new();
		StringBuilder cell = new();
		bool inQuotes = false;
		int i = 0;

		while (i < csv.Length) {
			char ch = csv[i++];
			if (inQuotes) {
				inQuotes = HandleQuotedCsvChar(csv, ch, ref i, cell);
				continue;
			}
			HandlePlainCsvChar(ch, cell, rows, ref row, ref inQuotes);
		}
		if (cell.Length > 0 || row.Count > 0) {
			row.Add(cell.ToString());
			rows.Add(row);
		}
		return rows;
	}

	private static bool HandleQuotedCsvChar(string csv, char ch, ref int index, StringBuilder cell) {
		if (ch != '"') {
			cell.Append(ch);
			return true;
		}
		if (index < csv.Length && csv[index] == '"') {
			cell.Append('"');
			index++;
			return true;
		}
		return false;
	}

	private static void HandlePlainCsvChar(
		char ch,
		StringBuilder cell,
		List<List<string>> rows,
		ref List<string> row,
		ref bool inQuotes
	) {
		if (ch == '"' && cell.Length == 0) {
			inQuotes = true;
		} else if (ch == ',') {
			row.Add(cell.ToString());
			cell.Clear();
		} else if (ch == '\n') {
			row.Add(cell.ToString());
			cell.Clear();
			rows.Add(row);
			row = new List<string>();
		} else if (ch != '\r') {
			cell.Append(ch);
		}
	}
}
