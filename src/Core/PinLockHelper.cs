// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Security.Cryptography;
using System.Text;

namespace Bureaucracy.Core;

/// <summary>
/// Validates and hashes optional 4-digit workstation PINs for <c>MotherboardPC</c>.
/// </summary>
public static class PinLockHelper {
	/// <summary>Returns <c>true</c> if <paramref name="pin"/> is exactly four ASCII digits.</summary>
	public static bool IsValidPin(string pin) {
		if (string.IsNullOrEmpty(pin) || pin.Length != 4) {
			return false;
		}
		for (int i = 0; i < 4; i++) {
			if (pin[i] < '0' || pin[i] > '9') {
				return false;
			}
		}
		return true;
	}

	/// <summary>Computes a salted SHA-256 hex digest for <paramref name="pin"/> scoped to <paramref name="volumeId"/>.</summary>
	public static string HashPin(string volumeId, string pin) {
		if (!IsValidPin(pin)) {
			return string.Empty;
		}
		string salt = string.IsNullOrEmpty(volumeId) ? "bureaucracy" : volumeId;
		byte[] bytes = Encoding.UTF8.GetBytes($"bv_pin:{salt}:{pin}");
		using SHA256 sha = SHA256.Create();
		byte[] hash = sha.ComputeHash(bytes);
		StringBuilder sb = new(hash.Length * 2);
		for (int i = 0; i < hash.Length; i++) {
			sb.Append(hash[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
		}
		return sb.ToString();
	}

	/// <summary>Verifies <paramref name="candidatePin"/> against <paramref name="storedHash"/>.</summary>
	public static bool VerifyPin(string volumeId, string candidatePin, string storedHash) {
		if (string.IsNullOrEmpty(storedHash) || !IsValidPin(candidatePin)) {
			return false;
		}
		string candidateHash = HashPin(volumeId, candidatePin);
		return string.Equals(candidateHash, storedHash, StringComparison.OrdinalIgnoreCase);
	}
}
