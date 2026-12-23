// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;

namespace Bureaucracy.Core;

/// <summary>Storage quota presets in bytes for Bureaucracy VFS volumes.</summary>
public static class VfsQuotas {
	/// <summary>PC Motherboard internal storage quota (512 KB).</summary>
	public const int PcInternalBytes = 512 * 1024;

	/// <summary>Formatted vanilla Data Disk storage quota (128 KB).</summary>
	public const int DataDiskBytes = 128 * 1024;

	/// <summary>Tablet Notebook Cartridge storage quota (64 KB).</summary>
	public const int NotebookCartridgeBytes = 64 * 1024;

	private const int MaxVolumeIdLength = 64;

	/// <summary>
	/// Validates a sidecar <paramref name="volumeId"/> and resolves its authoritative server-side quota
	/// from its hardware prefix (<c>pc_</c>, <c>disk_</c>, or <c>nb_</c>).
	/// </summary>
	public static bool TryResolveForVolumeId(string volumeId, out int quotaBytes) {
		quotaBytes = 0;
		if (string.IsNullOrWhiteSpace(volumeId) || volumeId.Length > MaxVolumeIdLength) {
			return false;
		}
		for (int i = 0; i < volumeId.Length; i++) {
			char c = volumeId[i];
			if (!char.IsLetterOrDigit(c) && c != '_' && c != '-') {
				return false;
			}
		}
		if (volumeId.StartsWith("pc_", StringComparison.OrdinalIgnoreCase)) {
			quotaBytes = PcInternalBytes;
			return true;
		}
		if (volumeId.StartsWith("disk_", StringComparison.OrdinalIgnoreCase)) {
			quotaBytes = DataDiskBytes;
			return true;
		}
		if (volumeId.StartsWith("nb_", StringComparison.OrdinalIgnoreCase)) {
			quotaBytes = NotebookCartridgeBytes;
			return true;
		}
		return false;
	}
}

/// <summary>Lightweight metadata entry returned in a directory listing (without file body).</summary>
public sealed class VfsEntryInfo {
	/// <summary>Leaf name of the file or folder.</summary>
	public string Name { get; set; } = string.Empty;

	/// <summary>Normalised full path inside the volume (for example <c>/docs/notes.md</c>).</summary>
	public string FullPath { get; set; } = string.Empty;

	/// <summary>Whether this entry represents a directory rather than a file.</summary>
	public bool IsDirectory { get; set; }

	/// <summary>UTF-8 byte length of the file body, or <c>0</c> for directories.</summary>
	public int SizeBytes { get; set; }

	/// <summary>UTC ticks when the entry was last modified.</summary>
	public long ModifiedUtcTicks { get; set; }
}

/// <summary>Directory listing snapshot sent from server to client during lazy loading.</summary>
public sealed class VfsDirectoryListing {
	/// <summary>Target volume identifier.</summary>
	public string VolumeId { get; set; } = string.Empty;

	/// <summary>Normalised directory path listed (<c>/</c> for root).</summary>
	public string DirectoryPath { get; set; } = "/";

	/// <summary>Monotonic volume revision number for cache invalidation.</summary>
	public int Revision { get; set; }

	/// <summary>Total UTF-8 bytes currently used across the volume.</summary>
	public int UsedBytes { get; set; }

	/// <summary>Maximum permitted UTF-8 bytes for the volume.</summary>
	public int QuotaBytes { get; set; }

	/// <summary>Immediate child directories and files inside <see cref="DirectoryPath"/>.</summary>
	public List<VfsEntryInfo> Entries { get; set; } = new();
}

/// <summary>Result returned by mutating VFS operations.</summary>
public readonly struct VfsResult {
	/// <summary>Whether the operation succeeded.</summary>
	public bool Ok { get; }

	/// <summary>Human-readable error message when <see cref="Ok"/> is <c>false</c>.</summary>
	public string Error { get; }

	/// <summary>Creates a VFS result.</summary>
	public VfsResult(bool ok, string error = "") {
		Ok = ok;
		Error = error ?? string.Empty;
	}

	/// <summary>Successful operation result.</summary>
	public static VfsResult Success => new(true);

	/// <summary>Failed operation result with an error message.</summary>
	public static VfsResult Fail(string error) => new(false, error);
}
