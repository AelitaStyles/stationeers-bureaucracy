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
using Cysharp.Threading.Tasks;
using LaunchPadBooster;
using LaunchPadBooster.Networking;
using Stationeers.ModKit;
using Stationeers.ModKit.Networking;

namespace Bureaucracy.Networking;

/// <summary>
/// Lightweight join-prefix serialiser syncing only formatted Data Disk metadata.
/// File bodies are never sent on join; clients lazy-load them on demand via <see cref="INetworkRPC"/>.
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
	}

	public void DeserializeJoinPrefix(RocketBinaryReader reader) {
		DataDiskRegistry.Clear();
		int diskCount = reader.ReadInt32();
		if (diskCount <= 0 || diskCount > MaxJoinEntries) {
			return;
		}
		for (int i = 0; i < diskCount; i++) {
			long id = reader.ReadInt64();
			string vid = reader.ReadString() ?? string.Empty;
			string label = reader.ReadString() ?? "DATA_DISK";
			if (id != 0L) {
				DataDiskRegistry.SetFormatted(id, vid, label, markDirty: false);
			}
		}
	}
}

/// <summary>Registers all Bureaucracy <see cref="INetworkRPC"/> and <see cref="INetworkMessage"/> types.</summary>
public static class BureaucracyNetworkSetup {
	/// <summary>Registers RPCs, network messages, and join-prefix serialiser with LaunchPadBooster.</summary>
	public static void Register(Mod mod) {
		mod.Networking.JoinPrefixSerializer = new BureaucracyJoinPrefix();
		mod.Networking.RegisterRPC<VfsListRpc>();
		mod.Networking.RegisterRPC<VfsReadRpc>();
		mod.Networking.RegisterRPC<VfsWriteRpc>();
		mod.Networking.RegisterRPC<VfsMutateRpc>();
		mod.Networking.RegisterMessage<VfsChangedNotifyMessage>();
		mod.Networking.RegisterMessage<DiskFormatMessage>();
		mod.Networking.RegisterMessage<PcCommsFreqMessage>();
	}
}

/// <summary>
/// Manages LaunchPadBooster <see cref="INetworkRPC"/> VFS requests/uploads, volume invalidation broadcasts,
/// disk formatting sync, and VHF frequency sync.
/// </summary>
public static class BureaucracyNetwork {
	private static readonly RpcSessionScope SessionScope = new();

	/// <summary>Invalidates any in-flight client RPCs on world unload.</summary>
	public static void Clear() => SessionScope.Invalidate();

	internal static void RequestDirectoryListing(string volumeId, string dirPath) =>
		RunListRpcAsync(SessionScope.CurrentGeneration, volumeId, dirPath).Forget();

	internal static void RequestFileRead(string volumeId, string filePath) =>
		RunReadRpcAsync(SessionScope.CurrentGeneration, volumeId, filePath).Forget();

	internal static void UploadFile(string volumeId, string filePath, string content) =>
		RunWriteRpcAsync(SessionScope.CurrentGeneration, volumeId, filePath, content).Forget();

	internal static void SendMutation(
		VfsMutationKind kind,
		string volumeId,
		string pathA,
		string pathB,
		string targetVolumeId
	) => RunMutateRpcAsync(SessionScope.CurrentGeneration, kind, volumeId, pathA, pathB, targetVolumeId).Forget();

	internal static void BroadcastVolumeChanged(string volumeId, int revision) =>
		new VfsChangedNotifyMessage {
			VolumeId = volumeId,
			Revision = revision
		}.BroadcastToClients();

	/// <summary>Formats, relabels, wipes, or unformats a vanilla Data Disk across host and clients.</summary>
	public static void RequestDiskFormat(long diskRefId, bool format, bool wipeContents, string label) {
		DiskFormatMessage msg = new() {
			DiskReferenceId = diskRefId,
			Format = format,
			WipeContents = wipeContents,
			Label = VfsPathHelper.SanitiseVolumeLabel(label)
		};
		if (!NetworkManager.IsClient) {
			BureaucracyHardwareSync.HandleDiskFormatMessage(msg);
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
			BureaucracyHardwareSync.HandleCommsFreqMessage(msg);
		} else {
			msg.SendToHost();
		}
	}

	private static async UniTaskVoid RunListRpcAsync(int gen, string volumeId, string dirPath) {
		VfsListRpc rpc = new() { VolumeId = volumeId, DirectoryPath = dirPath };
		try {
			await rpc.CallHost();
			if (!SessionScope.IsCurrent(gen)) return;
			if (rpc.Ok && rpc.Listing != null) {
				VfsClientCache.ReceiveDirectoryListing(rpc.Listing);
			} else {
				VfsClientCache.ClearPendingDirectory(volumeId, dirPath);
			}
		} catch (Exception ex) {
			if (!SessionScope.IsCurrent(gen)) return;
			VfsClientCache.ClearPendingDirectory(volumeId, dirPath);
			BureaucracyPlugin.Log?.LogWarning($"VFS list RPC failed: {ex.Message}");
		}
	}

	private static async UniTaskVoid RunReadRpcAsync(int gen, string volumeId, string filePath) {
		VfsReadRpc rpc = new() { VolumeId = volumeId, FilePath = filePath };
		try {
			await rpc.CallHost();
			if (!SessionScope.IsCurrent(gen)) return;
			VfsClientCache.ReceiveFileBody(volumeId, filePath, rpc.Found, rpc.Body);
		} catch (Exception ex) {
			if (!SessionScope.IsCurrent(gen)) return;
			VfsClientCache.ReceiveFileBody(volumeId, filePath, false, string.Empty);
			VfsClientCache.ReceiveOperationError(volumeId, filePath, $"Read failed: {ex.Message}");
		}
	}

	private static async UniTaskVoid RunWriteRpcAsync(int gen, string volumeId, string filePath, string content) {
		VfsWriteRpc rpc = new() { VolumeId = volumeId, FilePath = filePath, Content = content ?? string.Empty };
		try {
			await rpc.CallHost();
			if (!SessionScope.IsCurrent(gen)) return;
			if (!rpc.Ok) {
				VfsClientCache.ReceiveOperationError(volumeId, filePath, rpc.Error);
			}
		} catch (Exception ex) {
			if (!SessionScope.IsCurrent(gen)) return;
			VfsClientCache.ReceiveOperationError(volumeId, filePath, $"Write failed: {ex.Message}");
		}
	}

	private static async UniTaskVoid RunMutateRpcAsync(
		int gen,
		VfsMutationKind kind,
		string volumeId,
		string pathA,
		string pathB,
		string targetVolumeId
	) {
		VfsMutateRpc rpc = new() {
			Kind = (byte)kind,
			VolumeId = volumeId,
			PathA = pathA,
			PathB = pathB,
			TargetVolumeId = targetVolumeId
		};
		try {
			await rpc.CallHost();
			if (!SessionScope.IsCurrent(gen)) return;
			if (!rpc.Ok) {
				VfsClientCache.ReceiveOperationError(volumeId, pathA, rpc.Error);
			}
		} catch (Exception ex) {
			if (!SessionScope.IsCurrent(gen)) return;
			VfsClientCache.ReceiveOperationError(volumeId, pathA, $"Operation failed: {ex.Message}");
		}
	}
}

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

	internal static void HandleCommsFreqMessage(PcCommsFreqMessage msg, long senderClientId = 0L) {
		PcMotherboard board = PcMotherboard.FindById(msg.MotherboardId);
		if (board == null || !IsSenderInRangeOfThing(senderClientId, board.ParentComputer?.AsThing())) return;
		board.ApplyCommsFrequency(msg.FrequencyDeciMHz);
		new PcCommsFreqMessage {
			MotherboardId = msg.MotherboardId,
			FrequencyDeciMHz = board.CommsFrequencyDeciMHz
		}.SendToPeers();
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
		msg.SendToPeers();
	}

	private static bool IsSenderInRangeOfThing(long senderClientId, Thing target) {
		if (!NetworkManager.IsServer || senderClientId <= 0L) {
			return true;
		}
		return target != null && HeldItemValidation.TryValidateSenderInRange(senderClientId, target.Position, InteractRangeMeters, out _);
	}
}
