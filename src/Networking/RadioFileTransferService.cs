// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Text;
using Assets.Scripts.Networking;
using Bureaucracy.Compat;
using Bureaucracy.Core;
using Bureaucracy.Hardware;
using Bureaucracy.Storage;
using LaunchPadBooster.Networking;
using UnityEngine;

namespace Bureaucracy.Networking;

/// <summary>Client-visible snapshot of a pending incoming radio file offer.</summary>
public sealed class PendingRadioOffer {
	/// <summary>Server-assigned transfer identifier.</summary>
	public int TransferId { get; set; }
	/// <summary>Sender PC motherboard ID.</summary>
	public long SenderMotherboardId { get; set; }
	/// <summary>Sender callsign.</summary>
	public string SenderCallsign { get; set; } = string.Empty;
	/// <summary>Filename offered for delivery into <c>C:/inbox/</c>.</summary>
	public string FileName { get; set; } = string.Empty;
	/// <summary>Total UTF-8 byte length.</summary>
	public int TotalBytes { get; set; }
	/// <summary>Frequency in tenths of a MHz.</summary>
	public int FrequencyDeciMHz { get; set; }
}

/// <summary>Client-visible snapshot of an active or recently finished radio file transfer.</summary>
public sealed class RadioTransferStatus {
	/// <summary>Server-assigned transfer identifier.</summary>
	public int TransferId { get; set; }
	/// <summary>True when this PC is transmitting; false when receiving.</summary>
	public bool IsSending { get; set; }
	/// <summary>Filename being transferred.</summary>
	public string FileName { get; set; } = string.Empty;
	/// <summary>Bytes transferred so far.</summary>
	public int BytesSent { get; set; }
	/// <summary>Total UTF-8 bytes.</summary>
	public int TotalBytes { get; set; }
	/// <summary>Current RF link quality (<c>0..1</c>).</summary>
	public float LinkQuality { get; set; }
	/// <summary>True while still ticking.</summary>
	public bool IsActive { get; set; }
	/// <summary>Human-readable terminal status note.</summary>
	public string StatusNote { get; set; } = string.Empty;
}

/// <summary>
/// Server-authoritative paced 1200-baud VHF packet-radio file transfer service
/// plus client-side offer/progress state store.
/// </summary>
public static class RadioFileTransferService {
	private sealed class ServerTransfer {
		public int TransferId;
		public long SenderId;
		public long ReceiverId;
		public int FrequencyDeciMHz;
		public string FileName = string.Empty;
		public string Payload = string.Empty;
		public int TotalBytes;
		public int BytesSent;
		public bool Accepted;
		public float CreatedTime;
	}

	private const float TickIntervalSeconds = 1.0f;
	private const float OfferTimeoutSeconds = 90.0f;

	private static readonly Dictionary<int, ServerTransfer> ServerTransfers = new();
	private static readonly Dictionary<long, PendingRadioOffer> ClientOffersByBoard = new();
	private static readonly Dictionary<long, RadioTransferStatus> ClientStatusByBoard = new();
	private static int _nextTransferId = 1;
	private static float _nextTickTime;

	/// <summary>Raised when a PC's incoming offer or active radio transfer state changes.</summary>
	public static event Action<long> OnTransferStateChanged;

	/// <summary>Clears all transfer state on world unload.</summary>
	public static void Clear() {
		ServerTransfers.Clear();
		ClientOffersByBoard.Clear();
		ClientStatusByBoard.Clear();
		_nextTransferId = 1;
		_nextTickTime = 0f;
	}

	/// <summary>Aborts active transfers and clears pending offers/status when a <see cref="PcMotherboard"/> is destroyed.</summary>
	public static void OnBoardDestroyed(long motherboardId) {
		if (motherboardId == 0L) return;
		ClientOffersByBoard.Remove(motherboardId);
		ClientStatusByBoard.Remove(motherboardId);
		if (NetworkManager.IsClient || ServerTransfers.Count == 0) {
			return;
		}
		List<ServerTransfer> affected = new();
		foreach (ServerTransfer tx in ServerTransfers.Values) {
			if (tx.SenderId == motherboardId || tx.ReceiverId == motherboardId) {
				affected.Add(tx);
			}
		}
		for (int i = 0; i < affected.Count; i++) {
			ServerTransfer tx = affected[i];
			ServerTransfers.Remove(tx.TransferId);
			DispatchProgress(tx, 0f, 2, "CARRIER LOST");
		}
	}

	/// <summary>Gets any pending incoming radio file offer for <paramref name="motherboardId"/>.</summary>
	public static PendingRadioOffer GetPendingOffer(long motherboardId) =>
		ClientOffersByBoard.TryGetValue(motherboardId, out PendingRadioOffer offer) ? offer : null;

	/// <summary>Gets the active or latest radio file transfer status for <paramref name="motherboardId"/>.</summary>
	public static RadioTransferStatus GetStatus(long motherboardId) =>
		ClientStatusByBoard.TryGetValue(motherboardId, out RadioTransferStatus status) ? status : null;

	/// <summary>Initiates a VHF packet-radio file offer from a PC.</summary>
	public static void InitiateOffer(
		long senderBoardId,
		string callsign,
		int frequencyDeciMHz,
		string sourceVolumeId,
		string sourcePath
	) {
		RadioTransferOfferMessage msg = new() {
			SenderMotherboardId = senderBoardId,
			SenderCallsign = callsign ?? "PC",
			FrequencyDeciMHz = frequencyDeciMHz,
			SourceVolumeId = sourceVolumeId ?? string.Empty,
			SourcePath = sourcePath ?? string.Empty,
			FileName = VfsPathHelper.GetLeafName(sourcePath)
		};
		if (!NetworkManager.IsClient) {
			HandleOfferMessage(msg);
		} else {
			msg.SendToHost();
		}
	}

	/// <summary>Accepts, declines, or cancels a transfer from a PC.</summary>
	public static void SendAction(int transferId, long motherboardId, byte actionKind) {
		RadioTransferActionMessage msg = new() {
			TransferId = transferId,
			MotherboardId = motherboardId,
			ActionKind = actionKind
		};
		if (!NetworkManager.IsClient) {
			HandleActionMessage(msg);
		} else {
			msg.SendToHost();
		}
	}

	/// <summary>Ticks all active server-side packet-radio transfers at 1 Hz.</summary>
	public static void UpdateHostTick() {
		if (NetworkManager.IsClient || ServerTransfers.Count == 0) {
			return;
		}
		float now = Time.unscaledTime;
		if (now < _nextTickTime) {
			return;
		}
		_nextTickTime = now + TickIntervalSeconds;

		List<int> ids = new(ServerTransfers.Keys);
		for (int i = 0; i < ids.Count; i++) {
			if (ServerTransfers.TryGetValue(ids[i], out ServerTransfer tx)) {
				TickSingleTransfer(tx, now);
			}
		}
	}

	internal static void HandleOfferMessage(RadioTransferOfferMessage msg) {
		if (NetworkManager.IsClient) {
			ClientOffersByBoard[msg.TargetMotherboardId] = new PendingRadioOffer {
				TransferId = msg.TransferId,
				SenderMotherboardId = msg.SenderMotherboardId,
				SenderCallsign = msg.SenderCallsign,
				FileName = msg.FileName,
				TotalBytes = msg.TotalBytes,
				FrequencyDeciMHz = msg.FrequencyDeciMHz
			};
			OnTransferStateChanged?.Invoke(msg.TargetMotherboardId);
			return;
		}
		HostStartOffer(msg);
	}

	internal static void HandleActionMessage(RadioTransferActionMessage msg) {
		if (NetworkManager.IsClient || !ServerTransfers.TryGetValue(msg.TransferId, out ServerTransfer tx)) {
			return;
		}
		switch (msg.ActionKind) {
			case 1:
				if (!tx.Accepted) TryAcceptOffer(tx, msg.MotherboardId);
				break;
			case 2:
				TryDeclineOffer(tx, msg.MotherboardId);
				break;
			case 3:
				TryCancelTransfer(tx, msg.MotherboardId);
				break;
		}
	}

	private static void TryDeclineOffer(ServerTransfer tx, long motherboardId) {
		if (tx.Accepted || motherboardId == 0L || motherboardId == tx.SenderId) {
			return;
		}
		ServerTransfers.Remove(tx.TransferId);
		DispatchProgress(tx, 0f, 3, "Offer declined.");
	}

	private static void TryCancelTransfer(ServerTransfer tx, long motherboardId) {
		if (motherboardId != tx.SenderId && motherboardId != tx.ReceiverId) {
			return;
		}
		ServerTransfers.Remove(tx.TransferId);
		DispatchProgress(tx, 0f, 3, "Transfer cancelled.");
	}

	private static void TryAcceptOffer(ServerTransfer tx, long receiverBoardId) {
		if (receiverBoardId == 0L || receiverBoardId == tx.SenderId || HasActiveTransferForBoard(receiverBoardId)) {
			return;
		}
		if (!IsBoardOperational(receiverBoardId, tx.FrequencyDeciMHz)) {
			return;
		}
		PcMotherboard receiver = PcMotherboard.FindById(receiverBoardId);
		VfsVolume dst = SidecarWorldStore.GetOrLoadVolume(receiver.VolumeId, VfsQuotas.PcInternalBytes);
		if (!dst.CanFit("/inbox/" + tx.FileName, tx.TotalBytes)) {
			tx.ReceiverId = receiverBoardId;
			ServerTransfers.Remove(tx.TransferId);
			DispatchProgress(tx, 0f, 4, "RX failed: Insufficient space.");
			return;
		}
		tx.Accepted = true;
		tx.ReceiverId = receiverBoardId;
		DispatchProgress(tx, 1f, 0, "Transmitting...");
	}

	internal static void HandleProgressMessage(RadioTransferProgressMessage msg) {
		if (msg.State != 0 || msg.ReceiverMotherboardId != 0L) {
			ClearOffersForTransfer(msg.TransferId, msg.ReceiverMotherboardId);
		}
		UpdateClientStatus(msg.SenderMotherboardId, isSending: true, msg);
		if (msg.ReceiverMotherboardId != 0L) {
			UpdateClientStatus(msg.ReceiverMotherboardId, isSending: false, msg);
		}
	}

	private static void ClearOffersForTransfer(int transferId, long receiverBoardId) {
		if (receiverBoardId != 0L && ClientOffersByBoard.Remove(receiverBoardId)) {
			OnTransferStateChanged?.Invoke(receiverBoardId);
		}
		List<long> staleBoards = CollectMatchingOfferBoards(transferId);
		for (int i = 0; i < staleBoards.Count; i++) {
			ClientOffersByBoard.Remove(staleBoards[i]);
			OnTransferStateChanged?.Invoke(staleBoards[i]);
		}
	}

	private static List<long> CollectMatchingOfferBoards(int transferId) {
		List<long> matches = new();
		if (transferId <= 0 || ClientOffersByBoard.Count == 0) {
			return matches;
		}
		foreach (KeyValuePair<long, PendingRadioOffer> pair in ClientOffersByBoard) {
			if (pair.Value.TransferId == transferId) {
				matches.Add(pair.Key);
			}
		}
		return matches;
	}

	private static void HostStartOffer(RadioTransferOfferMessage msg) {
		if (!IsBoardOperational(msg.SenderMotherboardId, msg.FrequencyDeciMHz)
			|| HasActiveTransferForBoard(msg.SenderMotherboardId)) {
			return;
		}
		if (!TryReadSourcePayload(msg, out string fileName, out string body)) {
			DispatchLocalStatus(msg.SenderMotherboardId, msg.FileName, 0, 0, 4, "File not found.");
			return;
		}
		int totalBytes = Encoding.UTF8.GetByteCount(body);
		long[] receivers = LoudAndClearCompat.FindReachableReceivers(msg.SenderMotherboardId, msg.FrequencyDeciMHz);
		if (receivers.Length == 0) {
			DispatchLocalStatus(msg.SenderMotherboardId, fileName, 0, totalBytes, 4, "No receiver in range.");
			return;
		}

		ServerTransfer tx = CreateServerTransfer(msg, fileName, body, totalBytes);
		BroadcastOffersToReceivers(tx, msg.SenderCallsign, receivers);
		DispatchLocalStatus(tx.SenderId, tx.FileName, 0, totalBytes, 0, "Awaiting accept...", tx.TransferId);
	}

	private static bool TryReadSourcePayload(RadioTransferOfferMessage msg, out string fileName, out string body) {
		fileName = string.Empty;
		body = string.Empty;
		if (!VfsQuotas.TryResolveForVolumeId(msg.SourceVolumeId, out int authQuota)
			|| !VfsPathHelper.TryNormalise(msg.SourcePath, out string normPath, out _)) {
			return false;
		}
		fileName = VfsPathHelper.GetLeafName(normPath);
		if (string.IsNullOrEmpty(fileName)) {
			return false;
		}
		VfsVolume vol = SidecarWorldStore.GetOrLoadVolume(msg.SourceVolumeId, authQuota);
		return vol.TryReadFile(normPath, out body);
	}

	private static ServerTransfer CreateServerTransfer(RadioTransferOfferMessage msg, string fileName, string body, int totalBytes) {
		int id = _nextTransferId++;
		ServerTransfer tx = new() {
			TransferId = id,
			SenderId = msg.SenderMotherboardId,
			FrequencyDeciMHz = msg.FrequencyDeciMHz,
			FileName = fileName,
			Payload = body,
			TotalBytes = totalBytes,
			CreatedTime = Time.unscaledTime
		};
		ServerTransfers[id] = tx;
		return tx;
	}

	private static void BroadcastOffersToReceivers(ServerTransfer tx, string callsign, long[] receivers) {
		for (int i = 0; i < receivers.Length; i++) {
			RadioTransferOfferMessage offer = new() {
				TransferId = tx.TransferId,
				SenderMotherboardId = tx.SenderId,
				TargetMotherboardId = receivers[i],
				SenderCallsign = callsign,
				FrequencyDeciMHz = tx.FrequencyDeciMHz,
				FileName = tx.FileName,
				TotalBytes = tx.TotalBytes
			};
			ClientOffersByBoard[receivers[i]] = new PendingRadioOffer {
				TransferId = tx.TransferId,
				SenderMotherboardId = tx.SenderId,
				SenderCallsign = callsign,
				FileName = tx.FileName,
				TotalBytes = tx.TotalBytes,
				FrequencyDeciMHz = tx.FrequencyDeciMHz
			};
			OnTransferStateChanged?.Invoke(receivers[i]);
			if (NetworkManager.IsServer) {
				offer.SendAll(-1L);
			}
		}
	}

	private static void TickSingleTransfer(ServerTransfer tx, float now) {
		if (!IsBoardOperational(tx.SenderId, tx.FrequencyDeciMHz)) {
			ServerTransfers.Remove(tx.TransferId);
			DispatchProgress(tx, 0f, 2, "CARRIER LOST");
			return;
		}
		if (!tx.Accepted) {
			if (now - tx.CreatedTime > OfferTimeoutSeconds) {
				ServerTransfers.Remove(tx.TransferId);
				DispatchProgress(tx, 0f, 3, "Offer timed out.");
			}
			return;
		}
		if (!IsBoardOperational(tx.ReceiverId, tx.FrequencyDeciMHz)) {
			ServerTransfers.Remove(tx.TransferId);
			DispatchProgress(tx, 0f, 2, "CARRIER LOST");
			return;
		}

		float quality = LoudAndClearCompat.EvaluateTerminalLinkQuality(tx.SenderId, tx.ReceiverId, tx.FrequencyDeciMHz);
		if (quality <= 0f) {
			ServerTransfers.Remove(tx.TransferId);
			DispatchProgress(tx, 0f, 2, "CARRIER LOST");
			return;
		}

		int step = RadioTransferModel.ComputeTickBytes(quality, TickIntervalSeconds);
		tx.BytesSent = Math.Min(tx.TotalBytes, tx.BytesSent + step);
		if (tx.BytesSent >= tx.TotalBytes) {
			CompleteTransfer(tx, quality);
		} else {
			DispatchProgress(tx, quality, 0, RadioTransferModel.FormatProgress(tx.BytesSent, tx.TotalBytes, quality));
		}
	}

	private static void CompleteTransfer(ServerTransfer tx, float quality) {
		ServerTransfers.Remove(tx.TransferId);
		PcMotherboard receiver = PcMotherboard.FindById(tx.ReceiverId);
		if (receiver == null) {
			DispatchProgress(tx, 0f, 2, "CARRIER LOST");
			return;
		}
		string inboxPath = "/inbox/" + tx.FileName;
		VfsVolume dst = SidecarWorldStore.GetOrLoadVolume(receiver.VolumeId, VfsQuotas.PcInternalBytes);
		VfsResult res = dst.WriteFile(inboxPath, tx.Payload);
		if (!res.Ok) {
			DispatchProgress(tx, quality, 4, $"RX failed: {res.Error}");
			return;
		}
		BureaucracyNetwork.BroadcastVolumeChanged(receiver.VolumeId, dst.Revision);
		VfsClientCache.ReceiveVolumeInvalidated(receiver.VolumeId, dst.Revision);
		DispatchProgress(tx, quality, 1, $"Saved to C:{inboxPath}");
	}

	private static void DispatchProgress(ServerTransfer tx, float quality, byte state, string note) {
		RadioTransferProgressMessage msg = new() {
			TransferId = tx.TransferId,
			SenderMotherboardId = tx.SenderId,
			ReceiverMotherboardId = tx.ReceiverId,
			FileName = tx.FileName,
			BytesSent = tx.BytesSent,
			TotalBytes = tx.TotalBytes,
			LinkQuality = quality,
			State = state,
			StatusNote = note
		};
		HandleProgressMessage(msg);
		if (NetworkManager.IsServer) {
			msg.SendAll(-1L);
		}
	}

	private static void DispatchLocalStatus(long senderId, string fileName, int sent, int total, byte state, string note, int transferId = 0) {
		RadioTransferProgressMessage msg = new() {
			TransferId = transferId,
			SenderMotherboardId = senderId,
			ReceiverMotherboardId = 0L,
			FileName = fileName,
			BytesSent = sent,
			TotalBytes = total,
			LinkQuality = 1f,
			State = state,
			StatusNote = note
		};
		HandleProgressMessage(msg);
		if (NetworkManager.IsServer) {
			msg.SendAll(-1L);
		}
	}

	private static bool HasActiveTransferForBoard(long motherboardId) {
		foreach (ServerTransfer tx in ServerTransfers.Values) {
			if (tx.SenderId == motherboardId || tx.ReceiverId == motherboardId) {
				return true;
			}
		}
		return false;
	}

	private static bool IsBoardOperational(long motherboardId, int expectedFrequencyDeciMHz) {
		PcMotherboard board = PcMotherboard.FindById(motherboardId);
		return board != null && board.IsOperational() && board.CommsFrequencyDeciMHz == expectedFrequencyDeciMHz;
	}

	private static void UpdateClientStatus(long boardId, bool isSending, RadioTransferProgressMessage msg) {
		if (boardId == 0L) return;
		ClientStatusByBoard[boardId] = new RadioTransferStatus {
			TransferId = msg.TransferId,
			IsSending = isSending,
			FileName = msg.FileName,
			BytesSent = msg.BytesSent,
			TotalBytes = msg.TotalBytes,
			LinkQuality = msg.LinkQuality,
			IsActive = msg.State == 0,
			StatusNote = msg.StatusNote
		};
		OnTransferStateChanged?.Invoke(boardId);
	}
}
