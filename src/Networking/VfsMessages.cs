// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using Assets.Scripts.Networking;
using Bureaucracy.Core;
using Bureaucracy.Storage;
using LaunchPadBooster.Networking;

namespace Bureaucracy.Networking;

/// <summary>Client-to-server lazy-load request for a VFS directory listing.</summary>
internal sealed class VfsListRequestMessage : INetworkMessage {
	public string VolumeId = string.Empty;
	public string DirectoryPath = "/";

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteString(DirectoryPath ?? "/");
	}

	public void Deserialize(RocketBinaryReader reader) {
		VolumeId = reader.ReadString() ?? string.Empty;
		DirectoryPath = reader.ReadString() ?? "/";
	}

	public void Process(long clientId) {
		if (!NetworkManager.IsServer || !VfsQuotas.TryResolveForVolumeId(VolumeId, out int authQuota)) return;
		VfsVolume vol = SidecarWorldStore.GetOrLoadVolume(VolumeId, authQuota);
		VfsDirectoryListing listing = vol.ListDirectory(DirectoryPath);
		BureaucracyNetwork.SendDirectoryListingToClient(clientId, listing);
	}
}

/// <summary>Server-to-client lazy-load response carrying a directory listing (no file bodies).</summary>
internal sealed class VfsListResponseMessage : INetworkMessage {
	public string VolumeId = string.Empty;
	public string DirectoryPath = "/";
	public int Revision;
	public int UsedBytes;
	public int QuotaBytes;
	public List<VfsEntryInfo> Entries = new();

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteString(DirectoryPath ?? "/");
		writer.WriteInt32(Revision);
		writer.WriteInt32(UsedBytes);
		writer.WriteInt32(QuotaBytes);
		writer.WriteInt32(Entries.Count);
		for (int i = 0; i < Entries.Count; i++) {
			VfsEntryInfo e = Entries[i];
			writer.WriteString(e.Name ?? string.Empty);
			writer.WriteString(e.FullPath ?? string.Empty);
			writer.WriteBoolean(e.IsDirectory);
			writer.WriteInt32(e.SizeBytes);
			writer.WriteInt64(e.ModifiedUtcTicks);
		}
	}

	public void Deserialize(RocketBinaryReader reader) {
		VolumeId = reader.ReadString() ?? string.Empty;
		DirectoryPath = reader.ReadString() ?? "/";
		Revision = reader.ReadInt32();
		UsedBytes = reader.ReadInt32();
		QuotaBytes = reader.ReadInt32();
		int count = reader.ReadInt32();
		int capacity = count > 0 ? System.Math.Min(count, 4096) : 0;
		Entries = new List<VfsEntryInfo>(capacity);
		for (int i = 0; i < count; i++) {
			VfsEntryInfo entry = new() {
				Name = reader.ReadString() ?? string.Empty,
				FullPath = reader.ReadString() ?? string.Empty,
				IsDirectory = reader.ReadBoolean(),
				SizeBytes = reader.ReadInt32(),
				ModifiedUtcTicks = reader.ReadInt64()
			};
			if (i < 4096) {
				Entries.Add(entry);
			}
		}
	}

	public void Process(long clientId) {
		VfsClientCache.ReceiveDirectoryListing(new VfsDirectoryListing {
			VolumeId = VolumeId,
			DirectoryPath = DirectoryPath,
			Revision = Revision,
			UsedBytes = UsedBytes,
			QuotaBytes = QuotaBytes,
			Entries = Entries
		});
	}
}

/// <summary>Client-to-server lazy-load request for an individual file's contents.</summary>
internal sealed class VfsReadRequestMessage : INetworkMessage {
	public string VolumeId = string.Empty;
	public string FilePath = string.Empty;

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteString(FilePath ?? string.Empty);
	}

	public void Deserialize(RocketBinaryReader reader) {
		VolumeId = reader.ReadString() ?? string.Empty;
		FilePath = reader.ReadString() ?? string.Empty;
	}

	public void Process(long clientId) {
		if (!NetworkManager.IsServer || !VfsQuotas.TryResolveForVolumeId(VolumeId, out int authQuota)) return;
		VfsVolume vol = SidecarWorldStore.GetOrLoadVolume(VolumeId, authQuota);
		bool found = vol.TryReadFile(FilePath, out string body);
		BureaucracyNetwork.SendFileBodyToClient(clientId, VolumeId, FilePath, found, body);
	}
}

/// <summary>Server-to-client chunked response carrying an individual file body.</summary>
internal sealed class VfsReadResponseMessage : INetworkMessage {
	public string VolumeId = string.Empty;
	public string FilePath = string.Empty;
	public bool Found;
	public int ChunkIndex;
	public int ChunkCount;
	public string ChunkData = string.Empty;

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteString(FilePath ?? string.Empty);
		writer.WriteBoolean(Found);
		writer.WriteInt32(ChunkIndex);
		writer.WriteInt32(ChunkCount);
		writer.WriteString(ChunkData ?? string.Empty);
	}

	public void Deserialize(RocketBinaryReader reader) {
		VolumeId = reader.ReadString() ?? string.Empty;
		FilePath = reader.ReadString() ?? string.Empty;
		Found = reader.ReadBoolean();
		ChunkIndex = reader.ReadInt32();
		ChunkCount = reader.ReadInt32();
		ChunkData = reader.ReadString() ?? string.Empty;
	}

	public void Process(long clientId) {
		BureaucracyNetwork.ReceiveDownloadChunk(VolumeId, FilePath, Found, ChunkIndex, ChunkCount, ChunkData);
	}
}

/// <summary>Client-to-server chunked file upload message.</summary>
internal sealed class VfsWriteChunkMessage : INetworkMessage {
	public string VolumeId = string.Empty;
	public string FilePath = string.Empty;
	public int ChunkIndex;
	public int ChunkCount;
	public string ChunkData = string.Empty;

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteString(FilePath ?? string.Empty);
		writer.WriteInt32(ChunkIndex);
		writer.WriteInt32(ChunkCount);
		writer.WriteString(ChunkData ?? string.Empty);
	}

	public void Deserialize(RocketBinaryReader reader) {
		VolumeId = reader.ReadString() ?? string.Empty;
		FilePath = reader.ReadString() ?? string.Empty;
		ChunkIndex = reader.ReadInt32();
		ChunkCount = reader.ReadInt32();
		ChunkData = reader.ReadString() ?? string.Empty;
	}

	public void Process(long clientId) {
		if (!NetworkManager.IsServer) return;
		BureaucracyNetwork.ReceiveUploadChunk(clientId, VolumeId, FilePath, ChunkIndex, ChunkCount, ChunkData);
	}
}

/// <summary>Client-to-server VFS directory/delete/move/copy mutation message.</summary>
internal sealed class VfsMutateMessage : INetworkMessage {
	public byte Kind;
	public string VolumeId = string.Empty;
	public string PathA = string.Empty;
	public string PathB = string.Empty;
	public string TargetVolumeId = string.Empty;

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteByte(Kind);
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteString(PathA ?? string.Empty);
		writer.WriteString(PathB ?? string.Empty);
		writer.WriteString(TargetVolumeId ?? string.Empty);
	}

	public void Deserialize(RocketBinaryReader reader) {
		Kind = reader.ReadByte();
		VolumeId = reader.ReadString() ?? string.Empty;
		PathA = reader.ReadString() ?? string.Empty;
		PathB = reader.ReadString() ?? string.Empty;
		TargetVolumeId = reader.ReadString() ?? string.Empty;
	}

	public void Process(long clientId) {
		if (!NetworkManager.IsServer) return;
		if (!VfsQuotas.TryResolveForVolumeId(VolumeId, out int authQuota)) {
			BureaucracyNetwork.SendOperationErrorToClient(clientId, VolumeId, PathA, "Invalid volume.");
			return;
		}
		int authTargetQuota = 0;
		if ((VfsMutationKind)Kind == VfsMutationKind.CopyToVolume
			&& !VfsQuotas.TryResolveForVolumeId(TargetVolumeId, out authTargetQuota)) {
			BureaucracyNetwork.SendOperationErrorToClient(clientId, VolumeId, PathA, "Invalid target volume.");
			return;
		}
		VfsResult res = VfsClientCache.ApplyHostMutation((VfsMutationKind)Kind, VolumeId, authQuota, PathA, PathB, TargetVolumeId, authTargetQuota);
		if (!res.Ok) {
			BureaucracyNetwork.SendOperationErrorToClient(clientId, VolumeId, PathA, res.Error);
		}
	}
}

/// <summary>Server-to-client error notification when a VFS write or mutation fails on the host.</summary>
internal sealed class VfsOperationErrorMessage : INetworkMessage {
	public string VolumeId = string.Empty;
	public string Path = string.Empty;
	public string Error = string.Empty;

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteString(VolumeId ?? string.Empty);
		writer.WriteString(Path ?? string.Empty);
		writer.WriteString(Error ?? string.Empty);
	}

	public void Deserialize(RocketBinaryReader reader) {
		VolumeId = reader.ReadString() ?? string.Empty;
		Path = reader.ReadString() ?? string.Empty;
		Error = reader.ReadString() ?? string.Empty;
	}

	public void Process(long clientId) {
		VfsClientCache.ReceiveOperationError(VolumeId, Path, Error);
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

/// <summary>PIN set, clear, lock, or unlock action for a <c>MotherboardPC</c>.</summary>
internal sealed class PcPinActionMessage : INetworkMessage {
	public long MotherboardId;
	public byte ActionKind;
	public string PinText = string.Empty;
	public bool ResultingLocked;
	public bool ResultingHasPin;
	public bool Rejected;
	public string Error = string.Empty;

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteInt64(MotherboardId);
		writer.WriteByte(ActionKind);
		writer.WriteString(PinText ?? string.Empty);
		writer.WriteBoolean(ResultingLocked);
		writer.WriteBoolean(ResultingHasPin);
		writer.WriteBoolean(Rejected);
		writer.WriteString(Error ?? string.Empty);
	}

	public void Deserialize(RocketBinaryReader reader) {
		MotherboardId = reader.ReadInt64();
		ActionKind = reader.ReadByte();
		PinText = reader.ReadString() ?? string.Empty;
		ResultingLocked = reader.ReadBoolean();
		ResultingHasPin = reader.ReadBoolean();
		Rejected = reader.ReadBoolean();
		Error = reader.ReadString() ?? string.Empty;
	}

	public void Process(long clientId) {
		BureaucracyNetwork.HandlePinActionMessage(this, clientId);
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
