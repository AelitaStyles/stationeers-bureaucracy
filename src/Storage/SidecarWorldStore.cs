// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Bureaucracy.Core;
using Stationeers.ModKit;

namespace Bureaucracy.Storage;

/// <summary>
/// Server/singleplayer sidecar storage for all Bureaucracy VFS volumes and formatted Data Disk metadata.
/// Stores files under <c>&lt;WorldDir&gt;/bureaucracy/</c> completely outside <c>world.xml</c>,
/// lazy-loading volumes from disk on first access and flushing atomically on world save.
/// </summary>
public static class SidecarWorldStore {
	private const string SidecarFolderName = "bureaucracy";
	private const string VolumesFolderName = "volumes";
	private const string DisksFileName = "disks.bvfs";

	private static readonly Dictionary<string, VfsVolume> LoadedVolumes = new(StringComparer.OrdinalIgnoreCase);
	private static readonly HashSet<string> DeletedVolumes = new(StringComparer.OrdinalIgnoreCase);
	private static string _activeSidecarDir;

	/// <summary>Clears all in-memory volumes and directory tracking on <c>WorldManager.ClearWorld</c>.</summary>
	public static void Clear() {
		LoadedVolumes.Clear();
		DeletedVolumes.Clear();
		_activeSidecarDir = null;
		DataDiskRegistry.Clear();
	}

	/// <summary>Loads the disk registry from the target world's sidecar folder on <c>XmlSaveLoad.LoadWorld</c>.</summary>
	public static void OnWorldLoading() {
		Clear();
		_activeSidecarDir = ResolveCurrentSidecarDir();
		if (string.IsNullOrEmpty(_activeSidecarDir)) {
			return;
		}
		string disksPath = Path.Combine(_activeSidecarDir, DisksFileName);
		if (File.Exists(disksPath)) {
			try {
				DataDiskRegistry.Deserialise(File.ReadAllText(disksPath, Encoding.UTF8));
			} catch (Exception ex) {
				BureaucracyPlugin.Log?.LogWarning($"Failed to load {DisksFileName}: {ex.Message}");
			}
		}
	}

	/// <summary>Gets or lazy-loads a volume on the host, creating an empty volume if none exists yet.</summary>
	public static VfsVolume GetOrLoadVolume(string volumeId, int quotaBytes) {
		if (string.IsNullOrWhiteSpace(volumeId)) {
			return new VfsVolume("temp", quotaBytes);
		}
		if (LoadedVolumes.TryGetValue(volumeId, out VfsVolume existing)) {
			return existing;
		}
		// Never resurrect a deleted volume from its still-unflushed sidecar file on disk.
		bool wasDeleted = DeletedVolumes.Remove(volumeId);
		VfsVolume loaded = wasDeleted
			? CreateCleanWipedVolume(volumeId, quotaBytes)
			: TryReadVolumeFromDisk(volumeId, quotaBytes) ?? new VfsVolume(volumeId, quotaBytes);
		LoadedVolumes[volumeId] = loaded;
		return loaded;
	}

	private static VfsVolume CreateCleanWipedVolume(string volumeId, int quotaBytes) {
		VfsVolume fresh = new(volumeId, quotaBytes);
		fresh.MarkDirty();
		return fresh;
	}

	/// <summary>Deletes a volume from memory and queues its sidecar file for deletion on save (used when wiping/unformatting disks).</summary>
	public static void DeleteVolume(string volumeId) {
		if (string.IsNullOrWhiteSpace(volumeId)) {
			return;
		}
		LoadedVolumes.Remove(volumeId);
		DeletedVolumes.Add(volumeId);
	}

	/// <summary>Flushes all dirty volumes and the formatted disk table atomically on <c>XmlSaveLoad.GetWorldData</c>.</summary>
	public static void FlushOnWorldSave() {
		string targetDir = ResolveCurrentSidecarDir();
		if (string.IsNullOrEmpty(targetDir)) {
			return;
		}

		try {
			string volumesDir = Path.Combine(targetDir, VolumesFolderName);
			Directory.CreateDirectory(volumesDir);

			// Handle Save As: copy untouched sidecar volume files from previous save folder.
			if (!string.IsNullOrEmpty(_activeSidecarDir)
				&& !string.Equals(_activeSidecarDir, targetDir, StringComparison.OrdinalIgnoreCase)) {
				WorldSidecarStorage.CopyUntouchedFiles(Path.Combine(_activeSidecarDir, VolumesFolderName), volumesDir, "*.bvfs");
			}
			_activeSidecarDir = targetDir;

			FlushDeletedVolumes(volumesDir);
			FlushDirtyVolumes(volumesDir);
			FlushDiskTable(targetDir);
		} catch (Exception ex) {
			BureaucracyPlugin.Log?.LogWarning($"Failed to flush Bureaucracy sidecar storage: {ex.Message}");
		}
	}

	private static VfsVolume TryReadVolumeFromDisk(string volumeId, int quotaBytes) {
		string dir = _activeSidecarDir ?? ResolveCurrentSidecarDir();
		if (string.IsNullOrEmpty(dir)) {
			return null;
		}
		string path = Path.Combine(Path.Combine(dir, VolumesFolderName), SanitiseFileName(volumeId) + ".bvfs");
		if (!File.Exists(path)) {
			return null;
		}
		try {
			string payload = File.ReadAllText(path, Encoding.UTF8);
			return VfsVolume.Deserialise(payload, volumeId, quotaBytes);
		} catch (Exception ex) {
			BureaucracyPlugin.Log?.LogWarning($"Failed to load volume {volumeId}: {ex.Message}");
			return null;
		}
	}

	private static void FlushDeletedVolumes(string volumesDir) {
		foreach (string id in DeletedVolumes) {
			string path = Path.Combine(volumesDir, SanitiseFileName(id) + ".bvfs");
			if (File.Exists(path)) {
				File.Delete(path);
			}
		}
		DeletedVolumes.Clear();
	}

	private static void FlushDirtyVolumes(string volumesDir) {
		foreach (VfsVolume vol in LoadedVolumes.Values) {
			if (!vol.IsDirty) {
				continue;
			}
			string path = Path.Combine(volumesDir, SanitiseFileName(vol.VolumeId) + ".bvfs");
			WorldSidecarStorage.WriteAtomicUtf8(path, vol.Serialise());
			vol.MarkClean();
		}
	}

	private static void FlushDiskTable(string sidecarDir) {
		string path = Path.Combine(sidecarDir, DisksFileName);
		if (DataDiskRegistry.IsDirty || !File.Exists(path)) {
			WorldSidecarStorage.WriteAtomicUtf8(path, DataDiskRegistry.Serialise());
			DataDiskRegistry.MarkClean();
		}
	}

	private static string ResolveCurrentSidecarDir() => WorldSidecarStorage.ResolveDirectory(SidecarFolderName);

	private static string SanitiseFileName(string volumeId) {
		StringBuilder sb = new(volumeId.Length);
		for (int i = 0; i < volumeId.Length; i++) {
			char c = volumeId[i];
			sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
		}
		return sb.Length > 0 ? sb.ToString() : "vol";
	}
}
