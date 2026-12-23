// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Assets.Scripts.Networking;
using Bureaucracy.Core;
using Bureaucracy.Networking;

namespace Bureaucracy.Storage;

/// <summary>
/// Unified VFS access facade for OS apps and Tablet cartridges.
/// On singleplayer/host it operates directly on <see cref="SidecarWorldStore"/>;
/// on multiplayer clients it lazy-loads directory listings and individual file bodies on demand
/// and uploads writes/mutations to the server.
/// </summary>
public static class VfsClientCache {
	private sealed class CachedVolume {
		public int Revision = -1;
		public readonly Dictionary<string, VfsDirectoryListing> Listings = new(StringComparer.OrdinalIgnoreCase);
		public readonly Dictionary<string, string> Files = new(StringComparer.OrdinalIgnoreCase);
		public readonly HashSet<string> PendingDirs = new(StringComparer.OrdinalIgnoreCase);
		public readonly HashSet<string> PendingFiles = new(StringComparer.OrdinalIgnoreCase);
	}

	private static readonly Dictionary<string, CachedVolume> Cache = new(StringComparer.OrdinalIgnoreCase);
	private static readonly Dictionary<string, Action<string, bool, string>> ReadCallbacks = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Raised when a volume's listing or content updates locally or from the server.</summary>
	public static event Action<string> OnVolumeChanged;

	/// <summary>Raised on multiplayer clients when the server rejects a VFS write or mutation (<c>volumeId, error</c>).</summary>
	public static event Action<string, string> OnOperationError;

	/// <summary>Clears all cached listings, file bodies, and pending callbacks.</summary>
	public static void Clear() {
		Cache.Clear();
		ReadCallbacks.Clear();
	}

	/// <summary>
	/// Returns the cached directory listing if fresh, or triggers an asynchronous lazy-load request on clients
	/// (returning <c>null</c> until the server responds). Always synchronous on singleplayer/host.
	/// </summary>
	public static VfsDirectoryListing GetOrRequestDirectory(string volumeId, int quotaBytes, string rawDir) {
		string dir = VfsPathHelper.TryNormalise(rawDir, out string norm, out _) ? norm : "/";
		if (!NetworkManager.IsClient) {
			return SidecarWorldStore.GetOrLoadVolume(volumeId, quotaBytes).ListDirectory(dir);
		}
		CachedVolume cv = GetOrCreateCache(volumeId);
		if (cv.Listings.TryGetValue(dir, out VfsDirectoryListing listing)) {
			return listing;
		}
		if (cv.PendingDirs.Add(dir)) {
			BureaucracyNetwork.RequestDirectoryListing(volumeId, dir);
		}
		return null;
	}

	/// <summary>
	/// Fetches a file body synchronously on host or lazy-loads it from the server on clients,
	/// invoking <paramref name="onLoaded"/> (<c>path, found, content</c>) when available.
	/// </summary>
	public static void RequestFile(string volumeId, int quotaBytes, string rawPath, Action<string, bool, string> onLoaded) {
		if (!VfsPathHelper.TryNormalise(rawPath, out string path, out _)) {
			onLoaded?.Invoke(rawPath, false, string.Empty);
			return;
		}
		if (!NetworkManager.IsClient) {
			bool ok = SidecarWorldStore.GetOrLoadVolume(volumeId, quotaBytes).TryReadFile(path, out string body);
			onLoaded?.Invoke(path, ok, body);
			return;
		}
		CachedVolume cv = GetOrCreateCache(volumeId);
		if (cv.Files.TryGetValue(path, out string cached)) {
			onLoaded?.Invoke(path, true, cached);
			return;
		}
		string key = MakeFileKey(volumeId, path);
		if (ReadCallbacks.TryGetValue(key, out Action<string, bool, string> existing)) {
			ReadCallbacks[key] = existing + onLoaded;
		} else {
			ReadCallbacks[key] = onLoaded;
		}
		if (cv.PendingFiles.Add(path)) {
			BureaucracyNetwork.RequestFileRead(volumeId, path);
		}
	}

	/// <summary>Writes a file locally on host or uploads it in chunks to the server on clients.</summary>
	public static VfsResult WriteFile(string volumeId, int quotaBytes, string rawPath, string content) {
		if (!VfsPathHelper.TryNormalise(rawPath, out string path, out string err)) {
			return VfsResult.Fail(err);
		}
		if (!NetworkManager.IsClient) {
			VfsVolume vol = SidecarWorldStore.GetOrLoadVolume(volumeId, quotaBytes);
			VfsResult res = vol.WriteFile(path, content);
			if (res.Ok) {
				BureaucracyNetwork.BroadcastVolumeChanged(volumeId, vol.Revision);
				OnVolumeChanged?.Invoke(volumeId);
			}
			return res;
		}
		// Optimistically update local file cache while uploading to server.
		CachedVolume cv = GetOrCreateCache(volumeId);
		cv.Files[path] = content ?? string.Empty;
		BureaucracyNetwork.UploadFile(volumeId, path, content ?? string.Empty);
		return VfsResult.Success;
	}

	/// <summary>Executes a folder/delete/move/copy mutation on host or forwards it to the server.</summary>
	public static VfsResult Mutate(
		VfsMutationKind kind,
		string volumeId,
		int quotaBytes,
		string pathA,
		string pathB = "",
		string targetVolumeId = "",
		int targetQuotaBytes = 0
	) {
		if (!NetworkManager.IsClient) {
			VfsResult res = ApplyHostMutation(kind, volumeId, quotaBytes, pathA, pathB, targetVolumeId, targetQuotaBytes);
			return res;
		}
		BureaucracyNetwork.SendMutation(kind, volumeId, pathA, pathB, targetVolumeId);
		return VfsResult.Success;
	}

	internal static VfsResult ApplyHostMutation(
		VfsMutationKind kind,
		string volumeId,
		int quotaBytes,
		string pathA,
		string pathB,
		string targetVolumeId,
		int targetQuotaBytes
	) {
		VfsVolume vol = SidecarWorldStore.GetOrLoadVolume(volumeId, quotaBytes);
		VfsVolume copyTarget = null;
		if (kind == VfsMutationKind.CopyToVolume && !string.IsNullOrEmpty(targetVolumeId)) {
			int resolvedQuota = targetQuotaBytes > 0 ? targetQuotaBytes : quotaBytes;
			copyTarget = SidecarWorldStore.GetOrLoadVolume(targetVolumeId, resolvedQuota);
		}
		VfsResult res = kind switch {
			VfsMutationKind.CreateDirectory => vol.CreateDirectory(pathA),
			VfsMutationKind.Delete => vol.Delete(pathA),
			VfsMutationKind.Move => vol.Move(pathA, pathB),
			VfsMutationKind.CopyToVolume => vol.CopyFileTo(pathA, copyTarget, pathB),
			_ => VfsResult.Fail("Unknown operation.")
		};
		if (res.Ok) {
			BureaucracyNetwork.BroadcastVolumeChanged(volumeId, vol.Revision);
			OnVolumeChanged?.Invoke(volumeId);
			if (copyTarget != null) {
				BureaucracyNetwork.BroadcastVolumeChanged(targetVolumeId, copyTarget.Revision);
				OnVolumeChanged?.Invoke(targetVolumeId);
			}
		}
		return res;
	}

	internal static void ReceiveDirectoryListing(VfsDirectoryListing listing) {
		if (listing == null || string.IsNullOrEmpty(listing.VolumeId)) {
			return;
		}
		CachedVolume cv = GetOrCreateCache(listing.VolumeId);
		if (cv.Revision != listing.Revision) {
			cv.Listings.Clear();
			cv.Files.Clear();
			cv.Revision = listing.Revision;
		}
		cv.PendingDirs.Remove(listing.DirectoryPath);
		cv.Listings[listing.DirectoryPath] = listing;
		OnVolumeChanged?.Invoke(listing.VolumeId);
	}

	internal static void ReceiveFileBody(string volumeId, string path, bool found, string content) {
		CachedVolume cv = GetOrCreateCache(volumeId);
		cv.PendingFiles.Remove(path);
		if (found) {
			cv.Files[path] = content ?? string.Empty;
		}
		string key = MakeFileKey(volumeId, path);
		if (ReadCallbacks.TryGetValue(key, out Action<string, bool, string> cb)) {
			ReadCallbacks.Remove(key);
			cb?.Invoke(path, found, content ?? string.Empty);
		}
	}

	internal static void ReceiveVolumeInvalidated(string volumeId, int newRevision) {
		if (string.IsNullOrEmpty(volumeId)) {
			return;
		}
		if (Cache.TryGetValue(volumeId, out CachedVolume cv) && (newRevision < 0 || cv.Revision != newRevision)) {
			cv.Revision = newRevision;
			cv.Listings.Clear();
			cv.Files.Clear();
			cv.PendingDirs.Clear();
			cv.PendingFiles.Clear();
		}
		OnVolumeChanged?.Invoke(volumeId);
	}

	internal static void ReceiveOperationError(string volumeId, string path, string error) {
		if (!string.IsNullOrEmpty(volumeId) && Cache.TryGetValue(volumeId, out CachedVolume cv)) {
			if (!string.IsNullOrEmpty(path)) {
				cv.Files.Remove(path);
			}
			cv.Listings.Clear();
			cv.PendingDirs.Clear();
		}
		OnOperationError?.Invoke(volumeId ?? string.Empty, string.IsNullOrEmpty(error) ? "Operation failed." : error);
		if (!string.IsNullOrEmpty(volumeId)) {
			OnVolumeChanged?.Invoke(volumeId);
		}
	}

	private static CachedVolume GetOrCreateCache(string volumeId) {
		if (!Cache.TryGetValue(volumeId, out CachedVolume cv)) {
			cv = new CachedVolume();
			Cache[volumeId] = cv;
		}
		return cv;
	}

	private static string MakeFileKey(string volumeId, string path) => $"{volumeId}|{path}";
}

/// <summary>Supported server-side VFS mutation operations.</summary>
public enum VfsMutationKind : byte {
	/// <summary>Create a directory at PathA.</summary>
	CreateDirectory = 1,
	/// <summary>Delete a file or directory subtree at PathA.</summary>
	Delete = 2,
	/// <summary>Rename or move PathA to PathB within the same volume.</summary>
	Move = 3,
	/// <summary>Copy file PathA to TargetVolumeId at PathB.</summary>
	CopyToVolume = 4
}
