// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Stationeers.ModKit;

namespace Bureaucracy.Core;

/// <summary>Evaluated display value of a spreadsheet cell.</summary>
public readonly struct CellValue {
	/// <summary>Formatted display string shown in the grid.</summary>
	public string Display { get; }

	/// <summary>Numeric value when <see cref="IsNumber"/> is <c>true</c>.</summary>
	public double Number { get; }

	/// <summary>Whether the cell evaluated to a finite number.</summary>
	public bool IsNumber { get; }

	/// <summary>Whether the cell evaluated to an error code (such as <c>#DIV/0!</c> or <c>#CYCLE!</c>).</summary>
	public bool IsError { get; }

	/// <summary>Creates a numeric cell value.</summary>
	public static CellValue FromNumber(double value) {
		if (double.IsNaN(value) || double.IsInfinity(value)) {
			return FromError("#DIV/0!");
		}
		double clean = Math.Abs(value) < 1e-12 ? 0.0 : value;
		return new CellValue(clean.ToString("G10", CultureInfo.InvariantCulture), clean, true, false);
	}

	/// <summary>Creates a plain-text cell value.</summary>
	public static CellValue FromText(string text) => new(text ?? string.Empty, 0.0, false, false);

	/// <summary>Creates an error cell value.</summary>
	public static CellValue FromError(string code) => new(code, 0.0, false, true);

	private CellValue(string display, double number, bool isNumber, bool isError) {
		Display = display;
		Number = number;
		IsNumber = isNumber;
		IsError = isError;
	}
}

/// <summary>
/// Evaluates formulas and cell references over a <see cref="SpreadsheetDocument"/>
/// with cycle detection and Stationeers-focused functions (<c>SUM</c>, <c>AVG</c>, <c>MIN</c>,
/// <c>MAX</c>, <c>COUNT</c>, <c>ROUND</c>, <c>ABS</c>, <c>IF</c>, <c>C2K</c>, <c>K2C</c>, <c>HASH</c>).
/// </summary>
public sealed class SpreadsheetEvaluator {
	private readonly SpreadsheetDocument _doc;
	private readonly Dictionary<CellCoord, CellValue> _cache = new();
	private readonly HashSet<CellCoord> _visiting = new();

	/// <summary>Creates an evaluator bound to <paramref name="document"/>.</summary>
	public SpreadsheetEvaluator(SpreadsheetDocument document) {
		_doc = document ?? new SpreadsheetDocument();
	}

	/// <summary>Clears cached cell evaluations after an edit.</summary>
	public void Invalidate() {
		_cache.Clear();
		_visiting.Clear();
	}

	/// <summary>Evaluates the cell at <paramref name="coord"/>.</summary>
	public CellValue Evaluate(CellCoord coord) {
		if (_cache.TryGetValue(coord, out CellValue cached)) {
			return cached;
		}
		if (!_visiting.Add(coord)) {
			return CellValue.FromError("#CYCLE!");
		}

		CellValue result = EvaluateUncached(coord);
		_visiting.Remove(coord);
		_cache[coord] = result;
		return result;
	}

	private CellValue EvaluateUncached(CellCoord coord) {
		string raw = _doc.GetRaw(coord);
		if (string.IsNullOrEmpty(raw)) {
			return CellValue.FromText(string.Empty);
		}
		if (raw[0] != '=') {
			return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double num)
				? CellValue.FromNumber(num)
				: CellValue.FromText(raw);
		}
		FormulaParser parser = new(raw.Substring(1), this);
		return parser.ParseRoot();
	}

	internal List<CellValue> ExpandRange(CellCoord start, CellCoord end) {
		List<CellValue> values = new();
		int c0 = Math.Min(start.Col, end.Col);
		int c1 = Math.Max(start.Col, end.Col);
		int r0 = Math.Min(start.Row, end.Row);
		int r1 = Math.Max(start.Row, end.Row);
		for (int r = r0; r <= r1; r++) {
			for (int c = c0; c <= c1; c++) {
				values.Add(Evaluate(new CellCoord(c, r)));
			}
		}
		return values;
	}

	private sealed class FormulaParser {
		private readonly string _src;
		private readonly SpreadsheetEvaluator _eval;
		private int _pos;

		public FormulaParser(string src, SpreadsheetEvaluator eval) {
			_src = src ?? string.Empty;
			_eval = eval;
		}

		public CellValue ParseRoot() {
			SkipWhitespace();
			if (_pos >= _src.Length) {
				return CellValue.FromText(string.Empty);
			}
			CellValue val = ParseComparison();
			SkipWhitespace();
			return _pos < _src.Length && !val.IsError ? CellValue.FromError("#ERR!") : val;
		}

		private CellValue ParseComparison() {
			CellValue left = ParseAddSub();
			SkipWhitespace();
			string op = TryReadComparisonOp();
			if (op == null) {
				return left;
			}
			CellValue right = ParseAddSub();
			if (left.IsError) return left;
			if (right.IsError) return right;
			return EvaluateComparison(left, op, right);
		}

		private string TryReadComparisonOp() {
			if (_pos >= _src.Length) return null;
			if (_pos + 1 < _src.Length) {
				string two = _src.Substring(_pos, 2);
				if (two == "<>" || two == "<=" || two == ">=") {
					_pos += 2;
					return two;
				}
			}
			char one = _src[_pos];
			if (one == '=' || one == '<' || one == '>') {
				_pos++;
				return one.ToString();
			}
			return null;
		}

		private static CellValue EvaluateComparison(CellValue left, string op, CellValue right) {
			int cmp = left.IsNumber && right.IsNumber
				? left.Number.CompareTo(right.Number)
				: string.Compare(left.Display, right.Display, StringComparison.OrdinalIgnoreCase);
			bool matched = op switch {
				"=" => cmp == 0,
				"<>" => cmp != 0,
				"<" => cmp < 0,
				"<=" => cmp <= 0,
				">" => cmp > 0,
				">=" => cmp >= 0,
				_ => false
			};
			return CellValue.FromNumber(matched ? 1.0 : 0.0);
		}

		private CellValue ParseAddSub() {
			CellValue left = ParseMulDiv();
			while (!left.IsError) {
				SkipWhitespace();
				if (_pos >= _src.Length || (_src[_pos] != '+' && _src[_pos] != '-')) {
					break;
				}
				char op = _src[_pos++];
				CellValue right = ParseMulDiv();
				if (right.IsError) return right;
				if (!left.IsNumber || !right.IsNumber) return CellValue.FromError("#ERR!");
				left = CellValue.FromNumber(op == '+' ? left.Number + right.Number : left.Number - right.Number);
			}
			return left;
		}

		private CellValue ParseMulDiv() {
			CellValue left = ParsePower();
			while (!left.IsError && TryConsumeMulDivOp(out char op)) {
				left = ApplyMulDiv(left, op, ParsePower());
			}
			return left;
		}

		private bool TryConsumeMulDivOp(out char op) {
			SkipWhitespace();
			if (_pos < _src.Length && (_src[_pos] == '*' || _src[_pos] == '/')) {
				op = _src[_pos++];
				return true;
			}
			op = '\0';
			return false;
		}

		private static CellValue ApplyMulDiv(CellValue left, char op, CellValue right) {
			if (right.IsError) return right;
			if (!left.IsNumber || !right.IsNumber) return CellValue.FromError("#ERR!");
			if (op == '/' && Math.Abs(right.Number) < 1e-15) return CellValue.FromError("#DIV/0!");
			return CellValue.FromNumber(op == '*' ? left.Number * right.Number : left.Number / right.Number);
		}

		private CellValue ParsePower() {
			CellValue left = ParseUnary();
			SkipWhitespace();
			if (!left.IsError && _pos < _src.Length && _src[_pos] == '^') {
				_pos++;
				CellValue right = ParsePower();
				if (right.IsError) return right;
				if (!left.IsNumber || !right.IsNumber) return CellValue.FromError("#ERR!");
				return CellValue.FromNumber(Math.Pow(left.Number, right.Number));
			}
			return left;
		}

		private CellValue ParseUnary() {
			SkipWhitespace();
			if (_pos < _src.Length && (_src[_pos] == '-' || _src[_pos] == '+')) {
				char op = _src[_pos++];
				CellValue val = ParseUnary();
				if (val.IsError) return val;
				if (!val.IsNumber) return CellValue.FromError("#ERR!");
				return op == '-' ? CellValue.FromNumber(-val.Number) : val;
			}
			return ParsePrimary();
		}

		private CellValue ParsePrimary() {
			SkipWhitespace();
			if (_pos >= _src.Length) {
				return CellValue.FromError("#ERR!");
			}
			char ch = _src[_pos];
			if (ch == '(') {
				return ParseParenthesised();
			}
			if (ch == '"') {
				return ParseStringLiteral();
			}
			if (char.IsDigit(ch) || ch == '.') {
				return ParseNumberLiteral();
			}
			if (char.IsLetter(ch)) {
				return ParseIdentifierOrFunction();
			}
			return CellValue.FromError("#ERR!");
		}

		private CellValue ParseParenthesised() {
			_pos++;
			CellValue inner = ParseComparison();
			SkipWhitespace();
			if (_pos >= _src.Length || _src[_pos] != ')') {
				return CellValue.FromError("#ERR!");
			}
			_pos++;
			return inner;
		}

		private CellValue ParseStringLiteral() {
			_pos++;
			StringBuilder sb = new();
			while (_pos < _src.Length && _src[_pos] != '"') {
				sb.Append(_src[_pos++]);
			}
			if (_pos >= _src.Length) {
				return CellValue.FromError("#ERR!");
			}
			_pos++;
			return CellValue.FromText(sb.ToString());
		}

		private CellValue ParseNumberLiteral() {
			int start = _pos;
			while (_pos < _src.Length && (char.IsDigit(_src[_pos]) || _src[_pos] == '.')) {
				_pos++;
			}
			TryConsumeExponent();
			string token = _src.Substring(start, _pos - start);
			return double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double num)
				? CellValue.FromNumber(num)
				: CellValue.FromError("#ERR!");
		}

		private void TryConsumeExponent() {
			if (_pos >= _src.Length || (_src[_pos] != 'e' && _src[_pos] != 'E')) {
				return;
			}
			int saved = _pos;
			_pos++;
			if (_pos < _src.Length && (_src[_pos] == '+' || _src[_pos] == '-')) {
				_pos++;
			}
			int digitsStart = _pos;
			while (_pos < _src.Length && char.IsDigit(_src[_pos])) {
				_pos++;
			}
			if (_pos == digitsStart) {
				_pos = saved;
			}
		}

		private CellValue ParseIdentifierOrFunction() {
			int start = _pos;
			while (_pos < _src.Length && (char.IsLetterOrDigit(_src[_pos]) || _src[_pos] == '_')) {
				_pos++;
			}
			string ident = _src.Substring(start, _pos - start);
			SkipWhitespace();
			if (_pos < _src.Length && _src[_pos] == '(') {
				return ParseFunctionCall(ident.ToUpperInvariant());
			}
			return CellCoord.TryParse(ident, out CellCoord coord)
				? _eval.Evaluate(coord)
				: CellValue.FromError("#REF!");
		}

		private CellValue ParseFunctionCall(string name) {
			_pos++;
			List<CellValue> args = new();
			SkipWhitespace();
			if (_pos < _src.Length && _src[_pos] != ')') {
				ReadFunctionArguments(args);
			}
			SkipWhitespace();
			if (_pos >= _src.Length || _src[_pos] != ')') {
				return CellValue.FromError("#ERR!");
			}
			_pos++;
			return EvaluateFunction(name, args);
		}

		private void ReadFunctionArguments(List<CellValue> args) {
			while (true) {
				SkipWhitespace();
				if (TryParseRangeArg(args)) {
					// Range expanded into args.
				} else {
					args.Add(ParseComparison());
				}
				SkipWhitespace();
				if (_pos < _src.Length && _src[_pos] == ',') {
					_pos++;
					continue;
				}
				break;
			}
		}

		private bool TryParseRangeArg(List<CellValue> args) {
			int saved = _pos;
			int start = _pos;
			while (_pos < _src.Length && char.IsLetterOrDigit(_src[_pos])) _pos++;
			string first = _src.Substring(start, _pos - start);
			if (_pos < _src.Length && _src[_pos] == ':' && CellCoord.TryParse(first, out CellCoord c0)) {
				_pos++;
				int secondStart = _pos;
				while (_pos < _src.Length && char.IsLetterOrDigit(_src[_pos])) _pos++;
				string second = _src.Substring(secondStart, _pos - secondStart);
				if (CellCoord.TryParse(second, out CellCoord c1)) {
					args.AddRange(_eval.ExpandRange(c0, c1));
					return true;
				}
			}
			_pos = saved;
			return false;
		}

		private void SkipWhitespace() {
			while (_pos < _src.Length && char.IsWhiteSpace(_src[_pos])) {
				_pos++;
			}
		}
	}

	/// <summary>Evaluates a built-in spreadsheet function call.</summary>
	public static CellValue EvaluateFunction(string name, List<CellValue> args) {
		if (name == "IF") {
			return EvalIf(args);
		}
		foreach (CellValue v in args) {
			if (v.IsError) return v;
		}
		if (name == "HASH") {
			return args.Count == 1 ? CellValue.FromNumber(StationeersHash.Compute(args[0].Display)) : CellValue.FromError("#ERR!");
		}
		return name switch {
			"SUM" => EvalAggregate(args, AggregateMode.Sum),
			"AVG" or "AVERAGE" => EvalAggregate(args, AggregateMode.Avg),
			"MIN" => EvalAggregate(args, AggregateMode.Min),
			"MAX" => EvalAggregate(args, AggregateMode.Max),
			"COUNT" => EvalAggregate(args, AggregateMode.Count),
			"ROUND" => EvalRound(args),
			"ABS" => EvalUnaryNum(args, Math.Abs),
			"C2K" => EvalUnaryNum(args, c => c + 273.15),
			"K2C" => EvalUnaryNum(args, k => k - 273.15),
			_ => CellValue.FromError("#NAME?")
		};
	}

	private enum AggregateMode { Sum, Avg, Min, Max, Count }

	private static CellValue EvalAggregate(List<CellValue> args, AggregateMode mode) {
		double sum = 0.0;
		double min = double.PositiveInfinity;
		double max = double.NegativeInfinity;
		int count = 0;
		for (int i = 0; i < args.Count; i++) {
			if (!args[i].IsNumber) continue;
			double n = args[i].Number;
			sum += n;
			if (n < min) min = n;
			if (n > max) max = n;
			count++;
		}
		return mode switch {
			AggregateMode.Sum => CellValue.FromNumber(sum),
			AggregateMode.Count => CellValue.FromNumber(count),
			AggregateMode.Avg => count > 0 ? CellValue.FromNumber(sum / count) : CellValue.FromError("#DIV/0!"),
			AggregateMode.Min => count > 0 ? CellValue.FromNumber(min) : CellValue.FromNumber(0.0),
			AggregateMode.Max => count > 0 ? CellValue.FromNumber(max) : CellValue.FromNumber(0.0),
			_ => CellValue.FromError("#ERR!")
		};
	}

	private static CellValue EvalIf(List<CellValue> args) {
		if (args.Count < 2 || args.Count > 3) return CellValue.FromError("#ERR!");
		if (args[0].IsError) return args[0];
		bool truthy = args[0].IsNumber ? Math.Abs(args[0].Number) > 1e-12 : !string.IsNullOrEmpty(args[0].Display);
		if (truthy) return args[1];
		return args.Count == 3 ? args[2] : CellValue.FromNumber(0.0);
	}

	private static CellValue EvalRound(List<CellValue> args) {
		if (args.Count < 1 || args.Count > 2 || !args[0].IsNumber) return CellValue.FromError("#ERR!");
		int digits = args.Count == 2 && args[1].IsNumber ? Math.Max(0, Math.Min(10, (int)Math.Round(args[1].Number))) : 0;
		return CellValue.FromNumber(Math.Round(args[0].Number, digits, MidpointRounding.AwayFromZero));
	}

	private static CellValue EvalUnaryNum(List<CellValue> args, Func<double, double> fn) {
		if (args.Count != 1 || !args[0].IsNumber) return CellValue.FromError("#ERR!");
		return CellValue.FromNumber(fn(args[0].Number));
	}
}
