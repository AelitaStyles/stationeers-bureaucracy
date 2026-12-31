// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Globalization;
using System.Text;

namespace Bureaucracy.Core;

/// <summary>
/// Pure path normalisation, validation, and parent/leaf splitting for Bureaucracy VFS paths.
/// </summary>
public static class VfsPathHelper {
	private static readonly char[] ForbiddenChars = { '\\', ':', '*', '?', '"', '<', '>', '|', '\0', '\r', '\n', '\t' };

	/// <summary>
	/// Normalises <paramref name="rawPath"/> into a canonical leading-slash VFS path
	/// (for example <c>/docs/plan.md</c> or <c>/</c>), returning <c>false</c> if invalid or containing traversal.
	/// </summary>
	public static bool TryNormalise(string rawPath, out string normalised, out string error) {
		normalised = "/";
		error = string.Empty;
		if (string.IsNullOrWhiteSpace(rawPath)) {
			return true;
		}

		string trimmed = rawPath.Trim().Replace('\\', '/');
		string[] rawSegments = trimmed.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
		if (rawSegments.Length == 0) {
			return true;
		}

		StringBuilder sb = new(trimmed.Length + 1);
		for (int i = 0; i < rawSegments.Length; i++) {
			string seg = rawSegments[i].Trim();
			if (!IsValidSegment(seg, out error)) {
				return false;
			}
			sb.Append('/').Append(seg);
		}
		normalised = sb.ToString();
		return true;
	}

	/// <summary>Validates a single path segment (file or folder name).</summary>
	public static bool IsValidSegment(string segment, out string error) {
		error = string.Empty;
		if (string.IsNullOrWhiteSpace(segment)) {
			error = "Name cannot be empty.";
			return false;
		}
		if (segment == "." || segment == ".." || segment.Contains("..")) {
			error = "Path traversal is not permitted.";
			return false;
		}
		if (segment.Length > 64) {
			error = "Name exceeds 64 characters.";
			return false;
		}
		if (segment.IndexOfAny(ForbiddenChars) >= 0 || segment.IndexOf('/') >= 0) {
			error = "Name contains invalid characters.";
			return false;
		}
		return true;
	}

	/// <summary>Returns the parent directory path of a normalised VFS path (<c>/</c> for root children).</summary>
	public static string GetParentDirectory(string normalisedPath) {
		if (string.IsNullOrEmpty(normalisedPath) || normalisedPath == "/") {
			return "/";
		}
		int lastSlash = normalisedPath.LastIndexOf('/');
		return lastSlash <= 0 ? "/" : normalisedPath.Substring(0, lastSlash);
	}

	/// <summary>Returns the leaf filename or folder name of a normalised VFS path.</summary>
	public static string GetLeafName(string normalisedPath) {
		if (string.IsNullOrEmpty(normalisedPath) || normalisedPath == "/") {
			return string.Empty;
		}
		int lastSlash = normalisedPath.LastIndexOf('/');
		return lastSlash < 0 ? normalisedPath : normalisedPath.Substring(lastSlash + 1);
	}

	/// <summary>Combines a normalised directory path with a validated child segment.</summary>
	public static string Combine(string directoryPath, string childName) {
		string dir = string.IsNullOrEmpty(directoryPath) ? "/" : directoryPath;
		return dir == "/" ? "/" + childName : dir + "/" + childName;
	}

	/// <summary>
	/// Resolves a user-entered file name or path against <paramref name="baseDirectory"/>,
	/// appending <paramref name="defaultExtension"/> when the leaf has no extension,
	/// and validates the resulting normalised VFS path.
	/// </summary>
	public static bool TryResolveFilePath(
		string rawInput,
		string defaultExtension,
		string baseDirectory,
		out string normalisedPath,
		out string error
	) {
		normalisedPath = string.Empty;
		if (string.IsNullOrWhiteSpace(rawInput)) {
			error = "File name cannot be empty.";
			return false;
		}
		string trimmed = rawInput.Trim().Replace('\\', '/');
		string candidate = trimmed.StartsWith("/", StringComparison.Ordinal)
			? trimmed
			: Combine(baseDirectory, trimmed);
		if (!TryNormalise(candidate, out string norm, out error)) {
			return false;
		}
		if (norm == "/") {
			error = "File name cannot be empty.";
			return false;
		}
		if (!string.IsNullOrEmpty(defaultExtension) && string.IsNullOrEmpty(GetExtension(norm))) {
			string ext = defaultExtension.StartsWith(".", StringComparison.Ordinal) ? defaultExtension : "." + defaultExtension;
			if (!TryNormalise(norm + ext, out norm, out error)) {
				return false;
			}
		}
		normalisedPath = norm;
		return true;
	}

	/// <summary>Returns the lowercase file extension including leading dot, or empty string.</summary>
	public static string GetExtension(string path) {
		string leaf = GetLeafName(path);
		int dot = leaf.LastIndexOf('.');
		return dot > 0 && dot < leaf.Length - 1 ? leaf.Substring(dot).ToLowerInvariant() : string.Empty;
	}

	/// <summary>Sanitises a user-supplied disk label to at most 16 safe uppercase characters.</summary>
	public static string SanitiseVolumeLabel(string rawLabel) {
		if (string.IsNullOrWhiteSpace(rawLabel)) {
			return "DATA_DISK";
		}
		StringBuilder sb = new(16);
		string trimmed = rawLabel.Trim();
		for (int i = 0; i < trimmed.Length && sb.Length < 16; i++) {
			char c = trimmed[i];
			if (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ' ') {
				sb.Append(char.ToUpperInvariant(c));
			}
		}
		string result = sb.ToString().Trim();
		return result.Length > 0 ? result : "DATA_DISK";
	}

	/// <summary>Formats a byte count in human-scaled B, KB, or MB.</summary>
	public static string FormatBytes(int bytes) => Stationeers.ModKit.UnitFormatting.FormatBytes(bytes);
}
