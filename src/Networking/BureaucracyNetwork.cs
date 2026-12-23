// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Assets.Scripts.Networking;
using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Items;
using Bureaucracy.Core;
using Bureaucracy.Hardware;
using Bureaucracy.Storage;
using LaunchPadBooster;
using LaunchPadBooster.Networking;
using Stationeers.ModKit;
using Stationeers.ModKit.Networking;

namespace Bureaucracy.Networking;

/// <summary>
/// Lightweight join-prefix serialiser syncing only formatted Data Disk metadata and PC PIN lock states.
/// File bodies are never sent on join; clients lazy-load them on demand.
/// </summary>
internal sealed class BureaucracyJoinPrefix : IJoinPrefixSerializer {
	private const int MaxJoinEntries = 4096;

	public void SerializeJoinPrefix(RocketBinaryWriter writer) {
		List<FormattedDiskInfo> disks = DataDiskRegistry.Snapshot();
		int diskCount = Math.Min(disks.Count, MaxJoinEntries);
		writer.WriteInt32(diskCount);
		for (int i = 0; i < diskCount; i++) {
			writer.WriteInt64(disks[i].DiskReferenceId);
			writer.WriteString(disks[i].VolumeId);
			writer.WriteString(disks[i].Label);
		}

		List<PcMotherboard> pcs = PcMotherboard.SnapshotActive();
		int pcCount = Math.Min(pcs.Count, MaxJoinEntries);
		writer.WriteInt32(pcCount);
		for (int i = 0; i < pcCount; i++) {
			writer.WriteInt64(pcs[i].ReferenceId);
			writer.WriteBoolean(pcs[i].HasPin);
			writer.WriteBoolean(pcs[i].IsPinLocked);
		}
	}

	public void DeserializeJoinPrefix(RocketBinaryReader reader) {
		DataDiskRegistry.Clear();
		int diskCount = reader.ReadInt32();
		for (int i = 0; i < diskCount; i++) {
			long id = reader.ReadInt64();
			string vid = reader.ReadString() ?? string.Empty;
			string label = reader.ReadString() ?? "DATA_DISK";
			if (i < MaxJoinEntries && id != 0L) {
				DataDiskRegistry.SetFormatted(id, vid, label, markDirty: false);
			}
		}

		int pcCount = reader.ReadInt32();
		for (int i = 0; i < pcCount; i++) {
			long boardId = reader.ReadInt64();
			bool hasPin = reader.ReadBoolean();
			bool isLocked = reader.ReadBoolean();
			if (i < MaxJoinEntries && boardId != 0L) {
				PcMotherboard.RecordClientPinState(boardId, hasPin, isLocked);
			}
		}
	}
}

/// <summary>Registers all Bureaucracy <see cref="INetworkMessage"/> types and join-prefix serialiser.</summary>
public static class BureaucracyNetworkSetup {
	/// <summary>Registers network messages and join-prefix serialiser with LaunchPadBooster.</summary>
	public static void Register(Mod mod) {
		mod.Networking.JoinPrefixSerializer = new BureaucracyJoinPrefix();
		mod.Networking.RegisterMessage<VfsListRequestMessage>();
		mod.Networking.RegisterMessage<VfsListResponseMessage>();
		mod.Networking.RegisterMessage<VfsReadRequestMessage>();
		mod.Networking.RegisterMessage<VfsReadResponseMessage>();
		mod.Networking.RegisterMessage<VfsWriteChunkMessage>();
		mod.Networking.RegisterMessage<VfsMutateMessage>();
		mod.Networking.RegisterMessage<VfsOperationErrorMessage>();
		mod.Networking.RegisterMessage<VfsChangedNotifyMessage>();
		mod.Networking.RegisterMessage<DiskFormatMessage>();
		mod.Networking.RegisterMessage<PcPinActionMessage>();
		mod.Networking.RegisterMessage<PcCommsFreqMessage>();
		mod.Networking.RegisterMessage<RadioTransferOfferMessage>();
		mod.Networking.RegisterMessage<RadioTransferActionMessage>();
		mod.Networking.RegisterMessage<RadioTransferProgressMessage>();
	}
}

/// <summary>
/// Manages chunked VFS file uploads/downloads, disk formatting sync, and PIN lock actions.
/// </summary>
public static class BureaucracyNetwork {
	private static readonly NetworkChunkBuffer DownloadBuffers = new();
	private static readonly NetworkChunkBuffer UploadBuffers = new();

	/// <summary>Clears in-flight chunk buffers on world unload.</summary>
	public static void Clear() {
		DownloadBuffers.Clear();
		UploadBuffers.Clear();
	}

	internal static void RequestDirectoryListing(string volumeId, string dirPath) {
		new VfsListRequestMessage {
			VolumeId = volumeId,
			DirectoryPath = dirPath
		}.SendToHost();
	}

	internal static void SendDirectoryListingToClient(long clientId, VfsDirectoryListing listing) {
		new VfsListResponseMessage {
			VolumeId = listing.VolumeId,
			DirectoryPath = listing.DirectoryPath,
			Revision = listing.Revision,
			UsedBytes = listing.UsedBytes,
			QuotaBytes = listing.QuotaBytes,
			Entries = listing.Entries
		}.SendToClientId(clientId);
	}

	internal static void RequestFileRead(string volumeId, string filePath) {
		new VfsReadRequestMessage {
			VolumeId = volumeId,
			FilePath = filePath
		}.SendToHost();
	}

	internal static void SendFileBodyToClient(long clientId, string volumeId, string filePath, bool found, string body) {
		if (!found || string.IsNullOrEmpty(body)) {
			new VfsReadResponseMessage {
				VolumeId = volumeId,
				FilePath = filePath,
				Found = found,
				ChunkIndex = 0,
				ChunkCount = 1,
				ChunkData = body ?? string.Empty
			}.SendToClientId(clientId);
			return;
		}
		List<string> chunks = NetworkChunkBuffer.Split(body);
		for (int i = 0; i < chunks.Count; i++) {
			new VfsReadResponseMessage {
				VolumeId = volumeId,
				FilePath = filePath,
				Found = true,
				ChunkIndex = i,
				ChunkCount = chunks.Count,
				ChunkData = chunks[i]
			}.SendToClientId(clientId);
		}
	}

	internal static void UploadFile(string volumeId, string filePath, string content) {
		List<string> chunks = NetworkChunkBuffer.Split(content ?? string.Empty);
		for (int i = 0; i < chunks.Count; i++) {
			new VfsWriteChunkMessage {
				VolumeId = volumeId,
				FilePath = filePath,
				ChunkIndex = i,
				ChunkCount = chunks.Count,
				ChunkData = chunks[i]
			}.SendToHost();
		}
	}

	internal static void SendMutation(
		VfsMutationKind kind,
		string volumeId,
		string pathA,
		string pathB,
		string targetVolumeId
	) {
		new VfsMutateMessage {
			Kind = (byte)kind,
			VolumeId = volumeId,
			PathA = pathA,
			PathB = pathB,
			TargetVolumeId = targetVolumeId
		}.SendToHost();
	}

	internal static void BroadcastVolumeChanged(string volumeId, int revision) {
		if (!NetworkManager.IsServer) {
			return;
		}
		new VfsChangedNotifyMessage {
			VolumeId = volumeId,
			Revision = revision
		}.SendAll(-1L);
	}

	internal static void SendOperationErrorToClient(long clientId, string volumeId, string path, string error) {
		new VfsOperationErrorMessage {
			VolumeId = volumeId ?? string.Empty,
			Path = path ?? string.Empty,
			Error = error ?? "Operation failed."
		}.SendToClientId(clientId);
	}

	/// <summary>Formats, relabels, wipes, or unformats a vanilla Data Disk across host and clients.</summary>
	public static void RequestDiskFormat(long diskRefId, bool format, bool wipeContents, string label) {
		DiskFormatMessage msg = new() {
			DiskReferenceId = diskRefId,
			Format = format,
			WipeContents = wipeContents,
			Label = VfsPathHelper.SanitiseVolumeLabel(label)
		};
		if (!NetworkManager.IsClient) {
			HandleDiskFormatMessage(msg);
		} else {
			msg.SendToHost();
		}
	}

	/// <summary>Sends a PIN lock/unlock/set/clear action for a <see cref="PcMotherboard"/>.</summary>
	public static void RequestPinAction(long motherboardId, byte actionKind, string pinText) {
		PcPinActionMessage msg = new() {
			MotherboardId = motherboardId,
			ActionKind = actionKind,
			PinText = pinText ?? string.Empty
		};
		if (!NetworkManager.IsClient) {
			HandlePinActionMessage(msg, -1L);
		} else {
			msg.SendToHost();
		}
	}

	/// <summary>Requests a VHF frequency change for a <see cref="PcMotherboard"/> across host and clients.</summary>
	public static void RequestCommsFrequency(long motherboardId, int deciMHz) {
		PcCommsFreqMessage msg = new() {
			MotherboardId = motherboardId,
			FrequencyDeciMHz = deciMHz
		};
		if (!NetworkManager.IsClient) {
			HandleCommsFreqMessage(msg);
		} else {
			msg.SendToHost();
		}
	}

	internal static void ReceiveDownloadChunk(string volumeId, string filePath, bool found, int index, int count, string data) {
		if (!found || count <= 1) {
			VfsClientCache.ReceiveFileBody(volumeId, filePath, found, data);
			return;
		}
		string key = $"{volumeId}|{filePath}";
		if (DownloadBuffers.TryAdd(key, index, count, data, out string full)) {
			VfsClientCache.ReceiveFileBody(volumeId, filePath, true, full);
		}
	}

	internal static void ReceiveUploadChunk(
		long senderId,
		string volumeId,
		string filePath,
		int index,
		int count,
		string data
	) {
		if (!VfsQuotas.TryResolveForVolumeId(volumeId, out int authQuota)) {
			SendOperationErrorToClient(senderId, volumeId, filePath, "Invalid volume.");
			return;
		}
		if (!TryAssembleUpload(senderId, volumeId, filePath, index, count, data, out string full)) {
			return;
		}
		VfsVolume vol = SidecarWorldStore.GetOrLoadVolume(volumeId, authQuota);
		VfsResult res = vol.WriteFile(filePath, full);
		if (res.Ok) {
			BroadcastVolumeChanged(volumeId, vol.Revision);
			VfsClientCache.ReceiveVolumeInvalidated(volumeId, vol.Revision);
		} else {
			SendOperationErrorToClient(senderId, volumeId, filePath, res.Error);
		}
	}

	private static bool TryAssembleUpload(long senderId, string volumeId, string filePath, int index, int count, string data, out string full) {
		full = string.Empty;
		if (data != null && data.Length > NetworkChunkBuffer.ChunkSizeChars) {
			SendOperationErrorToClient(senderId, volumeId, filePath, "Chunk exceeds maximum size.");
			return false;
		}
		if (count == 1 && index == 0) {
			full = data ?? string.Empty;
			return true;
		}
		string key = $"{senderId}|{volumeId}|{filePath}";
		return UploadBuffers.TryAdd(key, index, count, data, out full);
	}

	internal static void HandleDiskFormatMessage(DiskFormatMessage msg) =>
		BureaucracyHardwareSync.HandleDiskFormatMessage(msg);

	internal static void HandlePinActionMessage(PcPinActionMessage msg, long senderClientId) =>
		BureaucracyHardwareSync.HandlePinActionMessage(msg, senderClientId);

	internal static void HandleCommsFreqMessage(PcCommsFreqMessage msg) =>
		BureaucracyHardwareSync.HandleCommsFreqMessage(msg);
}

/// <summary>Host-authoritative handlers for Data Disk formatting, PC PIN lock actions, and VHF frequency sync.</summary>
internal static class BureaucracyHardwareSync {
	private const float InteractRangeMeters = 10f;

	internal static void HandleDiskFormatMessage(DiskFormatMessage msg, long senderClientId = 0L) {
		if (msg.DiskReferenceId == 0L) return;
		if (!NetworkManager.IsClient) {
			ApplyDiskFormatOnHost(msg, senderClientId);
			return;
		}
		if (msg.Format) {
			DataDiskRegistry.SetFormatted(msg.DiskReferenceId, msg.VolumeId, msg.Label, markDirty: false);
			if (msg.WipeContents) {
				VfsClientCache.ReceiveVolumeInvalidated(msg.VolumeId, -1);
			}
		} else if (DataDiskRegistry.Unformat(msg.DiskReferenceId, out string removedId, markDirty: false)
			&& !string.IsNullOrEmpty(removedId)) {
			VfsClientCache.ReceiveVolumeInvalidated(removedId, -1);
		}
	}

	internal static void HandlePinActionMessage(PcPinActionMessage msg, long senderClientId) {
		PcMotherboard board = PcMotherboard.FindById(msg.MotherboardId);
		if (!NetworkManager.IsClient) {
			HandlePinActionOnHost(board, msg, senderClientId);
			return;
		}
		if (msg.Rejected) {
			board?.NotifyClientPinRejected(msg.Error);
			return;
		}
		PcMotherboard.RecordClientPinState(msg.MotherboardId, msg.ResultingHasPin, msg.ResultingLocked);
		board?.ApplyClientPinState(msg.ResultingHasPin, msg.ResultingLocked);
	}

	internal static void HandleCommsFreqMessage(PcCommsFreqMessage msg, long senderClientId = 0L) {
		PcMotherboard board = PcMotherboard.FindById(msg.MotherboardId);
		if (board == null || !IsSenderInRangeOfThing(senderClientId, board.ParentComputer?.AsThing())) return;
		board.ApplyCommsFrequency(msg.FrequencyDeciMHz);
		if (NetworkManager.IsServer) {
			new PcCommsFreqMessage {
				MotherboardId = msg.MotherboardId,
				FrequencyDeciMHz = board.CommsFrequencyDeciMHz
			}.SendAll(-1L);
		}
	}

	private static void HandlePinActionOnHost(PcMotherboard board, PcPinActionMessage msg, long senderClientId) {
		if (board == null || !IsSenderInRangeOfThing(senderClientId, board.ParentComputer?.AsThing())) return;
		if (board.ApplyHostPinAction(msg.ActionKind, msg.PinText)) {
			if (NetworkManager.IsServer) {
				new PcPinActionMessage {
					MotherboardId = msg.MotherboardId,
					ActionKind = 0,
					ResultingHasPin = board.HasPin,
					ResultingLocked = board.IsPinLocked
				}.SendAll(-1L);
			}
			return;
		}
		string err = msg.ActionKind == 1 ? "PIN must be 4 digits." : "Incorrect PIN.";
		if (NetworkManager.IsServer && senderClientId > 0L) {
			new PcPinActionMessage {
				MotherboardId = msg.MotherboardId,
				ActionKind = 0,
				Rejected = true,
				Error = err
			}.SendToClientId(senderClientId);
		} else {
			board.NotifyClientPinRejected(err);
		}
	}

	private static void ApplyDiskFormatOnHost(DiskFormatMessage msg, long senderClientId) {
		DataDisk disk = Thing.Find<DataDisk>(msg.DiskReferenceId);
		if (disk == null || !IsSenderInRangeOfThing(senderClientId, disk)) {
			return;
		}
		if (msg.Format) {
			string existingVolId = DataDiskRegistry.TryGet(msg.DiskReferenceId, out FormattedDiskInfo prev) ? prev.VolumeId : string.Empty;
			if (msg.WipeContents && !string.IsNullOrEmpty(existingVolId)) {
				SidecarWorldStore.DeleteVolume(existingVolId);
				existingVolId = string.Empty;
			}
			FormattedDiskInfo info = DataDiskRegistry.SetFormatted(msg.DiskReferenceId, existingVolId, msg.Label);
			VfsVolume vol = SidecarWorldStore.GetOrLoadVolume(info.VolumeId, VfsQuotas.DataDiskBytes);
			msg.VolumeId = info.VolumeId;
			msg.Label = info.Label;
			BureaucracyNetwork.BroadcastVolumeChanged(info.VolumeId, vol.Revision);
		} else if (DataDiskRegistry.Unformat(msg.DiskReferenceId, out string removedId)) {
			SidecarWorldStore.DeleteVolume(removedId);
		}
		if (NetworkManager.IsServer) {
			msg.SendAll(-1L);
		}
	}

	private static bool IsSenderInRangeOfThing(long senderClientId, Thing target) {
		if (!NetworkManager.IsServer || senderClientId <= 0L) {
			return true;
		}
		return target != null && HeldItemValidation.TryValidateSenderInRange(senderClientId, target.Position, InteractRangeMeters, out _);
	}
}
