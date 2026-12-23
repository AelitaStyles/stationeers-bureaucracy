// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Bureaucracy.Core;

/// <summary>
/// Pure in-memory virtual filesystem volume supporting nested folders, quota enforcement,
/// directory listings, file CRUD, rename/move/copy, and compact line-oriented sidecar serialisation.
/// </summary>
public sealed class VfsVolume {
	private sealed class StoredFile {
		public string Content { get; set; } = string.Empty;
		public int SizeBytes { get; set; }
		public long ModifiedUtcTicks { get; set; }
	}

	private readonly HashSet<string> _directories = new(StringComparer.OrdinalIgnoreCase) { "/" };
	private readonly Dictionary<string, StoredFile> _files = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Stable identifier of this volume.</summary>
	public string VolumeId { get; }

	/// <summary>Maximum total UTF-8 file byte capacity for this volume.</summary>
	public int QuotaBytes { get; }

	/// <summary>Total UTF-8 bytes currently occupied by all files in this volume.</summary>
	public int UsedBytes { get; private set; }

	/// <summary>Monotonic revision incremented on every successful mutation.</summary>
	public int Revision { get; private set; }

	/// <summary>Whether this volume has unsaved in-memory changes since last flush.</summary>
	public bool IsDirty { get; private set; }

	/// <summary>Creates an empty VFS volume.</summary>
	public VfsVolume(string volumeId, int quotaBytes) {
		VolumeId = string.IsNullOrWhiteSpace(volumeId) ? Guid.NewGuid().ToString("N").Substring(0, 12) : volumeId;
		QuotaBytes = Math.Max(1024, quotaBytes);
	}

	/// <summary>Clears the dirty flag after flushing to sidecar storage.</summary>
	public void MarkClean() => IsDirty = false;

	/// <summary>Marks the volume dirty so it is written on the next sidecar save.</summary>
	public void MarkDirty() => IsDirty = true;

	/// <summary>Creates a directory and any missing parent directories.</summary>
	public VfsResult CreateDirectory(string rawPath) {
		if (!VfsPathHelper.TryNormalise(rawPath, out string path, out string err)) {
			return VfsResult.Fail(err);
		}
		if (path == "/") {
			return VfsResult.Success;
		}
		if (_directories.Contains(path)) {
			return VfsResult.Success;
		}
		if (_files.ContainsKey(path) || HasFileAncestor(path)) {
			return VfsResult.Fail("A file with that name already exists.");
		}
		EnsureDirectoryChain(path);
		Touch();
		return VfsResult.Success;
	}

	/// <summary>Returns <c>true</c> if writing <paramref name="byteCount"/> bytes to <paramref name="rawPath"/> fits within <see cref="QuotaBytes"/>.</summary>
	public bool CanFit(string rawPath, int byteCount) {
		if (byteCount < 0 || !VfsPathHelper.TryNormalise(rawPath, out string path, out _) || path == "/") {
			return false;
		}
		int oldSize = _files.TryGetValue(path, out StoredFile existing) ? existing.SizeBytes : 0;
		return (UsedBytes - oldSize + byteCount) <= QuotaBytes;
	}

	/// <summary>Writes or overwrites a UTF-8 text file, creating parent directories as needed.</summary>
	public VfsResult WriteFile(string rawPath, string content) {
		if (!VfsPathHelper.TryNormalise(rawPath, out string path, out string err)) {
			return VfsResult.Fail(err);
		}
		if (path == "/") {
			return VfsResult.Fail("Cannot write to root directory.");
		}
		if (_directories.Contains(path)) {
			return VfsResult.Fail("A folder with that name already exists.");
		}
		string parentDir = VfsPathHelper.GetParentDirectory(path);
		if (HasFileAncestor(parentDir)) {
			return VfsResult.Fail("A parent path segment is an existing file.");
		}

		string text = content ?? string.Empty;
		int newSize = Encoding.UTF8.GetByteCount(text);
		int oldSize = _files.TryGetValue(path, out StoredFile existing) ? existing.SizeBytes : 0;
		int projected = UsedBytes - oldSize + newSize;
		if (projected > QuotaBytes) {
			return VfsResult.Fail($"Insufficient space ({projected / 1024} KB / {QuotaBytes / 1024} KB).");
		}

		EnsureDirectoryChain(parentDir);
		_files[path] = new StoredFile {
			Content = text,
			SizeBytes = newSize,
			ModifiedUtcTicks = DateTime.UtcNow.Ticks
		};
		UsedBytes = projected;
		Touch();
		return VfsResult.Success;
	}

	/// <summary>Reads a file's UTF-8 content if it exists.</summary>
	public bool TryReadFile(string rawPath, out string content) {
		content = string.Empty;
		if (!VfsPathHelper.TryNormalise(rawPath, out string path, out _)) {
			return false;
		}
		if (!_files.TryGetValue(path, out StoredFile file)) {
			return false;
		}
		content = file.Content;
		return true;
	}

	/// <summary>Deletes a file or recursively deletes a directory and its descendants.</summary>
	public VfsResult Delete(string rawPath) {
		if (!VfsPathHelper.TryNormalise(rawPath, out string path, out string err)) {
			return VfsResult.Fail(err);
		}
		if (path == "/") {
			return VfsResult.Fail("Cannot delete root directory.");
		}
		if (_files.TryGetValue(path, out StoredFile file)) {
			_files.Remove(path);
			UsedBytes = Math.Max(0, UsedBytes - file.SizeBytes);
			Touch();
			return VfsResult.Success;
		}
		if (!_directories.Contains(path)) {
			return VfsResult.Fail("Path not found.");
		}
		DeleteDirectorySubtree(path);
		Touch();
		return VfsResult.Success;
	}

	/// <summary>Renames or moves a file or directory within this volume.</summary>
	public VfsResult Move(string rawSource, string rawDest) {
		if (!VfsPathHelper.TryNormalise(rawSource, out string src, out string srcErr)) {
			return VfsResult.Fail(srcErr);
		}
		if (!VfsPathHelper.TryNormalise(rawDest, out string dst, out string dstErr)) {
			return VfsResult.Fail(dstErr);
		}
		if (src == "/" || dst == "/") {
			return VfsResult.Fail("Cannot move root directory.");
		}
		if (string.Equals(src, dst, StringComparison.OrdinalIgnoreCase)) {
			return VfsResult.Success;
		}
		if (_files.ContainsKey(dst) || _directories.Contains(dst)) {
			return VfsResult.Fail("Destination already exists.");
		}
		string dstParent = VfsPathHelper.GetParentDirectory(dst);
		if (HasFileAncestor(dstParent)) {
			return VfsResult.Fail("Destination parent is an existing file.");
		}
		if (_files.TryGetValue(src, out StoredFile file)) {
			EnsureDirectoryChain(dstParent);
			_files.Remove(src);
			file.ModifiedUtcTicks = DateTime.UtcNow.Ticks;
			_files[dst] = file;
			Touch();
			return VfsResult.Success;
		}
		return MoveDirectory(src, dst);
	}

	/// <summary>Copies a file from this volume into <paramref name="targetVolume"/> at <paramref name="rawDest"/>.</summary>
	public VfsResult CopyFileTo(string rawSource, VfsVolume targetVolume, string rawDest) {
		if (targetVolume == null) {
			return VfsResult.Fail("Target drive is not mounted.");
		}
		if (!TryReadFile(rawSource, out string body)) {
			return VfsResult.Fail("Source file not found.");
		}
		return targetVolume.WriteFile(rawDest, body);
	}

	/// <summary>Builds a sorted directory listing for <paramref name="rawDirectory"/>.</summary>
	public VfsDirectoryListing ListDirectory(string rawDirectory) {
		string dir = VfsPathHelper.TryNormalise(rawDirectory, out string norm, out _) ? norm : "/";
		List<VfsEntryInfo> entries = new();
		CollectChildDirectories(dir, entries);
		CollectChildFiles(dir, entries);
		entries.Sort(CompareEntries);
		return new VfsDirectoryListing {
			VolumeId = VolumeId,
			DirectoryPath = dir,
			Revision = Revision,
			UsedBytes = UsedBytes,
			QuotaBytes = QuotaBytes,
			Entries = entries
		};
	}

	/// <summary>Returns all file paths currently stored in the volume.</summary>
	public List<string> GetAllFilePaths() {
		List<string> paths = new(_files.Keys);
		paths.Sort(StringComparer.OrdinalIgnoreCase);
		return paths;
	}

	/// <summary>Serialises the entire volume into a compact UTF-8 text format for sidecar storage.</summary>
	public string Serialise() {
		StringBuilder sb = new(Math.Max(256, UsedBytes + 256));
		sb.Append("BVFS1|").Append(VolumeId).Append('|').Append(QuotaBytes).Append('|').Append(Revision).Append('\n');
		foreach (string dir in _directories.Where(d => d != "/")) {
			sb.Append("D|").Append(Escape(dir)).Append('\n');
		}
		foreach (KeyValuePair<string, StoredFile> pair in _files) {
			sb.Append("F|")
				.Append(Escape(pair.Key)).Append('|')
				.Append(pair.Value.ModifiedUtcTicks.ToString(CultureInfo.InvariantCulture)).Append('|')
				.Append(Escape(pair.Value.Content)).Append('\n');
		}
		return sb.ToString();
	}

	/// <summary>Deserialises a volume produced by <see cref="Serialise"/>.</summary>
	public static VfsVolume Deserialise(string payload, string fallbackVolumeId, int fallbackQuotaBytes) {
		if (string.IsNullOrEmpty(payload)) {
			return new VfsVolume(fallbackVolumeId, fallbackQuotaBytes);
		}
		string[] lines = payload.Split('\n');
		VfsVolume vol = ParseHeader(lines[0], fallbackVolumeId, fallbackQuotaBytes);
		for (int i = 1; i < lines.Length; i++) {
			vol.ApplySerialisedLine(lines[i]);
		}
		vol.IsDirty = false;
		return vol;
	}

	private static VfsVolume ParseHeader(string headerLine, string fallbackId, int fallbackQuota) {
		string[] parts = (headerLine ?? string.Empty).TrimStart('\uFEFF').TrimEnd('\r').Split('|');
		if (parts.Length < 4 || parts[0] != "BVFS1") {
			return new VfsVolume(fallbackId, fallbackQuota);
		}
		string id = string.IsNullOrWhiteSpace(parts[1]) ? fallbackId : parts[1];
		int quota = int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int q) ? q : fallbackQuota;
		int rev = int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int r) ? r : 0;
		VfsVolume vol = new(id, quota) { Revision = rev };
		return vol;
	}

	private void ApplySerialisedLine(string rawLine) {
		string line = rawLine.TrimEnd('\r');
		if (line.Length < 3) {
			return;
		}
		if (line.StartsWith("D|", StringComparison.Ordinal)) {
			if (VfsPathHelper.TryNormalise(Unescape(line.Substring(2)), out string dir, out _)) {
				EnsureDirectoryChain(dir);
			}
			return;
		}
		if (!line.StartsWith("F|", StringComparison.Ordinal)) {
			return;
		}
		string[] parts = line.Split(new[] { '|' }, 4);
		if (parts.Length < 4 || !VfsPathHelper.TryNormalise(Unescape(parts[1]), out string path, out _)) {
			return;
		}
		long ticks = long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long t) ? t : 0L;
		string content = Unescape(parts[3]);
		int size = Encoding.UTF8.GetByteCount(content);
		EnsureDirectoryChain(VfsPathHelper.GetParentDirectory(path));
		int prevSize = _files.TryGetValue(path, out StoredFile existing) ? existing.SizeBytes : 0;
		_files[path] = new StoredFile { Content = content, SizeBytes = size, ModifiedUtcTicks = ticks };
		UsedBytes = Math.Max(0, UsedBytes - prevSize + size);
	}

	private VfsResult MoveDirectory(string src, string dst) {
		if (!_directories.Contains(src)) {
			return VfsResult.Fail("Source path not found.");
		}
		string prefix = src + "/";
		if (dst.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) {
			return VfsResult.Fail("Cannot move a folder inside itself.");
		}
		EnsureDirectoryChain(VfsPathHelper.GetParentDirectory(dst));
		RemapDirectoryEntries(src, dst, prefix);
		RemapFileEntries(dst, prefix);
		Touch();
		return VfsResult.Success;
	}

	private void RemapDirectoryEntries(string src, string dst, string prefix) {
		List<string> movingDirs = _directories
			.Where(dir => string.Equals(dir, src, StringComparison.OrdinalIgnoreCase)
				|| dir.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			.ToList();
		for (int i = 0; i < movingDirs.Count; i++) {
			string oldPath = movingDirs[i];
			_directories.Remove(oldPath);
			string suffix = oldPath.Substring(src.Length);
			_directories.Add(dst + suffix);
		}
	}

	private void RemapFileEntries(string dst, string prefix) {
		List<string> movingFiles = _files.Keys
			.Where(filePath => filePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			.ToList();
		for (int i = 0; i < movingFiles.Count; i++) {
			string oldPath = movingFiles[i];
			StoredFile file = _files[oldPath];
			_files.Remove(oldPath);
			string suffix = oldPath.Substring(prefix.Length - 1);
			_files[dst + suffix] = file;
		}
	}

	private void DeleteDirectorySubtree(string path) {
		string prefix = path + "/";
		List<string> removeDirs = _directories
			.Where(dir => string.Equals(dir, path, StringComparison.OrdinalIgnoreCase)
				|| dir.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			.ToList();
		for (int i = 0; i < removeDirs.Count; i++) {
			_directories.Remove(removeDirs[i]);
		}

		List<string> removeFiles = _files.Keys
			.Where(filePath => filePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			.ToList();
		for (int i = 0; i < removeFiles.Count; i++) {
			UsedBytes = Math.Max(0, UsedBytes - _files[removeFiles[i]].SizeBytes);
			_files.Remove(removeFiles[i]);
		}
	}

	private void CollectChildDirectories(string parentDir, List<VfsEntryInfo> entries) {
		foreach (string dir in _directories.Where(d => d != "/" && string.Equals(VfsPathHelper.GetParentDirectory(d), parentDir, StringComparison.OrdinalIgnoreCase))) {
			entries.Add(new VfsEntryInfo {
				Name = VfsPathHelper.GetLeafName(dir),
				FullPath = dir,
				IsDirectory = true
			});
		}
	}

	private void CollectChildFiles(string parentDir, List<VfsEntryInfo> entries) {
		foreach (KeyValuePair<string, StoredFile> pair in _files.Where(p => string.Equals(VfsPathHelper.GetParentDirectory(p.Key), parentDir, StringComparison.OrdinalIgnoreCase))) {
			entries.Add(new VfsEntryInfo {
				Name = VfsPathHelper.GetLeafName(pair.Key),
				FullPath = pair.Key,
				IsDirectory = false,
				SizeBytes = pair.Value.SizeBytes,
				ModifiedUtcTicks = pair.Value.ModifiedUtcTicks
			});
		}
	}

	private bool HasFileAncestor(string dirPath) {
		if (string.IsNullOrEmpty(dirPath) || dirPath == "/") {
			return false;
		}
		string[] parts = dirPath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
		StringBuilder sb = new(dirPath.Length);
		for (int i = 0; i < parts.Length; i++) {
			sb.Append('/').Append(parts[i]);
			if (_files.ContainsKey(sb.ToString())) {
				return true;
			}
		}
		return false;
	}

	private void EnsureDirectoryChain(string dirPath) {
		if (string.IsNullOrEmpty(dirPath) || dirPath == "/") {
			return;
		}
		string[] parts = dirPath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
		StringBuilder sb = new(dirPath.Length);
		for (int i = 0; i < parts.Length; i++) {
			sb.Append('/').Append(parts[i]);
			_directories.Add(sb.ToString());
		}
	}

	private void Touch() {
		Revision++;
		IsDirty = true;
	}

	private static int CompareEntries(VfsEntryInfo a, VfsEntryInfo b) {
		if (a.IsDirectory != b.IsDirectory) {
			return a.IsDirectory ? -1 : 1;
		}
		return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
	}

	private static string Escape(string input) {
		if (string.IsNullOrEmpty(input)) {
			return string.Empty;
		}
		StringBuilder sb = new(input.Length + 8);
		for (int i = 0; i < input.Length; i++) {
			char c = input[i];
			switch (c) {
				case '\\': sb.Append("\\\\"); break;
				case '\n': sb.Append("\\n"); break;
				case '\r': sb.Append("\\r"); break;
				case '|': sb.Append("\\p"); break;
				default: sb.Append(c); break;
			}
		}
		return sb.ToString();
	}

	private static string Unescape(string input) {
		if (string.IsNullOrEmpty(input)) {
			return string.Empty;
		}
		StringBuilder sb = new(input.Length);
		int i = 0;
		while (i < input.Length) {
			char c = input[i++];
			if (c != '\\' || i >= input.Length) {
				sb.Append(c);
				continue;
			}
			char next = input[i++];
			switch (next) {
				case 'n': sb.Append('\n'); break;
				case 'r': sb.Append('\r'); break;
				case 'p': sb.Append('|'); break;
				default: sb.Append(next); break;
			}
		}
		return sb.ToString();
	}
}
