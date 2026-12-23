// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Bureaucracy.Core;

/// <summary>Single entry in the calculator history tape.</summary>
public readonly struct CalcHistoryEntry {
	/// <summary>Original evaluated expression.</summary>
	public string Expression { get; }

	/// <summary>Formatted numeric result.</summary>
	public string Result { get; }

	/// <summary>Creates a history entry.</summary>
	public CalcHistoryEntry(string expression, string result) {
		Expression = expression;
		Result = result;
	}
}

/// <summary>
/// Pure Standard + Scientific expression evaluator with history tape and memory register,
/// shared between the PC Calculator app and the Tablet Calculator Cartridge.
/// </summary>
public sealed class CalculatorEngine {
	private const int MaxHistory = 32;

	private readonly List<CalcHistoryEntry> _history = new();

	/// <summary>Last evaluated numeric result (available as <c>ans</c>).</summary>
	public double LastAnswer { get; private set; }

	/// <summary>Stored memory register value (<c>M+</c>/<c>M-</c>/<c>MR</c>/<c>MC</c>).</summary>
	public double Memory { get; private set; }

	/// <summary>Read-only history tape (newest entry last).</summary>
	public IReadOnlyList<CalcHistoryEntry> History => _history;

	/// <summary>Adds <paramref name="value"/> to the memory register.</summary>
	public void MemoryAdd(double value) => Memory += value;

	/// <summary>Subtracts <paramref name="value"/> from the memory register.</summary>
	public void MemorySubtract(double value) => Memory -= value;

	/// <summary>Clears the memory register.</summary>
	public void MemoryClear() => Memory = 0.0;

	/// <summary>Clears the history tape.</summary>
	public void ClearHistory() => _history.Clear();

	/// <summary>Evaluates <paramref name="expression"/> and appends to the history tape on success.</summary>
	public bool TryEvaluate(string expression, out double value, out string formatted, out string error) {
		value = 0.0;
		formatted = string.Empty;
		error = string.Empty;
		if (string.IsNullOrWhiteSpace(expression)) {
			error = "Empty expression.";
			return false;
		}
		ExprParser parser = new(expression, LastAnswer, Memory);
		if (!parser.TryParse(out value, out error)) {
			return false;
		}
		if (double.IsNaN(value) || double.IsInfinity(value)) {
			error = "Maths domain error.";
			return false;
		}
		double clean = Math.Abs(value) < 1e-12 ? 0.0 : value;
		LastAnswer = clean;
		formatted = clean.ToString("G12", CultureInfo.InvariantCulture);
		RecordHistory(expression.Trim(), formatted);
		return true;
	}

	private void RecordHistory(string expr, string result) {
		_history.Add(new CalcHistoryEntry(expr, result));
		if (_history.Count > MaxHistory) {
			_history.RemoveAt(0);
		}
	}

	private sealed class ExprParser {
		private readonly string _src;
		private readonly double _ans;
		private readonly double _mem;
		private int _pos;

		public ExprParser(string src, double ans, double mem) {
			_src = src;
			_ans = ans;
			_mem = mem;
		}

		public bool TryParse(out double result, out string error) {
			result = 0.0;
			error = string.Empty;
			try {
				result = ParseAddSub();
				SkipWs();
				if (_pos < _src.Length) {
					error = "Unexpected token.";
					return false;
				}
				return true;
			} catch (InvalidOperationException ex) {
				error = ex.Message;
				return false;
			}
		}

		private double ParseAddSub() {
			double left = ParseMulDiv();
			while (true) {
				SkipWs();
				if (_pos >= _src.Length || (_src[_pos] != '+' && _src[_pos] != '-')) {
					return left;
				}
				char op = _src[_pos++];
				double right = ParseMulDiv();
				left = op == '+' ? left + right : left - right;
			}
		}

		private double ParseMulDiv() {
			double left = ParsePower();
			while (TryConsumeMulDivOp(out char op)) {
				double right = ParsePower();
				left = ApplyMulDiv(left, op, right);
			}
			return left;
		}

		private bool TryConsumeMulDivOp(out char op) {
			SkipWs();
			if (_pos < _src.Length && (_src[_pos] == '*' || _src[_pos] == '/' || _src[_pos] == '%')) {
				op = _src[_pos++];
				return true;
			}
			op = '\0';
			return false;
		}

		private static double ApplyMulDiv(double left, char op, double right) {
			if ((op == '/' || op == '%') && Math.Abs(right) < 1e-15) {
				throw new InvalidOperationException("Division by zero.");
			}
			return op switch {
				'*' => left * right,
				'/' => left / right,
				_ => left % right
			};
		}

		private double ParsePower() {
			double left = ParseUnary();
			SkipWs();
			if (_pos < _src.Length && _src[_pos] == '^') {
				_pos++;
				return Math.Pow(left, ParsePower());
			}
			return left;
		}

		private double ParseUnary() {
			SkipWs();
			if (_pos < _src.Length && (_src[_pos] == '-' || _src[_pos] == '+')) {
				char op = _src[_pos++];
				double val = ParseUnary();
				return op == '-' ? -val : val;
			}
			return ParsePrimary();
		}

		private double ParsePrimary() {
			SkipWs();
			if (_pos >= _src.Length) {
				throw new InvalidOperationException("Incomplete expression.");
			}
			char c = _src[_pos];
			if (c == '(') {
				_pos++;
				double val = ParseAddSub();
				SkipWs();
				if (_pos >= _src.Length || _src[_pos] != ')') {
					throw new InvalidOperationException("Missing closing parenthesis.");
				}
				_pos++;
				return val;
			}
			if (char.IsDigit(c) || c == '.') {
				return ReadNumber();
			}
			if (char.IsLetter(c)) {
				return ReadIdentOrFunction();
			}
			throw new InvalidOperationException($"Unexpected '{c}'.");
		}

		private double ReadNumber() {
			int start = _pos;
			while (_pos < _src.Length && (char.IsDigit(_src[_pos]) || _src[_pos] == '.')) {
				_pos++;
			}
			TryConsumeExponent();
			string tok = _src.Substring(start, _pos - start);
			if (!double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out double num)) {
				throw new InvalidOperationException("Invalid number.");
			}
			return num;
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

		private double ReadIdentOrFunction() {
			int start = _pos;
			while (_pos < _src.Length && char.IsLetterOrDigit(_src[_pos])) {
				_pos++;
			}
			string name = _src.Substring(start, _pos - start).ToLowerInvariant();
			SkipWs();
			if (_pos < _src.Length && _src[_pos] == '(') {
				return InvokeFunction(name);
			}
			return name switch {
				"pi" => Math.PI,
				"e" => Math.E,
				"ans" => _ans,
				"mr" or "mem" => _mem,
				_ => throw new InvalidOperationException($"Unknown symbol '{name}'.")
			};
		}

		private double InvokeFunction(string name) {
			_pos++;
			double arg = ParseAddSub();
			SkipWs();
			if (_pos >= _src.Length || _src[_pos] != ')') {
				throw new InvalidOperationException("Missing ')'.");
			}
			_pos++;
			return name switch {
				"sin" => Math.Sin(arg * Math.PI / 180.0),
				"cos" => Math.Cos(arg * Math.PI / 180.0),
				"tan" => Math.Tan(arg * Math.PI / 180.0),
				"asin" => Math.Asin(arg) * 180.0 / Math.PI,
				"acos" => Math.Acos(arg) * 180.0 / Math.PI,
				"atan" => Math.Atan(arg) * 180.0 / Math.PI,
				"sqrt" => arg >= 0 ? Math.Sqrt(arg) : throw new InvalidOperationException("Negative sqrt."),
				"abs" => Math.Abs(arg),
				"log" => arg > 0 ? Math.Log10(arg) : throw new InvalidOperationException("Invalid log."),
				"ln" => arg > 0 ? Math.Log(arg) : throw new InvalidOperationException("Invalid ln."),
				"round" => Math.Round(arg, MidpointRounding.AwayFromZero),
				"floor" => Math.Floor(arg),
				"ceil" => Math.Ceiling(arg),
				_ => throw new InvalidOperationException($"Unknown function '{name}'.")
			};
		}

		private void SkipWs() {
			while (_pos < _src.Length && char.IsWhiteSpace(_src[_pos])) {
				_pos++;
			}
		}
	}
}
