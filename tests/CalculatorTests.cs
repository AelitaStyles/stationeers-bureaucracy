// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Bureaucracy.Core;
using Stationeers.ModKit;
using Xunit;

namespace Bureaucracy.Tests;

public sealed class CalculatorTests {
	[Fact]
	public void CalculatorEngineAndGasSolverWork() {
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
		Assert.Equal(StationeersHash.Compute("StructureAirlock"), StationeersHash.Compute("StructureAirlock"));
	}

	[Fact]
	public void ScientificNotationRoundTripsThroughHistory() {
		CalculatorEngine calc = new();
		Assert.True(calc.TryEvaluate("1e-5 * 2e5", out double sciVal, out _, out _));
		Assert.Equal(2.0, sciVal, 6);

		Assert.True(calc.TryEvaluate("1 / 100000", out _, out string formatted, out _));
		Assert.True(calc.TryEvaluate(formatted + " * 100000", out double roundTrip, out _, out _));
		Assert.Equal(1.0, roundTrip, 6);
	}

	[Fact]
	public void UnitConversionsAndFormattingCoverAllDirections() {
		Assert.Equal(293.15, EngineerTools.ConvertUnit(UnitConversionKind.CelsiusToKelvin, 20.0), 4);
		Assert.Equal(20.0, EngineerTools.ConvertUnit(UnitConversionKind.KelvinToCelsius, 293.15), 4);

		Assert.Equal(1.5, EngineerTools.ConvertUnit(UnitConversionKind.KpaToMpa, 1500.0), 6);
		Assert.Equal(1500.0, EngineerTools.ConvertUnit(UnitConversionKind.MpaToKpa, 1.5), 6);

		Assert.Equal(1.0, EngineerTools.ConvertUnit(UnitConversionKind.KpaToAtm, 101.325), 6);
		Assert.Equal(101.325, EngineerTools.ConvertUnit(UnitConversionKind.AtmToKpa, 1.0), 6);

		Assert.Equal(4.5, EngineerTools.ConvertUnit(UnitConversionKind.WattsToKilowatts, 4500.0), 6);
		Assert.Equal(4500.0, EngineerTools.ConvertUnit(UnitConversionKind.KilowattsToWatts, 4.5), 6);

		Assert.Equal(12.0, EngineerTools.ConvertUnit(UnitConversionKind.JoulesToKilojoules, 12000.0), 6);
		Assert.Equal(12000.0, EngineerTools.ConvertUnit(UnitConversionKind.KilojoulesToJoules, 12.0), 6);

		Assert.Equal(2.5, EngineerTools.ConvertUnit(UnitConversionKind.LitresToCubicMetres, 2500.0), 6);
		Assert.Equal(2500.0, EngineerTools.ConvertUnit(UnitConversionKind.CubicMetresToLitres, 2.5), 6);

		Assert.Equal("20 °C = 293.15 K", EngineerTools.FormatUnitConversion(UnitConversionKind.CelsiusToKelvin, 20.0));
		Assert.Equal("5000 W = 5 kW", EngineerTools.FormatUnitConversion(UnitConversionKind.WattsToKilowatts, 5000.0));
		Assert.Equal("1000 J = 1 kJ", EngineerTools.FormatUnitConversion(UnitConversionKind.JoulesToKilojoules, 1000.0));
	}

	[Fact]
	public void FormatBinaryHandles32BitAnd64BitValues() {
		Assert.Equal("0b00000000_00000000_00000000_11111111", EngineerTools.FormatBinary(255L));
		Assert.Equal("0b11111111_11111111_11111111_11111111", EngineerTools.FormatBinary(-1L));
		Assert.Equal("0b11111111_11111111_11111111_11111111", EngineerTools.FormatBinary(uint.MaxValue));

		Assert.Equal(
			"HI: 0b00000000_00000000_00000000_00000001\nLO: 0b00000000_00000000_00000000_00000000",
			EngineerTools.FormatBinary(0x1_0000_0000L)
		);
		Assert.Equal(
			"HI: 0b11111111_11111111_11111111_11111111\nLO: 0b00000000_00000000_00000000_00000000",
			EngineerTools.FormatBinary(-0x1_0000_0000L)
		);
		Assert.Equal(
			"HI: 0b10000000_00000000_00000000_00000000\nLO: 0b00000000_00000000_00000000_00000000",
			EngineerTools.FormatBinary(long.MinValue)
		);
	}
}
