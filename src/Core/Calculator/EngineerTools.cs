// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Globalization;

namespace Bureaucracy.Core;

/// <summary>Target unknown for the <c>PV = nRT</c> ideal gas solver.</summary>
public enum GasSolveTarget {
	/// <summary>Solve for pressure <c>P</c> in kPa.</summary>
	PressureKpa,
	/// <summary>Solve for volume <c>V</c> in litres.</summary>
	VolumeLitres,
	/// <summary>Solve for gas amount <c>n</c> in moles.</summary>
	Moles,
	/// <summary>Solve for temperature <c>T</c> in Kelvin.</summary>
	TemperatureKelvin
}

/// <summary>
/// Stationeers engineering helpers for the PC Calculator app:
/// unit conversions, <c>PV = nRT</c> ideal gas solver, and 64-bit programmer/IC10 tools.
/// </summary>
public static class EngineerTools {
	/// <summary>Ideal gas constant <c>R</c> in kPa·L/(mol·K) matching Stationeers atmospherics.</summary>
	public const double GasConstantR = 8.314462618;

	/// <summary>Converts Celsius to Kelvin.</summary>
	public static double CelsiusToKelvin(double celsius) => celsius + 273.15;

	/// <summary>Converts Kelvin to Celsius.</summary>
	public static double KelvinToCelsius(double kelvin) => kelvin - 273.15;

	/// <summary>Converts kilopascals to megapascals.</summary>
	public static double KpaToMpa(double kpa) => kpa / 1000.0;

	/// <summary>Converts kilopascals to standard atmospheres (101.325 kPa).</summary>
	public static double KpaToAtm(double kpa) => kpa / 101.325;

	/// <summary>Converts watts to kilowatts.</summary>
	public static double WattsToKilowatts(double watts) => watts / 1000.0;

	/// <summary>Converts litres to cubic metres.</summary>
	public static double LitresToCubicMetres(double litres) => litres / 1000.0;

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

	/// <summary>Formats the lower 32 bits of <paramref name="value"/> as grouped binary (<c>0b...</c>).</summary>
	public static string FormatBinary32(long value) {
		string raw = Convert.ToString(unchecked((int)value), 2).PadLeft(32, '0');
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
