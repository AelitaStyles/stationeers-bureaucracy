// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Globalization;

namespace Bureaucracy.Core;

/// <summary>
/// Pure VHF packet-radio transfer pacing model (~1200 baud AFSK with framing overhead,
/// degraded further by weak RF link quality).
/// </summary>
public static class RadioTransferModel {
	/// <summary>Nominal effective payload throughput on a clean VHF link (bytes per second).</summary>
	public const double CleanBytesPerSecond = 120.0;

	/// <summary>Minimum throughput floor on a barely-holding noisy link before carrier loss.</summary>
	public const double MinNoisyBytesPerSecond = 28.0;

	/// <summary>
	/// Computes effective payload throughput in bytes/sec for a given RF <paramref name="linkQuality"/> (<c>0..1</c>).
	/// Returns <c>0</c> when <paramref name="linkQuality"/> is at or below zero (carrier lost).
	/// </summary>
	public static double ComputeBytesPerSecond(float linkQuality) {
		if (linkQuality <= 0f) {
			return 0.0;
		}
		double q = Math.Min(1.0, Math.Max(0.0, linkQuality));
		// Quadratic curve penalises noisy links with simulated packet retries.
		return MinNoisyBytesPerSecond + ((CleanBytesPerSecond - MinNoisyBytesPerSecond) * q * q);
	}

	/// <summary>Computes how many bytes advance during a <paramref name="deltaSeconds"/> tick.</summary>
	public static int ComputeTickBytes(float linkQuality, double deltaSeconds) {
		if (linkQuality <= 0f || deltaSeconds <= 0.0) {
			return 0;
		}
		double bytes = ComputeBytesPerSecond(linkQuality) * deltaSeconds;
		return Math.Max(1, (int)Math.Round(bytes));
	}

	/// <summary>Estimates remaining transfer duration in seconds.</summary>
	public static double EstimateRemainingSeconds(int bytesSent, int totalBytes, float linkQuality) {
		int remaining = Math.Max(0, totalBytes - bytesSent);
		if (remaining == 0) {
			return 0.0;
		}
		double rate = ComputeBytesPerSecond(linkQuality);
		return rate <= 0.0 ? double.PositiveInfinity : remaining / rate;
	}

	/// <summary>Computes integer completion percentage (<c>0..100</c>).</summary>
	public static int ComputePercent(int bytesSent, int totalBytes) {
		if (totalBytes <= 0) {
			return 100;
		}
		int clamped = Math.Max(0, Math.Min(totalBytes, bytesSent));
		return (int)((clamped * 100L) / totalBytes);
	}

	/// <summary>Formats a human-readable transfer status string (rate, progress, and ETA).</summary>
	public static string FormatProgress(int bytesSent, int totalBytes, float linkQuality) {
		double rate = ComputeBytesPerSecond(linkQuality);
		double eta = EstimateRemainingSeconds(bytesSent, totalBytes, linkQuality);
		string etaText = double.IsInfinity(eta) ? "--" : FormatDuration(eta);
		return string.Format(
			CultureInfo.InvariantCulture,
			"{0:0} B/s | {1} / {2} | ETA {3}",
			rate,
			FormatBytes(bytesSent),
			FormatBytes(totalBytes),
			etaText
		);
	}

	/// <summary>Formats a byte count in human-scaled B or KB.</summary>
	public static string FormatBytes(int bytes) {
		if (bytes < 1024) {
			return $"{bytes} B";
		}
		return string.Format(CultureInfo.InvariantCulture, "{0:0.0} KB", bytes / 1024.0);
	}

	/// <summary>Formats a duration in seconds as <c>Xs</c> or <c>Xm Ys</c>.</summary>
	public static string FormatDuration(double seconds) {
		int total = Math.Max(0, (int)Math.Ceiling(seconds));
		if (total < 60) {
			return $"{total}s";
		}
		int mins = total / 60;
		int secs = total % 60;
		return $"{mins}m {secs:00}s";
	}
}
