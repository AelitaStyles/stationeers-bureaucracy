// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Xml.Serialization;
using Assets.Scripts.Networking;
using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Items;

namespace Bureaucracy.Hardware;

/// <summary>
/// Lightweight metadata saved in <c>world.xml</c> for a <see cref="NotebookCartridge"/>.
/// Note contents live in sidecar storage (<c>64 KB</c> quota), never in <c>world.xml</c>.
/// </summary>
[XmlInclude(typeof(NotebookCartridgeSaveData))]
public class NotebookCartridgeSaveData : DynamicThingSaveData {
	/// <summary>Stable identifier of this cartridge's sidecar note volume.</summary>
	[XmlElement]
	public string VolumeId { get; set; } = string.Empty;

	/// <summary>Last open note path on this cartridge.</summary>
	[XmlElement]
	public string LastNotePath { get; set; } = string.Empty;
}

/// <summary>
/// Handheld Tablet Notebook Cartridge (<c>CartridgeNotebook</c>) storing a multi-note
/// Markdown and checklist binder in sidecar VFS storage.
/// </summary>
public sealed class NotebookCartridge : Cartridge {
	/// <summary>Stable identifier of this cartridge's sidecar volume (<c>64 KB</c> quota).</summary>
	public string VolumeId { get; private set; } = string.Empty;

	/// <summary>Last open note path restored when re-equipping the tablet.</summary>
	public string LastNotePath { get; set; } = string.Empty;

	/// <inheritdoc />
	public override void Awake() {
		base.Awake();
		EnsureVolumeId();
	}

	/// <inheritdoc />
	public override void SerializeOnJoin(RocketBinaryWriter writer) {
		base.SerializeOnJoin(writer);
		EnsureVolumeId();
		writer.WriteString(VolumeId);
		writer.WriteString(LastNotePath ?? string.Empty);
	}

	/// <inheritdoc />
	public override void DeserializeOnJoin(RocketBinaryReader reader) {
		base.DeserializeOnJoin(reader);
		VolumeId = reader.ReadString() ?? string.Empty;
		EnsureVolumeId();
		LastNotePath = reader.ReadString() ?? string.Empty;
	}

	/// <inheritdoc />
	public override ThingSaveData SerializeSave() {
		ThingSaveData data = new NotebookCartridgeSaveData();
		InitialiseSaveData(ref data);
		return data;
	}

	/// <inheritdoc />
	public override void InitialiseSaveData(ref ThingSaveData savedData) {
		base.InitialiseSaveData(ref savedData);
		EnsureVolumeId();
		if (savedData is NotebookCartridgeSaveData nbData) {
			nbData.VolumeId = VolumeId;
			nbData.LastNotePath = LastNotePath ?? string.Empty;
		}
	}

	/// <inheritdoc />
	public override void DeserializeSave(ThingSaveData saveData) {
		base.DeserializeSave(saveData);
		if (saveData is NotebookCartridgeSaveData nbData) {
			VolumeId = nbData.VolumeId ?? string.Empty;
			LastNotePath = nbData.LastNotePath ?? string.Empty;
		}
		EnsureVolumeId();
	}

	private void EnsureVolumeId() {
		if (string.IsNullOrWhiteSpace(VolumeId)) {
			VolumeId = "nb_" + Guid.NewGuid().ToString("N").Substring(0, 10);
		}
	}
}

/// <summary>
/// Handheld Tablet Calculator Cartridge (<c>CartridgeCalculator</c>) turning any Tablet
/// into a Standard and Scientific pocket calculator.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Minor Code Smell", "S2094", Justification = "Marker Cartridge subclass required for Unity prefab component swap and DiegeticEmbedApi registration.")]
public sealed class CalculatorCartridge : Cartridge {
}
