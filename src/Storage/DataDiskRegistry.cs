// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Bureaucracy.Core;

namespace Bureaucracy.Storage;

/// <summary>Metadata linking a formatted vanilla <c>ItemDataDisk</c> to its sidecar VFS volume.</summary>
public sealed class FormattedDiskInfo {
	/// <summary>Persistent <c>Thing.ReferenceId</c> of the vanilla Data Disk.</summary>
	public long DiskReferenceId { get; set; }

	/// <summary>Sidecar volume identifier storing this disk's VFS.</summary>
	public string VolumeId { get; set; } = string.Empty;

	/// <summary>User-chosen uppercase volume label (max 16 chars).</summary>
	public string Label { get; set; } = "DATA_DISK";
}

/// <summary>
/// Tracks which vanilla <c>ItemDataDisk</c> instances have been formatted as Bureaucracy VFS volumes.
/// Persisted separately in <c>&lt;WorldDir&gt;/bureaucracy/disks.bvfs</c> (never in <c>world.xml</c>)
/// and synced in lightweight join-prefix metadata to clients.
/// </summary>
public static class DataDiskRegistry {
	private static readonly Dictionary<long, FormattedDiskInfo> Disks = new();

	/// <summary>Whether the disk table has unsaved changes on the host.</summary>
	public static bool IsDirty { get; private set; }

	/// <summary>Raised whenever a disk is formatted, relabelled, or unformatted.</summary>
	public static event Action<long> OnDiskTableChanged;

	/// <summary>Clears all tracked disk mappings on world unload.</summary>
	public static void Clear() {
		Disks.Clear();
		IsDirty = false;
	}

	/// <summary>Marks the table clean after flushing to sidecar storage.</summary>
	public static void MarkClean() => IsDirty = false;

	/// <summary>Returns <c>true</c> if <paramref name="diskReferenceId"/> is a formatted VFS disk.</summary>
	public static bool IsFormatted(long diskReferenceId) =>
		diskReferenceId != 0L && Disks.ContainsKey(diskReferenceId);

	/// <summary>Looks up formatted disk metadata for <paramref name="diskReferenceId"/>.</summary>
	public static bool TryGet(long diskReferenceId, out FormattedDiskInfo info) =>
		Disks.TryGetValue(diskReferenceId, out info);

	/// <summary>Returns a snapshot of all formatted disk entries (used for join-prefix sync).</summary>
	public static List<FormattedDiskInfo> Snapshot() => new(Disks.Values);

	/// <summary>Registers or updates a formatted disk entry.</summary>
	public static FormattedDiskInfo SetFormatted(long diskReferenceId, string volumeId, string rawLabel, bool markDirty = true) {
		if (diskReferenceId == 0L) {
			return null;
		}
		string cleanLabel = VfsPathHelper.SanitiseVolumeLabel(rawLabel);
		string vid = string.IsNullOrWhiteSpace(volumeId)
			? "disk_" + Guid.NewGuid().ToString("N").Substring(0, 10)
			: volumeId;
		FormattedDiskInfo info = new() {
			DiskReferenceId = diskReferenceId,
			VolumeId = vid,
			Label = cleanLabel
		};
		Disks[diskReferenceId] = info;
		if (markDirty) {
			IsDirty = true;
		}
		OnDiskTableChanged?.Invoke(diskReferenceId);
		return info;
	}

	/// <summary>Removes a formatted disk entry, returning it to a plain vanilla console config disk.</summary>
	public static bool Unformat(long diskReferenceId, out string removedVolumeId, bool markDirty = true) {
		removedVolumeId = string.Empty;
		if (!Disks.TryGetValue(diskReferenceId, out FormattedDiskInfo existing)) {
			return false;
		}
		removedVolumeId = existing.VolumeId;
		Disks.Remove(diskReferenceId);
		if (markDirty) {
			IsDirty = true;
		}
		OnDiskTableChanged?.Invoke(diskReferenceId);
		return true;
	}

	/// <summary>Serialises all formatted disk entries into compact line format.</summary>
	public static string Serialise() {
		StringBuilder sb = new(256);
		sb.Append("BDISKS1\n");
		foreach (FormattedDiskInfo info in Disks.Values) {
			sb.Append(info.DiskReferenceId.ToString(CultureInfo.InvariantCulture))
				.Append('|').Append(info.VolumeId)
				.Append('|').Append(info.Label).Append('\n');
		}
		return sb.ToString();
	}

	/// <summary>Loads formatted disk entries from sidecar text.</summary>
	public static void Deserialise(string payload) {
		Disks.Clear();
		if (string.IsNullOrEmpty(payload)) {
			IsDirty = false;
			return;
		}
		string[] lines = payload.Split('\n');
		if (lines.Length == 0 || lines[0].TrimStart('\uFEFF').TrimEnd('\r') != "BDISKS1") {
			IsDirty = false;
			return;
		}
		for (int i = 1; i < lines.Length; i++) {
			string line = lines[i].TrimEnd('\r');
			string[] parts = line.Split('|');
			if (parts.Length < 3 || string.IsNullOrWhiteSpace(parts[1])) {
				continue;
			}
			if (!long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) || id == 0L) {
				continue;
			}
			Disks[id] = new FormattedDiskInfo {
				DiskReferenceId = id,
				VolumeId = parts[1].Trim(),
				Label = VfsPathHelper.SanitiseVolumeLabel(parts[2])
			};
		}
		IsDirty = false;
	}
}
