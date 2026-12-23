// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Bureaucracy.Core;
using Stationeers.ModKit;
using Xunit;

namespace Bureaucracy.Tests;

public sealed class SpreadsheetAndCalculatorTests {
	[Fact]
	public void SpreadsheetEvaluatesFormulasRangesAndStationeersHelpers() {
		SpreadsheetDocument doc = new();
		doc.SetRaw(0, 0, "10");
		doc.SetRaw(0, 1, "20");
		doc.SetRaw(0, 2, "30");
		doc.SetRaw(0, 3, "=SUM(A1:A3)");
		doc.SetRaw(1, 0, "=AVG(A1:A3)");
		doc.SetRaw(1, 1, "=IF(A4>50, C2K(20), 0)");
		doc.SetRaw(1, 2, "=HASH(\"StructureAirlock\")");
		doc.SetRaw(2, 0, "=C2+1");
		doc.SetRaw(2, 1, "=C1+1");
		doc.SetRaw(2, 2, "=10/0");

		SpreadsheetEvaluator eval = new(doc);
		Assert.Equal(60.0, eval.Evaluate(new CellCoord(0, 3)).Number, 6);
		Assert.Equal(20.0, eval.Evaluate(new CellCoord(1, 0)).Number, 6);
		Assert.Equal(293.15, eval.Evaluate(new CellCoord(1, 1)).Number, 2);
		Assert.Equal(StationeersHash.Compute("StructureAirlock"), (int)eval.Evaluate(new CellCoord(1, 2)).Number);
		Assert.Equal("#CYCLE!", eval.Evaluate(new CellCoord(2, 0)).Display);
		Assert.Equal("#DIV/0!", eval.Evaluate(new CellCoord(2, 2)).Display);

		// CSV round-trip preserves formulas.
		string csv = doc.ToCsv();
		SpreadsheetDocument reloaded = SpreadsheetDocument.FromCsv(csv);
		Assert.Equal("=SUM(A1:A3)", reloaded.GetRaw(0, 3));
	}

	[Fact]
	public void CalculatorAndEngineerToolsWork() {
		CalculatorEngine calc = new();
		Assert.True(calc.TryEvaluate("2 + 3 * 4^2", out double val, out _, out _));
		Assert.Equal(50.0, val, 6);
		Assert.True(calc.TryEvaluate("sqrt(ans + 14)", out double val2, out _, out _));
		Assert.Equal(8.0, val2, 6);
		Assert.Equal(2, calc.History.Count);

		// Ideal gas: 100 kPa * 1000 L / (R * 293.15 K) ~= 41.027 mol
		Assert.True(EngineerTools.TrySolveIdealGas(GasSolveTarget.Moles, 100.0, 1000.0, 0.0, 293.15, out double moles, out _));
		Assert.InRange(moles, 41.0, 41.1);

		// Solve back for pressure.
		Assert.True(EngineerTools.TrySolveIdealGas(GasSolveTarget.PressureKpa, 0.0, 1000.0, moles, 293.15, out double kpa, out _));
		Assert.Equal(100.0, kpa, 3);

		Assert.True(EngineerTools.TryParseProgrammerInt("0xFF", out long hex));
		Assert.Equal(255L, hex);
		Assert.Equal("0xFF", EngineerTools.FormatHex(255L));
		Assert.True(EngineerTools.TryParseProgrammerInt("0b1010", out long bin));
		Assert.Equal(10L, bin);
	}

	[Fact]
	public void ScientificNotationAndHashErrorPropagationWork() {
		CalculatorEngine calc = new();
		Assert.True(calc.TryEvaluate("1e-5 * 2e5", out double sciVal, out _, out _));
		Assert.Equal(2.0, sciVal, 6);

		// Re-evaluating a G12-formatted scientific-notation history result must succeed.
		Assert.True(calc.TryEvaluate("1 / 100000", out _, out string formatted, out _));
		Assert.True(calc.TryEvaluate(formatted + " * 100000", out double roundTrip, out _, out _));
		Assert.Equal(1.0, roundTrip, 6);

		SpreadsheetDocument doc = new();
		doc.SetRaw(0, 0, "=1.5e3 + 5e2");
		doc.SetRaw(0, 1, "=10/0");
		doc.SetRaw(0, 2, "=HASH(A2)");

		SpreadsheetEvaluator eval = new(doc);
		Assert.Equal(2000.0, eval.Evaluate(new CellCoord(0, 0)).Number, 6);
		Assert.Equal("#DIV/0!", eval.Evaluate(new CellCoord(0, 2)).Display);
	}
}
