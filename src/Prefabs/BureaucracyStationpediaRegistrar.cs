// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System.Text;
using Stationeers.PrefabKit;

namespace Bureaucracy.Prefabs;

/// <summary>
/// Registers the Recatek rOS Stationpedia guide via <see cref="PrefabStationpedia"/>.
/// </summary>
internal static class BureaucracyStationpediaRegistrar {
	public const string GuidePageKey = "BureaucracyGuidePage";

	public static void Register() {
		PrefabStationpedia.RegisterGuide(
			GuidePageKey,
			"Recatek Workstations",
			BuildGuideText,
			importantPage: true,
			sortPriority: 10
		);
	}

	public static void Shutdown() => PrefabStationpedia.Reset();

	private static string BuildGuideText() {
		StringBuilder sb = new();
		sb.Append("Recatek built the ")
			.Append(ThingLink(PcMotherboardRegistrar.PrefabName, PcMotherboardRegistrar.DisplayName))
			.AppendLine(" and rOS to fill a gap in the multipurpose computer market. Both became common across Stationeers Program outposts, drawing unwanted ODA scrutiny after inspectors found crews modifying the boards to pick up unsanctioned radio broadcasts.");
		sb.AppendLine();
		AppendHardwareSection(sb);
		sb.AppendLine();
		AppendDataDisksSection(sb);
		sb.AppendLine();
		AppendApplicationsSection(sb);
		return sb.ToString().TrimEnd();
	}

	private static void AppendHardwareSection(StringBuilder sb) {
		sb.AppendLine("<b>Hardware</b>");
		sb.Append("- ").Append(ThingLink(PcMotherboardRegistrar.PrefabName, PcMotherboardRegistrar.DisplayName))
			.AppendLine(": Runs rOS in desktop Computers and Laptops with 512 KB of internal storage (C:).");
		if (Compat.CozyLivingCompat.IsAvailable) {
			sb.Append("- ").Append(ThingLink(PcMotherboardRegistrar.ModdedPrefabName, PcMotherboardRegistrar.ModdedDisplayName))
				.Append(" (requires ")
				.Append(ThingLink("ItemContrabandFirmwareDisk", "Contraband Firmware Disk"))
				.AppendLine("): Modified PC Motherboard with patched rOS orbital Radio and TV receivers. Requires a desktop Computer, Passive Speakers, and a Satellite Dish locked to the Unlisted Orbital Relay.");
		}
		sb.Append("- ").Append(ThingLink(BureaucracyCartridgeRegistrar.NotebookPrefabName, BureaucracyCartridgeRegistrar.NotebookDisplayName))
			.AppendLine(": 64 KB Markdown note and checklist binder for Tablets.");
		sb.Append("- ").Append(ThingLink(BureaucracyCartridgeRegistrar.CalculatorPrefabName, BureaucracyCartridgeRegistrar.CalculatorDisplayName))
			.AppendLine(": Standard and scientific calculator for Tablets.");
	}

	private static void AppendDataDisksSection(StringBuilder sb) {
		sb.AppendLine("<b>Removable Data Disks</b>");
		sb.Append("- Insert a ").Append(ThingLink("ItemDataDisk", "Data Disk"))
			.AppendLine(" and open Files to format it as a 128 KB removable drive (D:).");
		sb.AppendLine("- Formatted disks skip Console config mode until unformatted.");
		sb.AppendLine("- Relabel, Wipe, or Unformat in Files. Unformatting erases stored files and restores normal Console config use.");
	}

	private static void AppendApplicationsSection(StringBuilder sb) {
		sb.AppendLine("<b>rOS Applications</b>");
		sb.AppendLine("- <b>Files:</b> Browse C: and D:, copy files between drives, and manage Data Disks.");
		sb.AppendLine("- <b>Code:</b> IC10 editor with C:/D: storage and deployment to local or cabled IC housings.");
		sb.AppendLine("- <b>Notes:</b> Markdown notes with interactive checklists (- [ ] and - [x]).");
		sb.AppendLine("- <b>Calculator:</b> Standard/scientific evaluation, unit conversions, PV = nRT gas solver, 64-bit base converter, and HASH(\"...\") lookup.");
		sb.AppendLine("- <b>Stationpedia:</b> Built-in reference browser.");
		if (Compat.LoudAndClearCompat.IsAvailable) {
			sb.AppendLine("- <b>Chat:</b> VHF radio text messaging across Comms Masts and linked Satellite Dishes.");
		}
		if (Compat.Vt10Compat.IsAvailable) {
			sb.AppendLine("- <b>VT10:</b> 40x14 IC10 serial terminal on desktop Computers ({LINK:Vt10SerialTerminalsGuide;Recatek VT Terminals}).");
		}
		if (Compat.CozyLivingCompat.IsAvailable) {
			sb.Append("- <b>Radio & TV:</b> Orbital broadcast receivers on a ")
				.Append(ThingLink(PcMotherboardRegistrar.ModdedPrefabName, PcMotherboardRegistrar.ModdedDisplayName))
				.AppendLine(" in a desktop Computer.");
		}
	}

	private static string ThingLink(string prefabName, string fallbackLabel) =>
		PrefabStationpedia.ThingLink(prefabName, fallbackLabel);
}
