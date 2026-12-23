// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts.Networking;
using LaunchPadBooster.Networking;

namespace Bureaucracy.Networking;

/// <summary>Initiates or broadcasts a VHF packet-radio file transfer offer.</summary>
internal sealed class RadioTransferOfferMessage : INetworkMessage {
	public int TransferId;
	public long SenderMotherboardId;
	public long TargetMotherboardId;
	public string SenderCallsign = string.Empty;
	public int FrequencyDeciMHz;
	public string SourceVolumeId = string.Empty;
	public string SourcePath = string.Empty;
	public string FileName = string.Empty;
	public int TotalBytes;

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteInt32(TransferId);
		writer.WriteInt64(SenderMotherboardId);
		writer.WriteInt64(TargetMotherboardId);
		writer.WriteString(SenderCallsign ?? string.Empty);
		writer.WriteInt32(FrequencyDeciMHz);
		writer.WriteString(SourceVolumeId ?? string.Empty);
		writer.WriteString(SourcePath ?? string.Empty);
		writer.WriteString(FileName ?? string.Empty);
		writer.WriteInt32(TotalBytes);
	}

	public void Deserialize(RocketBinaryReader reader) {
		TransferId = reader.ReadInt32();
		SenderMotherboardId = reader.ReadInt64();
		TargetMotherboardId = reader.ReadInt64();
		SenderCallsign = reader.ReadString() ?? string.Empty;
		FrequencyDeciMHz = reader.ReadInt32();
		SourceVolumeId = reader.ReadString() ?? string.Empty;
		SourcePath = reader.ReadString() ?? string.Empty;
		FileName = reader.ReadString() ?? string.Empty;
		TotalBytes = reader.ReadInt32();
	}

	public void Process(long clientId) {
		RadioFileTransferService.HandleOfferMessage(this);
	}
}

/// <summary>Accepts, declines, or cancels a VHF packet-radio file transfer.</summary>
internal sealed class RadioTransferActionMessage : INetworkMessage {
	public int TransferId;
	public long MotherboardId;
	public byte ActionKind; // 1 = Accept, 2 = Decline, 3 = Cancel

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteInt32(TransferId);
		writer.WriteInt64(MotherboardId);
		writer.WriteByte(ActionKind);
	}

	public void Deserialize(RocketBinaryReader reader) {
		TransferId = reader.ReadInt32();
		MotherboardId = reader.ReadInt64();
		ActionKind = reader.ReadByte();
	}

	public void Process(long clientId) {
		RadioFileTransferService.HandleActionMessage(this);
	}
}

/// <summary>Server-to-clients progress/completion/abort update for an active radio file transfer.</summary>
internal sealed class RadioTransferProgressMessage : INetworkMessage {
	public int TransferId;
	public long SenderMotherboardId;
	public long ReceiverMotherboardId;
	public string FileName = string.Empty;
	public int BytesSent;
	public int TotalBytes;
	public float LinkQuality;
	public byte State; // 0 = Active, 1 = Completed, 2 = CarrierLost, 3 = Cancelled, 4 = Failed
	public string StatusNote = string.Empty;

	public void Serialize(RocketBinaryWriter writer) {
		writer.WriteInt32(TransferId);
		writer.WriteInt64(SenderMotherboardId);
		writer.WriteInt64(ReceiverMotherboardId);
		writer.WriteString(FileName ?? string.Empty);
		writer.WriteInt32(BytesSent);
		writer.WriteInt32(TotalBytes);
		writer.WriteSingle(LinkQuality);
		writer.WriteByte(State);
		writer.WriteString(StatusNote ?? string.Empty);
	}

	public void Deserialize(RocketBinaryReader reader) {
		TransferId = reader.ReadInt32();
		SenderMotherboardId = reader.ReadInt64();
		ReceiverMotherboardId = reader.ReadInt64();
		FileName = reader.ReadString() ?? string.Empty;
		BytesSent = reader.ReadInt32();
		TotalBytes = reader.ReadInt32();
		LinkQuality = reader.ReadSingle();
		State = reader.ReadByte();
		StatusNote = reader.ReadString() ?? string.Empty;
	}

	public void Process(long clientId) {
		RadioFileTransferService.HandleProgressMessage(this);
	}
}
