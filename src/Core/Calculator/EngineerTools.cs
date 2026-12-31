// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Globalization;

namespace Bureaucracy.Core;

/// <summary>Target unknown for the <c>PV = nRT</c> ideal gas solver.</summary>
public enum GasSolveTarget {
	PressureKpa,
	VolumeLitres,
	Moles,
	TemperatureKelvin
}

/// <summary>Supported Stationeers unit conversions in the PC Calculator.</summary>
public enum UnitConversionKind {
	CelsiusToKelvin,
	KelvinToCelsius,
	KpaToMpa,
	MpaToKpa,
	KpaToAtm,
	AtmToKpa,
	WattsToKilowatts,
	KilowattsToWatts,
	JoulesToKilojoules,
	KilojoulesToJoules,
	LitresToCubicMetres,
	CubicMetresToLitres
}

/// <summary>
/// Stationeers unit conversion, <c>PV = nRT</c> ideal gas solver, and 64-bit programmer/IC10 helpers
/// for the PC Calculator app.
/// </summary>
public static class EngineerTools {
	/// <summary>Ideal gas constant <c>R</c> in kPa·L/(mol·K) matching Stationeers atmospherics.</summary>
	public const double GasConstantR = 8.314462618;

	/// <summary>Standard atmospheric pressure in kPa.</summary>
	public const double StandardAtmosphereKpa = 101.325;

	public static double CelsiusToKelvin(double celsius) => celsius + 273.15;
	public static double KelvinToCelsius(double kelvin) => kelvin - 273.15;
	public static double KpaToMpa(double kpa) => kpa / 1000.0;
	public static double MpaToKpa(double mpa) => mpa * 1000.0;
	public static double KpaToAtm(double kpa) => kpa / StandardAtmosphereKpa;
	public static double AtmToKpa(double atm) => atm * StandardAtmosphereKpa;
	public static double WattsToKilowatts(double watts) => watts / 1000.0;
	public static double KilowattsToWatts(double kilowatts) => kilowatts * 1000.0;
	public static double JoulesToKilojoules(double joules) => joules / 1000.0;
	public static double KilojoulesToJoules(double kilojoules) => kilojoules * 1000.0;
	public static double LitresToCubicMetres(double litres) => litres / 1000.0;
	public static double CubicMetresToLitres(double cubicMetres) => cubicMetres * 1000.0;

	/// <summary>Evaluates a <see cref="UnitConversionKind"/> conversion on <paramref name="value"/>.</summary>
	public static double ConvertUnit(UnitConversionKind kind, double value) => kind switch {
		UnitConversionKind.CelsiusToKelvin => CelsiusToKelvin(value),
		UnitConversionKind.KelvinToCelsius => KelvinToCelsius(value),
		UnitConversionKind.KpaToMpa => KpaToMpa(value),
		UnitConversionKind.MpaToKpa => MpaToKpa(value),
		UnitConversionKind.KpaToAtm => KpaToAtm(value),
		UnitConversionKind.AtmToKpa => AtmToKpa(value),
		UnitConversionKind.WattsToKilowatts => WattsToKilowatts(value),
		UnitConversionKind.KilowattsToWatts => KilowattsToWatts(value),
		UnitConversionKind.JoulesToKilojoules => JoulesToKilojoules(value),
		UnitConversionKind.KilojoulesToJoules => KilojoulesToJoules(value),
		UnitConversionKind.LitresToCubicMetres => LitresToCubicMetres(value),
		UnitConversionKind.CubicMetresToLitres => CubicMetresToLitres(value),
		_ => value
	};

	/// <summary>Formats a unit conversion result for display (for example <c>20 °C = 293.15 K</c>).</summary>
	public static string FormatUnitConversion(UnitConversionKind kind, double value) {
		double converted = ConvertUnit(kind, value);
		(string fromUnit, string toUnit) = GetUnitLabels(kind);
		string inText = value.ToString("G7", CultureInfo.InvariantCulture);
		string outText = converted.ToString("G7", CultureInfo.InvariantCulture);
		return $"{inText} {fromUnit} = {outText} {toUnit}";
	}

	private static (string FromUnit, string ToUnit) GetUnitLabels(UnitConversionKind kind) => kind switch {
		UnitConversionKind.CelsiusToKelvin => ("°C", "K"),
		UnitConversionKind.KelvinToCelsius => ("K", "°C"),
		UnitConversionKind.KpaToMpa => ("kPa", "MPa"),
		UnitConversionKind.MpaToKpa => ("MPa", "kPa"),
		UnitConversionKind.KpaToAtm => ("kPa", "atm"),
		UnitConversionKind.AtmToKpa => ("atm", "kPa"),
		UnitConversionKind.WattsToKilowatts => ("W", "kW"),
		UnitConversionKind.KilowattsToWatts => ("kW", "W"),
		UnitConversionKind.JoulesToKilojoules => ("J", "kJ"),
		UnitConversionKind.KilojoulesToJoules => ("kJ", "J"),
		UnitConversionKind.LitresToCubicMetres => ("L", "m3"),
		UnitConversionKind.CubicMetresToLitres => ("m3", "L"),
		_ => (string.Empty, string.Empty)
	};

	/// <summary>
	/// Solves <c>P * V = n * R * T</c> for <paramref name="target"/> using Stationeers units
	/// (kPa, litres, moles, Kelvin).
	/// </summary>
	public static bool TrySolveIdealGas(
		GasSolveTarget target,
		double pressureKpa,
		double volumeLitres,
		double moles,
		double tempKelvin,
		out double result,
		out string error
	) {
		result = 0.0;
		error = string.Empty;
		switch (target) {
			case GasSolveTarget.PressureKpa:
				if (volumeLitres <= 0.0) { error = "Volume must be > 0 L."; return false; }
				result = (moles * GasConstantR * tempKelvin) / volumeLitres;
				return true;
			case GasSolveTarget.VolumeLitres:
				if (pressureKpa <= 0.0) { error = "Pressure must be > 0 kPa."; return false; }
				result = (moles * GasConstantR * tempKelvin) / pressureKpa;
				return true;
			case GasSolveTarget.Moles:
				if (tempKelvin <= 0.0) { error = "Temperature must be > 0 K."; return false; }
				result = (pressureKpa * volumeLitres) / (GasConstantR * tempKelvin);
				return true;
			case GasSolveTarget.TemperatureKelvin:
				if (moles <= 0.0) { error = "Moles must be > 0 mol."; return false; }
				result = (pressureKpa * volumeLitres) / (moles * GasConstantR);
				return true;
			default:
				error = "Unknown target.";
				return false;
		}
	}

	/// <summary>Parses a decimal, <c>0x</c> hex, or <c>0b</c> binary signed 64-bit integer.</summary>
	public static bool TryParseProgrammerInt(string input, out long value) {
		value = 0;
		if (string.IsNullOrWhiteSpace(input)) {
			return false;
		}
		string s = input.Trim().Replace("_", string.Empty);
		if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) {
			return long.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
		}
		if (s.StartsWith("0b", StringComparison.OrdinalIgnoreCase)) {
			return TryParseBinary(s.Substring(2), out value);
		}
		return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
	}

	/// <summary>Formats a signed 64-bit integer as uppercase hexadecimal (<c>0x...</c>).</summary>
	public static string FormatHex(long value) => $"0x{value:X}";

	/// <summary>
	/// Formats <paramref name="value"/> as grouped binary (<c>0b...</c>): 32 bits when it fits cleanly in
	/// signed or unsigned 32-bit range, or full 64 bits across aligned <c>HI</c>/<c>LO</c> lines otherwise.
	/// </summary>
	public static string FormatBinary(long value) {
		if (value >= int.MinValue && value <= uint.MaxValue) {
			return Format32Bits(unchecked((uint)value));
		}
		ulong bits = unchecked((ulong)value);
		return $"HI: {Format32Bits((uint)(bits >> 32))}\nLO: {Format32Bits((uint)bits)}";
	}

	private static string Format32Bits(uint bits) {
		string raw = Convert.ToString(unchecked((int)bits), 2).PadLeft(32, '0');
		return $"0b{raw.Substring(0, 8)}_{raw.Substring(8, 8)}_{raw.Substring(16, 8)}_{raw.Substring(24, 8)}";
	}

	private static bool TryParseBinary(string bits, out long value) {
		value = 0;
		if (string.IsNullOrEmpty(bits) || bits.Length > 64) {
			return false;
		}
		ulong acc = 0;
		for (int i = 0; i < bits.Length; i++) {
			char b = bits[i];
			if (b != '0' && b != '1') {
				return false;
			}
			acc = (acc << 1) | (b == '1' ? 1UL : 0UL);
		}
		value = unchecked((long)acc);
		return true;
	}
}
