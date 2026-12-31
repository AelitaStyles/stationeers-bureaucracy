// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Xml.Serialization;
using Assets.Scripts;
using Assets.Scripts.GridSystem;
using Assets.Scripts.Networking;
using Assets.Scripts.Networks;
using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Electrical;
using Assets.Scripts.Objects.Items;
using Assets.Scripts.Objects.Pipes;
using Bureaucracy.Compat;
using Stationeers.ModKit;

namespace Bureaucracy.Hardware;

/// <summary>
/// Lightweight metadata saved in <c>world.xml</c> for a <see cref="PcMotherboard"/>.
/// VFS directories and file bodies live in sidecar storage, never here.
/// </summary>
[XmlInclude(typeof(PcMotherboardSaveData))]
public class PcMotherboardSaveData : MotherboardSaveData {
	/// <summary>Stable identifier of this PC's sidecar internal VFS volume.</summary>
	[XmlElement]
	public string VolumeId { get; set; } = string.Empty;

	/// <summary>Last active OS app key restored on reload.</summary>
	[XmlElement]
	public string LastActiveApp { get; set; } = string.Empty;

	/// <summary>Last open VFS file path restored on reload.</summary>
	[XmlElement]
	public string LastOpenPath { get; set; } = string.Empty;

	/// <summary>Tuned VHF frequency in tenths of a MHz for the optional Loud &amp; Clear Chat app.</summary>
	[XmlElement]
	public int CommsFrequencyDeciMHz { get; set; } = 1465;

	/// <summary>Serialised VT10 terminal state payload persisted when VT10 is installed.</summary>
	[XmlElement]
	public string Vt10Payload { get; set; } = string.Empty;

	/// <summary>Serialised Cozy Living Radio state payload persisted on Modified PC Motherboards.</summary>
	[XmlElement]
	public string RadioPayload { get; set; } = string.Empty;

	/// <summary>Serialised Cozy Living TV state payload persisted on Modified PC Motherboards.</summary>
	[XmlElement]
	public string TvPayload { get; set; } = string.Empty;
}

/// <summary>Single VHF text entry buffered on a <see cref="PcMotherboard"/>.</summary>
public readonly struct PcChatEntry {
	/// <summary>Sender callsign.</summary>
	public string Callsign { get; }
	/// <summary>Frequency in tenths of a MHz.</summary>
	public int FrequencyDeciMHz { get; }
	/// <summary>Degraded message text.</summary>
	public string Body { get; }
	/// <summary>Signal quality (<c>0..1</c>).</summary>
	public float SignalQuality { get; }

	/// <summary>Creates a chat log entry.</summary>
	public PcChatEntry(string callsign, int frequencyDeciMHz, string body, float signalQuality) {
		Callsign = callsign ?? "UNK";
		FrequencyDeciMHz = frequencyDeciMHz;
		Body = body ?? string.Empty;
		SignalQuality = signalQuality;
	}
}

/// <summary>
/// Tier 2 workstation <see cref="Motherboard"/> (<c>MotherboardPC</c>) installable in both
/// desktop <see cref="Computer"/>s and portable <see cref="Laptop"/>s.
/// </summary>
public sealed class PcMotherboard : Motherboard {
	private const int MaxChatLogEntries = 48;
	private static readonly HashSet<PcMotherboard> ActiveBoards = new();

	private readonly object _chatLock = new();
	private readonly List<PcChatEntry> _chatLog = new();
	private volatile int _chatRevision;
	private long _vt10HostId;
	private string _pendingVt10Payload = string.Empty;
	private readonly PcCozyMediaState _cozyMedia = new();

	/// <summary>Stable identifier of this PC's internal 512 KB VFS volume (<c>C:</c>).</summary>
	public string VolumeId { get; private set; } = string.Empty;

	/// <summary>Last active OS app identifier (persisted across save/load).</summary>
	public string LastActiveApp { get; set; } = string.Empty;

	/// <summary>Last open VFS file path (persisted across save/load).</summary>
	public string LastOpenPath { get; set; } = string.Empty;

	/// <summary>Tuned VHF frequency in tenths of a MHz for the Chat app.</summary>
	public int CommsFrequencyDeciMHz { get; private set; } = 1465;

	/// <summary>Monotonic revision incremented on every received VHF chat message.</summary>
	public int ChatRevision => _chatRevision;

	/// <summary>Returns a thread-safe snapshot of buffered VHF chat messages.</summary>
	public List<PcChatEntry> SnapshotChatLog() {
		lock (_chatLock) {
			return new List<PcChatEntry>(_chatLog);
		}
	}

	/// <summary>Returns <c>true</c> while this motherboard's host Computer or Laptop is alive, switched on, and powered.</summary>
	public bool IsOperational() {
		if (!ThingLifetime.IsAlive(this) || ParentComputer == null) {
			return false;
		}
		Thing host = ParentComputer.AsThing();
		return ThingLifetime.IsAlive(host) && host.OnOff && host.Powered;
	}

	/// <inheritdoc />
	public override bool IsOperable => true;

	/// <inheritdoc />
	public override bool IsError => false;

	/// <summary>Finds an active <see cref="PcMotherboard"/> by <see cref="Thing.ReferenceId"/>.</summary>
	public static PcMotherboard FindById(long motherboardId) {
		foreach (PcMotherboard board in ActiveBoards) {
			if (ThingLifetime.IsAlive(board) && board.ReferenceId == motherboardId) {
				return board;
			}
		}
		return null;
	}

	/// <summary>Clears static tracking caches on <c>WorldManager.ClearWorld</c>.</summary>
	public static void ClearSessionState() {
		foreach (PcMotherboard board in ActiveBoards) {
			board?.UnregisterVt10Host(board.ParentComputer);
			board?._cozyMedia.Unregister();
		}
		ActiveBoards.Clear();
	}

	/// <summary>Whether this board is a contraband-flashed <c>MotherboardPCModded</c> variant.</summary>
	public bool IsModded => string.Equals(PrefabName, Prefabs.PcMotherboardRegistrar.ModdedPrefabName, StringComparison.OrdinalIgnoreCase);

	/// <summary>Whether this motherboard is mounted in a desktop <see cref="Computer"/> capable of hosting VT10 over a data cable network.</summary>
	public bool SupportsVt10 => ParentComputer is Computer;

	/// <summary>Whether this motherboard is a modded variant mounted in a desktop <see cref="Computer"/> capable of Cozy Living orbital Radio/TV.</summary>
	public bool SupportsCozyMedia => IsModded && ParentComputer is Computer;

	/// <summary>
	/// Ensures a Cozy Living external media host is registered for this modded desktop motherboard
	/// and returns its opaque handle, or <c>null</c> when unavailable or on unsupported hardware.
	/// </summary>
	public object EnsureCozyMediaHostHandle(out long hostReferenceId) =>
		_cozyMedia.EnsureHostHandle(this, out hostReferenceId);

	/// <summary>
	/// Ensures an external VT10 host is registered for this board's host desktop <see cref="Computer"/>
	/// and returns its opaque handle, or <c>null</c> when VT10 is unavailable or not mounted in a Computer.
	/// </summary>
	public object EnsureVt10HostHandle(out long hostReferenceId) {
		SyncVt10Registration();
		hostReferenceId = _vt10HostId;
		return hostReferenceId != 0L ? Vt10Compat.TryGetExternalHost(hostReferenceId) : null;
	}

	/// <summary>Resolves the currently inserted <see cref="DataDisk"/> in the host Computer or Laptop, if any.</summary>
	public DataDisk GetInsertedDataDisk() => PcMotherboardHardwareHelper.GetInsertedDataDisk(ParentComputer);

	/// <summary>Collects all reachable <see cref="ICircuitHolder"/> targets in the host Computer/Laptop and its cable data network.</summary>
	public List<ICircuitHolder> CollectReachableCircuitHolders() =>
		PcMotherboardHardwareHelper.CollectReachableCircuitHolders(ParentComputer);

	/// <summary>Applies a tuned VHF frequency locally and notifies Loud &amp; Clear if present.</summary>
	public void ApplyCommsFrequency(int deciMHz) {
		CommsFrequencyDeciMHz = ClampCommsFrequency(deciMHz);
		LoudAndClearCompat.SetTerminalFrequency(ReferenceId, CommsFrequencyDeciMHz);
	}

	public override void Awake() {
		base.Awake();
		EnsureVolumeId();
		if (GameManager.GameState != GameState.None) {
			ActiveBoards.Add(this);
			SyncCommsRegistration();
		}
	}

	public override void Start() {
		base.Start();
		if (GameManager.GameState != GameState.None) {
			SyncCommsRegistration();
			SyncVt10Registration();
			_cozyMedia.Sync(this);
		}
	}

	public override void OnFinishedLoad() {
		base.OnFinishedLoad();
		SyncVt10Registration();
		_cozyMedia.Sync(this);
	}

	public override void OnInsertedToComputer(IComputer computer) {
		base.OnInsertedToComputer(computer);
		SyncVt10Registration();
		_cozyMedia.Sync(this);
	}

	public override void OnRemovedFromComputer(IComputer computer) {
		if (_vt10HostId != 0L) {
			object handle = Vt10Compat.TryGetExternalHost(_vt10HostId);
			if (handle != null) {
				_pendingVt10Payload = Vt10Compat.ExportSnapshot(handle);
			}
		}
		UnregisterVt10Host(computer);
		_cozyMedia.CaptureAndUnregister();
		base.OnRemovedFromComputer(computer);
	}

	public override void OnDestroy() {
		ActiveBoards.Remove(this);
		LoudAndClearCompat.UnregisterTerminal(ReferenceId);
		UnregisterVt10Host(ParentComputer);
		_cozyMedia.Unregister();
		base.OnDestroy();
	}

	public override void SerializeOnJoin(RocketBinaryWriter writer) {
		base.SerializeOnJoin(writer);
		EnsureVolumeId();
		writer.WriteString(VolumeId);
		writer.WriteString(LastActiveApp ?? string.Empty);
		writer.WriteString(LastOpenPath ?? string.Empty);
		writer.WriteInt32(CommsFrequencyDeciMHz);
		_cozyMedia.WriteJoinData(writer);
	}

	public override void DeserializeOnJoin(RocketBinaryReader reader) {
		base.DeserializeOnJoin(reader);
		VolumeId = reader.ReadString() ?? string.Empty;
		EnsureVolumeId();
		LastActiveApp = reader.ReadString() ?? string.Empty;
		LastOpenPath = reader.ReadString() ?? string.Empty;
		CommsFrequencyDeciMHz = ClampCommsFrequency(reader.ReadInt32());
		_cozyMedia.ReadJoinData(reader);
		SyncCommsRegistration();
		SyncVt10Registration();
		_cozyMedia.Sync(this);
	}

	public override ThingSaveData SerializeSave() {
		ThingSaveData data = new PcMotherboardSaveData();
		InitialiseSaveData(ref data);
		return data;
	}

	public override void InitialiseSaveData(ref ThingSaveData savedData) {
		base.InitialiseSaveData(ref savedData);
		EnsureVolumeId();
		if (savedData is PcMotherboardSaveData pcData) {
			pcData.VolumeId = VolumeId;
			pcData.LastActiveApp = LastActiveApp ?? string.Empty;
			pcData.LastOpenPath = LastOpenPath ?? string.Empty;
			pcData.CommsFrequencyDeciMHz = CommsFrequencyDeciMHz;
			object vt10Handle = _vt10HostId != 0L ? Vt10Compat.TryGetExternalHost(_vt10HostId) : null;
			pcData.Vt10Payload = vt10Handle != null ? Vt10Compat.ExportSnapshot(vt10Handle) : (_pendingVt10Payload ?? string.Empty);
			_cozyMedia.WriteSaveData(pcData);
		}
	}

	public override void DeserializeSave(ThingSaveData savedData) {
		base.DeserializeSave(savedData);
		if (savedData is PcMotherboardSaveData pcData) {
			VolumeId = pcData.VolumeId ?? string.Empty;
			LastActiveApp = pcData.LastActiveApp ?? string.Empty;
			LastOpenPath = pcData.LastOpenPath ?? string.Empty;
			CommsFrequencyDeciMHz = pcData.CommsFrequencyDeciMHz > 0 ? ClampCommsFrequency(pcData.CommsFrequencyDeciMHz) : 1465;
			_pendingVt10Payload = pcData.Vt10Payload ?? string.Empty;
			_cozyMedia.ReadSaveData(pcData);
		}
		EnsureVolumeId();
		SyncCommsRegistration();
		SyncVt10Registration();
		_cozyMedia.Sync(this);
	}

	private void SyncCommsRegistration() {
		if (GameManager.GameState != GameState.None && ReferenceId != 0L) {
			LoudAndClearCompat.RegisterTerminal(this, CommsFrequencyDeciMHz, HandleVhfDelivery);
		}
	}

	private void SyncVt10Registration() {
		if (GameManager.GameState == GameState.None) {
			return;
		}
		long hostRefId = ResolveVt10HostReferenceId(ParentComputer);
		if (_vt10HostId != 0L && _vt10HostId != hostRefId) {
			Vt10Compat.UnregisterExternalHost(_vt10HostId);
			_vt10HostId = 0L;
		}
		if (hostRefId == 0L || !Vt10Compat.IsAvailable) {
			return;
		}
		object handle = _vt10HostId == hostRefId ? Vt10Compat.TryGetExternalHost(hostRefId) : null;
		if (handle == null) {
			handle = Vt10Compat.RegisterExternalHost(hostRefId);
			if (handle != null) {
				_vt10HostId = hostRefId;
			}
		}
		if (handle != null && !string.IsNullOrEmpty(_pendingVt10Payload)) {
			Vt10Compat.ImportSnapshot(handle, _pendingVt10Payload);
			_pendingVt10Payload = string.Empty;
		}
	}

	private void UnregisterVt10Host(IComputer computer) {
		long trackedId = _vt10HostId;
		_vt10HostId = 0L;
		if (trackedId != 0L) {
			Vt10Compat.UnregisterExternalHost(trackedId);
		}
		long hostRefId = ResolveVt10HostReferenceId(computer);
		if (hostRefId != 0L && hostRefId != trackedId) {
			Vt10Compat.UnregisterExternalHost(hostRefId);
		}
	}

	private static long ResolveVt10HostReferenceId(IComputer computer) =>
		computer is Computer comp ? comp.ReferenceId : 0L;

	private void EnsureVolumeId() {
		if (string.IsNullOrWhiteSpace(VolumeId)) {
			VolumeId = "pc_" + Guid.NewGuid().ToString("N").Substring(0, 10);
		}
	}

	private static int ClampCommsFrequency(int deciMHz) => Math.Max(1300, Math.Min(1740, deciMHz));

	private void HandleVhfDelivery(string callsign, int freqDeciMHz, string body, float quality) {
		lock (_chatLock) {
			_chatLog.Add(new PcChatEntry(callsign, freqDeciMHz, body, quality));
			if (_chatLog.Count > MaxChatLogEntries) {
				_chatLog.RemoveAt(0);
			}
			_chatRevision++;
		}
	}
}

internal static class PcMotherboardHardwareHelper {
	public static DataDisk GetInsertedDataDisk(IComputer parentComputer) {
		if (parentComputer is Computer computer) {
			return FindSlotItem<DataDisk>(computer.Slots);
		}
		return parentComputer is Thing thing ? FindSlotItem<DataDisk>(thing.Slots) : null;
	}

	public static List<ICircuitHolder> CollectReachableCircuitHolders(IComputer parentComputer) =>
		CircuitHolderHelper.CollectReachableHolders(parentComputer);

	private static T FindSlotItem<T>(List<Slot> slots) where T : Thing {
		if (slots == null) return null;
		for (int i = 0; i < slots.Count; i++) {
			if (slots[i]?.Get() is T match && ThingLifetime.IsAlive(match)) {
				return match;
			}
		}
		return null;
	}
}

/// <summary>Manages Cozy Living external media host registration and save/join snapshots for a <see cref="PcMotherboard"/>.</summary>
internal sealed class PcCozyMediaState {
	private long _hostId;
	private string _pendingRadio = string.Empty;
	private string _pendingTv = string.Empty;

	public object EnsureHostHandle(PcMotherboard board, out long hostRefId) {
		Sync(board);
		hostRefId = _hostId;
		return hostRefId != 0L ? CozyLivingCompat.TryGetExternalHost(hostRefId) : null;
	}

	public void Sync(PcMotherboard board) {
		if (GameManager.GameState == GameState.None || board == null) return;
		if (!board.SupportsCozyMedia || board.ReferenceId == 0L || !CozyLivingCompat.IsAvailable) {
			CaptureAndUnregister();
			return;
		}
		Computer comp = board.ParentComputer as Computer;
		if (_hostId != 0L && _hostId != board.ReferenceId) {
			CozyLivingCompat.UnregisterExternalHost(_hostId);
			_hostId = 0L;
		}
		object handle = CozyLivingCompat.RegisterExternalHost(board.ReferenceId, comp);
		if (handle == null) return;
		_hostId = board.ReferenceId;
		if (!string.IsNullOrEmpty(_pendingRadio)) {
			CozyLivingCompat.ImportRadioSnapshot(handle, _pendingRadio);
			_pendingRadio = string.Empty;
		}
		if (!string.IsNullOrEmpty(_pendingTv)) {
			CozyLivingCompat.ImportTvSnapshot(handle, _pendingTv);
			_pendingTv = string.Empty;
		}
	}

	public void CaptureAndUnregister() {
		if (_hostId != 0L) {
			object handle = CozyLivingCompat.TryGetExternalHost(_hostId);
			if (handle != null) {
				_pendingRadio = CozyLivingCompat.ExportRadioSnapshot(handle);
				_pendingTv = CozyLivingCompat.ExportTvSnapshot(handle);
			}
		}
		Unregister();
	}

	public void Unregister() {
		long tracked = _hostId;
		_hostId = 0L;
		if (tracked != 0L) {
			CozyLivingCompat.UnregisterExternalHost(tracked);
		}
	}

	public void WriteSaveData(PcMotherboardSaveData data) {
		object handle = _hostId != 0L ? CozyLivingCompat.TryGetExternalHost(_hostId) : null;
		data.RadioPayload = handle != null ? CozyLivingCompat.ExportRadioSnapshot(handle) : (_pendingRadio ?? string.Empty);
		data.TvPayload = handle != null ? CozyLivingCompat.ExportTvSnapshot(handle) : (_pendingTv ?? string.Empty);
	}

	public void ReadSaveData(PcMotherboardSaveData data) {
		_pendingRadio = data.RadioPayload ?? string.Empty;
		_pendingTv = data.TvPayload ?? string.Empty;
	}

	public void WriteJoinData(RocketBinaryWriter writer) {
		object handle = _hostId != 0L ? CozyLivingCompat.TryGetExternalHost(_hostId) : null;
		writer.WriteString(handle != null ? CozyLivingCompat.ExportRadioSnapshot(handle) : (_pendingRadio ?? string.Empty));
		writer.WriteString(handle != null ? CozyLivingCompat.ExportTvSnapshot(handle) : (_pendingTv ?? string.Empty));
	}

	public void ReadJoinData(RocketBinaryReader reader) {
		_pendingRadio = reader.ReadString() ?? string.Empty;
		_pendingTv = reader.ReadString() ?? string.Empty;
	}
}
