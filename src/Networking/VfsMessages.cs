// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Assets.Scripts.Networking;
using Bureaucracy.Core;
using Bureaucracy.Storage;
using Cysharp.Threading.Tasks;
using LaunchPadBooster.Networking;

namespace Bureaucracy.Networking;

/// <summary>Client-to-server RPC fetching a single VFS directory listing (no file bodies).</summary>
internal sealed class VfsListRpc : INetworkRPC {
	private const int MaxEntries = 4096;

	public string VolumeId = string.Empty;
	public string DirectoryPath = "/";

	public bool Ok;
	public VfsDirectoryListing Listing;

	public void SerializeCall(RocketBinaryWriter writer) {
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteString(DirectoryPath ?? "/");
	}

	public void DeserializeCall(RocketBinaryReader reader) {
		VolumeId = reader.ReadString() ?? string.Empty;
		DirectoryPath = reader.ReadString() ?? "/";
	}

	public UniTask ProcessCall(long clientId) {
		if (!NetworkManager.IsServer || !VfsQuotas.TryResolveForVolumeId(VolumeId, out int authQuota)) {
			Ok = false;
			return UniTask.CompletedTask;
		}
		VfsVolume vol = SidecarWorldStore.GetOrLoadVolume(VolumeId, authQuota);
		Listing = vol.ListDirectory(DirectoryPath);
		Ok = Listing != null;
		return UniTask.CompletedTask;
	}

	public void SerializeResult(RocketBinaryWriter writer) {
		writer.WriteBoolean(Ok && Listing != null);
		if (!Ok || Listing == null) return;
		writer.WriteString(Listing.VolumeId ?? string.Empty);
		writer.WriteString(Listing.DirectoryPath ?? "/");
		writer.WriteInt32(Listing.Revision);
		writer.WriteInt32(Listing.UsedBytes);
		writer.WriteInt32(Listing.QuotaBytes);
		int count = Math.Min(Listing.Entries.Count, MaxEntries);
		writer.WriteInt32(count);
		for (int i = 0; i < count; i++) {
			VfsEntryInfo e = Listing.Entries[i];
			writer.WriteString(e.Name ?? string.Empty);
			writer.WriteString(e.FullPath ?? string.Empty);
			writer.WriteBoolean(e.IsDirectory);
			writer.WriteInt32(e.SizeBytes);
			writer.WriteInt64(e.ModifiedUtcTicks);
		}
	}

	public void DeserializeResult(RocketBinaryReader reader) {
		Ok = reader.ReadBoolean();
		if (!Ok) {
			Listing = null;
			return;
		}
		VfsDirectoryListing listing = new() {
			VolumeId = reader.ReadString() ?? string.Empty,
			DirectoryPath = reader.ReadString() ?? "/",
			Revision = reader.ReadInt32(),
			UsedBytes = reader.ReadInt32(),
			QuotaBytes = reader.ReadInt32()
		};
		int count = reader.ReadInt32();
		int cap = count > 0 ? Math.Min(count, MaxEntries) : 0;
		listing.Entries = new List<VfsEntryInfo>(cap);
		for (int i = 0; i < count; i++) {
			VfsEntryInfo entry = new() {
				Name = reader.ReadString() ?? string.Empty,
				FullPath = reader.ReadString() ?? string.Empty,
				IsDirectory = reader.ReadBoolean(),
				SizeBytes = reader.ReadInt32(),
				ModifiedUtcTicks = reader.ReadInt64()
			};
			if (i < MaxEntries) listing.Entries.Add(entry);
		}
		Listing = listing;
	}
}

/// <summary>Client-to-server RPC reading a single VFS file body (auto-fragmented by LaunchPadBooster up to 1 MB).</summary>
internal sealed class VfsReadRpc : INetworkRPC {
	public string VolumeId = string.Empty;
	public string FilePath = string.Empty;

	public bool Found;
	public string Body = string.Empty;

	public void SerializeCall(RocketBinaryWriter writer) {
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteString(FilePath ?? string.Empty);
	}

	public void DeserializeCall(RocketBinaryReader reader) {
		VolumeId = reader.ReadString() ?? string.Empty;
		FilePath = reader.ReadString() ?? string.Empty;
	}

	public UniTask ProcessCall(long clientId) {
		if (!NetworkManager.IsServer || !VfsQuotas.TryResolveForVolumeId(VolumeId, out int authQuota)) {
			Found = false;
			Body = string.Empty;
			return UniTask.CompletedTask;
		}
		VfsVolume vol = SidecarWorldStore.GetOrLoadVolume(VolumeId, authQuota);
		Found = vol.TryReadFile(FilePath, out string body);
		Body = body ?? string.Empty;
		return UniTask.CompletedTask;
	}

	public void SerializeResult(RocketBinaryWriter writer) {
		writer.WriteBoolean(Found);
		writer.WriteString(Body ?? string.Empty);
	}

	public void DeserializeResult(RocketBinaryReader reader) {
		Found = reader.ReadBoolean();
		Body = reader.ReadString() ?? string.Empty;
	}
}

/// <summary>Client-to-server RPC writing a VFS file body and returning the authoritative host result.</summary>
internal sealed class VfsWriteRpc : INetworkRPC {
	public string VolumeId = string.Empty;
	public string FilePath = string.Empty;
	public string Content = string.Empty;

	public bool Ok;
	public int Revision;
	public string Error = string.Empty;

	public void SerializeCall(RocketBinaryWriter writer) {
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteString(FilePath ?? string.Empty);
		writer.WriteString(Content ?? string.Empty);
	}

	public void DeserializeCall(RocketBinaryReader reader) {
		VolumeId = reader.ReadString() ?? string.Empty;
		FilePath = reader.ReadString() ?? string.Empty;
		Content = reader.ReadString() ?? string.Empty;
	}

	public UniTask ProcessCall(long clientId) {
		if (!NetworkManager.IsServer || !VfsQuotas.TryResolveForVolumeId(VolumeId, out int authQuota)) {
			Ok = false;
			Error = "Invalid volume.";
			return UniTask.CompletedTask;
		}
		VfsVolume vol = SidecarWorldStore.GetOrLoadVolume(VolumeId, authQuota);
		VfsResult res = vol.WriteFile(FilePath, Content ?? string.Empty);
		Ok = res.Ok;
		Error = res.Error ?? string.Empty;
		Revision = vol.Revision;
		if (res.Ok) {
			BureaucracyNetwork.BroadcastVolumeChanged(VolumeId, vol.Revision);
			VfsClientCache.ReceiveVolumeInvalidated(VolumeId, vol.Revision);
		}
		return UniTask.CompletedTask;
	}

	public void SerializeResult(RocketBinaryWriter writer) {
		writer.WriteBoolean(Ok);
		writer.WriteInt32(Revision);
		writer.WriteString(Error ?? string.Empty);
	}

	public void DeserializeResult(RocketBinaryReader reader) {
		Ok = reader.ReadBoolean();
		Revision = reader.ReadInt32();
		Error = reader.ReadString() ?? string.Empty;
	}
}

/// <summary>Client-to-server RPC executing a directory/delete/move/copy mutation on the host.</summary>
internal sealed class VfsMutateRpc : INetworkRPC {
	public byte Kind;
	public string VolumeId = string.Empty;
	public string PathA = string.Empty;
	public string PathB = string.Empty;
	public string TargetVolumeId = string.Empty;

	public bool Ok;
	public string Error = string.Empty;

	public void SerializeCall(RocketBinaryWriter writer) {
		writer.WriteByte(Kind);
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteString(PathA ?? string.Empty);
		writer.WriteString(PathB ?? string.Empty);
		writer.WriteString(TargetVolumeId ?? string.Empty);
	}

	public void DeserializeCall(RocketBinaryReader reader) {
		Kind = reader.ReadByte();
		VolumeId = reader.ReadString() ?? string.Empty;
		PathA = reader.ReadString() ?? string.Empty;
		PathB = reader.ReadString() ?? string.Empty;
		TargetVolumeId = reader.ReadString() ?? string.Empty;
	}

	public UniTask ProcessCall(long clientId) {
		if (!NetworkManager.IsServer || !VfsQuotas.TryResolveForVolumeId(VolumeId, out int authQuota)) {
			Ok = false;
			Error = "Invalid volume.";
			return UniTask.CompletedTask;
		}
		int authTargetQuota = 0;
		if ((VfsMutationKind)Kind == VfsMutationKind.CopyToVolume
			&& !VfsQuotas.TryResolveForVolumeId(TargetVolumeId, out authTargetQuota)) {
			Ok = false;
			Error = "Invalid target volume.";
			return UniTask.CompletedTask;
		}
		VfsResult res = VfsClientCache.ApplyHostMutation(
			(VfsMutationKind)Kind, VolumeId, authQuota, PathA, PathB, TargetVolumeId, authTargetQuota);
		Ok = res.Ok;
		Error = res.Error ?? string.Empty;
		return UniTask.CompletedTask;
	}

	public void SerializeResult(RocketBinaryWriter writer) {
		writer.WriteBoolean(Ok);
		writer.WriteString(Error ?? string.Empty);
	}

	public void DeserializeResult(RocketBinaryReader reader) {
		Ok = reader.ReadBoolean();
		Error = reader.ReadString() ?? string.Empty;
	}
}

/// <summary>Server-to-all lightweight invalidation broadcast when a volume revision changes.</summary>
internal sealed class VfsChangedNotifyMessage : INetworkMessage {
	public string VolumeId = string.Empty;
	public int Revision;

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteInt32(Revision);
	}

	public void Deserialize(RocketBinaryReader reader) {
		VolumeId = reader.ReadString() ?? string.Empty;
		Revision = reader.ReadInt32();
	}

	public void Process(long clientId) {
		if (NetworkManager.IsServer) return;
		VfsClientCache.ReceiveVolumeInvalidated(VolumeId, Revision);
	}
}

/// <summary>Format, relabel, wipe, or unformat action for a vanilla <c>ItemDataDisk</c>.</summary>
internal sealed class DiskFormatMessage : INetworkMessage {
	public long DiskReferenceId;
	public bool Format;
	public bool WipeContents;
	public string VolumeId = string.Empty;
	public string Label = string.Empty;

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteInt64(DiskReferenceId);
		writer.WriteBoolean(Format);
		writer.WriteBoolean(WipeContents);
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteString(Label ?? string.Empty);
	}

	public void Deserialize(RocketBinaryReader reader) {
		DiskReferenceId = reader.ReadInt64();
		Format = reader.ReadBoolean();
		WipeContents = reader.ReadBoolean();
		VolumeId = reader.ReadString() ?? string.Empty;
		Label = reader.ReadString() ?? string.Empty;
	}

	public void Process(long clientId) {
		BureaucracyHardwareSync.HandleDiskFormatMessage(this, clientId);
	}
}

/// <summary>Synchronises a <c>MotherboardPC</c>'s tuned VHF frequency across host and clients.</summary>
internal sealed class PcCommsFreqMessage : INetworkMessage {
	public long MotherboardId;
	public int FrequencyDeciMHz;

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteInt64(MotherboardId);
		writer.WriteInt32(FrequencyDeciMHz);
	}

	public void Deserialize(RocketBinaryReader reader) {
		MotherboardId = reader.ReadInt64();
		FrequencyDeciMHz = reader.ReadInt32();
	}

	public void Process(long clientId) {
		BureaucracyHardwareSync.HandleCommsFreqMessage(this, clientId);
	}
}
