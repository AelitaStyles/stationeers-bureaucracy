// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Linq;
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
using Bureaucracy.Core;
using Bureaucracy.Storage;
using Stationeers.ModKit;

namespace Bureaucracy.Hardware;

/// <summary>
/// Lightweight metadata saved in <c>world.xml</c> for a <see cref="PcMotherboard"/>.
/// VFS directories and file bodies are never stored here; they live in sidecar storage.
/// </summary>
[XmlInclude(typeof(PcMotherboardSaveData))]
public class PcMotherboardSaveData : DynamicThingSaveData {
	/// <summary>Stable identifier of this PC's sidecar internal VFS volume.</summary>
	[XmlElement]
	public string VolumeId { get; set; } = string.Empty;

	/// <summary>Salted SHA-256 hash of the optional 4-digit workstation PIN (empty if unset).</summary>
	[XmlElement]
	public string PinHash { get; set; } = string.Empty;

	/// <summary>Whether the workstation is currently locked behind its PIN screen.</summary>
	[XmlElement]
	public bool IsLocked { get; set; }

	/// <summary>Last active OS app key restored on reload.</summary>
	[XmlElement]
	public string LastActiveApp { get; set; } = string.Empty;

	/// <summary>Last open VFS file path restored on reload.</summary>
	[XmlElement]
	public string LastOpenPath { get; set; } = string.Empty;

	/// <summary>Tuned VHF frequency in tenths of a MHz for the soft-compat Loud &amp; Clear Chat app.</summary>
	[XmlElement]
	public int CommsFrequencyDeciMHz { get; set; } = 1465;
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
/// Endgame PC Workstation <see cref="Motherboard"/> (<c>MotherboardPC</c>) installable in both
/// desktop <see cref="Computer"/>s and portable <see cref="ItemLaptop"/>s.
/// </summary>
public sealed class PcMotherboard : Motherboard {
	private const int MaxChatLogEntries = 48;
	private static readonly HashSet<PcMotherboard> ActiveBoards = new();
	private static readonly Dictionary<long, (bool HasPin, bool IsLocked)> ClientPinCache = new();

	private readonly object _chatLock = new();
	private readonly List<PcChatEntry> _chatLog = new();
	private bool _clientHasPin;
	private volatile int _chatRevision;

	/// <summary>Stable identifier of this PC's internal 512 KB VFS volume (<c>C:</c>).</summary>
	public string VolumeId { get; private set; } = string.Empty;

	/// <summary>Salted SHA-256 hash of the workstation PIN (host-only).</summary>
	public string PinHash { get; private set; } = string.Empty;

	/// <summary>Whether a 4-digit PIN is configured on this workstation.</summary>
	public bool HasPin => NetworkManager.IsClient ? _clientHasPin : !string.IsNullOrEmpty(PinHash);

	/// <summary>Whether the workstation OS is currently locked behind its PIN.</summary>
	public bool IsPinLocked { get; private set; }

	/// <summary>Last active OS app identifier (persisted across save/load).</summary>
	public string LastActiveApp { get; set; } = string.Empty;

	/// <summary>Last open VFS file path (persisted across save/load).</summary>
	public string LastOpenPath { get; set; } = string.Empty;

	/// <summary>Tuned VHF frequency in tenths of a MHz for the Chat app.</summary>
	public int CommsFrequencyDeciMHz { get; private set; } = 1465;

	/// <summary>Monotonic revision incremented on every received VHF chat message.</summary>
	public int ChatRevision => _chatRevision;

	/// <summary>Raised when this workstation's PIN or lock state changes.</summary>
	public event Action OnPinStateChanged;

	/// <summary>Raised when a PIN unlock or clear request is rejected by the host.</summary>
	public event Action<string> OnPinActionRejected;

	/// <summary>Raised when any <see cref="PcMotherboard"/> is destroyed so networking services can clean up.</summary>
	public static event Action<long> OnBoardDestroyed;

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

	/// <summary>Returns a snapshot of all active PC motherboards in the loaded world.</summary>
	public static List<PcMotherboard> SnapshotActive() =>
		ActiveBoards.Where(ThingLifetime.IsAlive).ToList();

	/// <summary>Finds an active <see cref="PcMotherboard"/> by <see cref="Thing.ReferenceId"/>.</summary>
	public static PcMotherboard FindById(long motherboardId) {
		foreach (PcMotherboard board in ActiveBoards) {
			if (ThingLifetime.IsAlive(board) && board.ReferenceId == motherboardId) {
				return board;
			}
		}
		return null;
	}

	/// <summary>Records client-side PIN metadata received in the join prefix or broadcast.</summary>
	public static void RecordClientPinState(long motherboardId, bool hasPin, bool isLocked) {
		if (motherboardId != 0L) {
			ClientPinCache[motherboardId] = (hasPin, isLocked);
		}
	}

	/// <summary>Clears static tracking caches on <c>WorldManager.ClearWorld</c>.</summary>
	public static void ClearSessionState() {
		ActiveBoards.Clear();
		ClientPinCache.Clear();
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

	/// <summary>Applies a host-authoritative PIN action (1=Set, 2=Clear, 3=Lock, 4=Unlock) and returns <c>true</c> if accepted.</summary>
	public bool ApplyHostPinAction(byte actionKind, string pinText) {
		if (!TryMutatePinState(actionKind, pinText)) {
			return false;
		}
		OnPinStateChanged?.Invoke();
		return true;
	}

	private bool TryMutatePinState(byte actionKind, string pinText) {
		if (actionKind == 1 && PinLockHelper.IsValidPin(pinText)) {
			PinHash = PinLockHelper.HashPin(VolumeId, pinText);
			IsPinLocked = false;
			return true;
		}
		if (actionKind == 2 && (string.IsNullOrEmpty(PinHash) || PinLockHelper.VerifyPin(VolumeId, pinText, PinHash))) {
			PinHash = string.Empty;
			IsPinLocked = false;
			return true;
		}
		if (actionKind == 3 && !string.IsNullOrEmpty(PinHash)) {
			IsPinLocked = true;
			return true;
		}
		if (actionKind == 4 && PinLockHelper.VerifyPin(VolumeId, pinText, PinHash)) {
			IsPinLocked = false;
			return true;
		}
		return false;
	}

	/// <summary>Applies client-side PIN status broadcast from the server.</summary>
	public void ApplyClientPinState(bool hasPin, bool isLocked) {
		_clientHasPin = hasPin;
		IsPinLocked = isLocked;
		OnPinStateChanged?.Invoke();
	}

	/// <summary>Notifies UI listeners that a PIN unlock or clear request was rejected.</summary>
	public void NotifyClientPinRejected(string reason) =>
		OnPinActionRejected?.Invoke(string.IsNullOrEmpty(reason) ? "Incorrect PIN." : reason);

	/// <inheritdoc />
	public override void Awake() {
		base.Awake();
		EnsureVolumeId();
		if (GameManager.GameState != GameState.None) {
			ActiveBoards.Add(this);
			ApplyCachedClientPinState();
			SyncCommsRegistration();
		}
	}

	/// <inheritdoc />
	public override void Start() {
		base.Start();
		if (GameManager.GameState != GameState.None) {
			ApplyCachedClientPinState();
			SyncCommsRegistration();
		}
	}

	/// <inheritdoc />
	public override void OnDestroy() {
		ActiveBoards.Remove(this);
		OnBoardDestroyed?.Invoke(ReferenceId);
		LoudAndClearCompat.UnregisterTerminal(ReferenceId);
		base.OnDestroy();
	}

	/// <inheritdoc />
	public override void SerializeOnJoin(RocketBinaryWriter writer) {
		base.SerializeOnJoin(writer);
		EnsureVolumeId();
		writer.WriteString(VolumeId);
		writer.WriteBoolean(HasPin);
		writer.WriteBoolean(IsPinLocked);
		writer.WriteString(LastActiveApp ?? string.Empty);
		writer.WriteString(LastOpenPath ?? string.Empty);
		writer.WriteInt32(CommsFrequencyDeciMHz);
	}

	/// <inheritdoc />
	public override void DeserializeOnJoin(RocketBinaryReader reader) {
		base.DeserializeOnJoin(reader);
		VolumeId = reader.ReadString() ?? string.Empty;
		EnsureVolumeId();
		_clientHasPin = reader.ReadBoolean();
		IsPinLocked = reader.ReadBoolean();
		LastActiveApp = reader.ReadString() ?? string.Empty;
		LastOpenPath = reader.ReadString() ?? string.Empty;
		CommsFrequencyDeciMHz = ClampCommsFrequency(reader.ReadInt32());
		SyncCommsRegistration();
	}

	/// <inheritdoc />
	public override ThingSaveData SerializeSave() {
		ThingSaveData data = new PcMotherboardSaveData();
		InitialiseSaveData(ref data);
		return data;
	}

	/// <inheritdoc />
	public override void InitialiseSaveData(ref ThingSaveData savedData) {
		base.InitialiseSaveData(ref savedData);
		EnsureVolumeId();
		if (savedData is PcMotherboardSaveData pcData) {
			pcData.VolumeId = VolumeId;
			pcData.PinHash = PinHash;
			pcData.IsLocked = IsPinLocked;
			pcData.LastActiveApp = LastActiveApp ?? string.Empty;
			pcData.LastOpenPath = LastOpenPath ?? string.Empty;
			pcData.CommsFrequencyDeciMHz = CommsFrequencyDeciMHz;
		}
	}

	/// <inheritdoc />
	public override void DeserializeSave(ThingSaveData savedData) {
		base.DeserializeSave(savedData);
		if (savedData is PcMotherboardSaveData pcData) {
			VolumeId = pcData.VolumeId ?? string.Empty;
			PinHash = pcData.PinHash ?? string.Empty;
			IsPinLocked = pcData.IsLocked && !string.IsNullOrEmpty(PinHash);
			LastActiveApp = pcData.LastActiveApp ?? string.Empty;
			LastOpenPath = pcData.LastOpenPath ?? string.Empty;
			CommsFrequencyDeciMHz = pcData.CommsFrequencyDeciMHz > 0 ? ClampCommsFrequency(pcData.CommsFrequencyDeciMHz) : 1465;
		}
		EnsureVolumeId();
		SyncCommsRegistration();
	}

	private void ApplyCachedClientPinState() {
		if (ReferenceId != 0L && ClientPinCache.TryGetValue(ReferenceId, out var cached)) {
			_clientHasPin = cached.HasPin;
			IsPinLocked = cached.IsLocked;
		}
	}

	private void SyncCommsRegistration() {
		if (GameManager.GameState != GameState.None && ReferenceId != 0L) {
			LoudAndClearCompat.RegisterTerminal(this, CommsFrequencyDeciMHz, HandleVhfDelivery);
		}
	}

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

/// <summary>Slot and cable-network hardware discovery helpers for <see cref="PcMotherboard"/>.</summary>
internal static class PcMotherboardHardwareHelper {
	/// <summary>Finds an inserted <see cref="DataDisk"/> in the host Computer or Laptop.</summary>
	public static DataDisk GetInsertedDataDisk(IComputer parentComputer) {
		if (parentComputer is Computer computer) {
			return FindSlotItem<DataDisk>(computer.Slots);
		}
		return parentComputer is Thing thing ? FindSlotItem<DataDisk>(thing.Slots) : null;
	}

	/// <summary>Collects all reachable <see cref="ICircuitHolder"/> targets on the host Computer and its data network.</summary>
	public static List<ICircuitHolder> CollectReachableCircuitHolders(IComputer parentComputer) {
		List<ICircuitHolder> result = new();
		HashSet<ICircuitHolder> seen = new();
		CollectLocalHolders(parentComputer, result, seen);
		CollectNetworkHolders(parentComputer, result, seen);
		return result;
	}

	private static void CollectLocalHolders(IComputer parentComputer, List<ICircuitHolder> result, HashSet<ICircuitHolder> seen) {
		if (parentComputer is ICircuitHolder direct && seen.Add(direct)) {
			result.Add(direct);
		}
		if (parentComputer is not Thing hostThing || hostThing.Slots == null) {
			return;
		}
		for (int i = 0; i < hostThing.Slots.Count; i++) {
			if (hostThing.Slots[i]?.Get() is ICircuitHolder holder && seen.Add(holder)) {
				result.Add(holder);
			}
		}
	}

	private static void CollectNetworkHolders(IComputer parentComputer, List<ICircuitHolder> result, HashSet<ICircuitHolder> seen) {
		CableNetwork net = (parentComputer as Computer)?.DataCableNetwork;
		if (net?.DeviceList == null) {
			return;
		}
		for (int i = 0; i < net.DeviceList.Count; i++) {
			if (net.DeviceList[i] is ICircuitHolder holder && seen.Add(holder)) {
				result.Add(holder);
			}
		}
	}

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
