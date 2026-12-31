// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System.Text;
using Stationeers.PrefabKit;

namespace Bureaucracy.Prefabs;

/// <summary>
/// Registers the Bureaucracy Stationpedia guide via <see cref="PrefabStationpedia"/>.
/// </summary>
internal static class BureaucracyStationpediaRegistrar {
	public const string GuidePageKey = "BureaucracyGuidePage";

	public static void Register() {
		PrefabStationpedia.RegisterGuide(
			GuidePageKey,
			"Bureaucracy",
			BuildGuideText,
			importantPage: true,
			sortPriority: 10
		);
	}

	public static void Shutdown() => PrefabStationpedia.Reset();

	private static string BuildGuideText() {
		StringBuilder sb = new();
		sb.AppendLine("Bureaucracy adds a workstation motherboard for Computers and Laptops, formatted removable Data Disk storage, and handheld Notebook and Calculator tablet cartridges for Delightful Diegetics.");
		sb.AppendLine();
		sb.AppendLine("<b>PC Motherboard</b>");
		sb.Append("- ").Append(ThingLink(PcMotherboardRegistrar.PrefabName, PcMotherboardRegistrar.DisplayName))
			.AppendLine(" (Electronics Printer, Tier 2): Install in a Computer or Laptop to run the workstation OS with 512 KB of internal storage (C:).");
		sb.AppendLine("- All files and formatted disk tables live in sidecar files under your world's bureaucracy/ folder rather than world.xml. Multiplayer clients load directory listings and file bodies on demand.");
		sb.AppendLine();
		sb.AppendLine("<b>Formatted Data Disks</b>");
		sb.Append("- Insert a standard ").Append(ThingLink("ItemDataDisk", "Data Disk"))
			.AppendLine(" into a Computer or Laptop running a PC Motherboard and open Files to format it as a 128 KB removable drive (D:).");
		sb.AppendLine("- Formatted disks display their volume label in tooltips and do not trigger Console config mode while formatted.");
		sb.AppendLine("- Use Relabel, Wipe, or Unformat in Files at any time. Unformatting erases stored files and restores the disk to a standard console config disk.");
		sb.AppendLine();
		sb.AppendLine("<b>Workstation Applications</b>");
		sb.AppendLine("- <b>Files:</b> Browse nested directories on C: and D:, create folders and notes, copy files between drives, and manage Data Disks.");
		sb.AppendLine("- <b>Code:</b> Delightful Diegetics IC10 editor with syntax highlighting, local library access, C:/D: script saving, and target selection across local and cabled IC housings.");
		sb.AppendLine("- <b>Notes:</b> Markdown notes with clickable checklist toggles (- [ ] and - [x]) saved on C: or D:.");
		sb.AppendLine("- <b>Calculator:</b> Standard and scientific expression evaluator with clickable history tape, Stationeers unit conversions (°C/K, kPa/MPa/atm, W/kW, J/kJ, L/m3), a PV = nRT ideal gas solver, 64-bit base converter, and HASH(\"...\") lookup.");
		sb.AppendLine("- <b>Stationpedia:</b> Embedded in-world Stationpedia reference browser.");
		sb.AppendLine("- <b>Chat (Optional):</b> When Loud & Clear is installed, tunes VHF frequencies and displays or transmits radio text chat.");
		sb.AppendLine("- <b>VT10 Terminal (Optional):</b> When VT10 is installed, registers an IC10 serial terminal on the host Computer and opens a live 40x14 phosphor CRT view with soft-keys, theme presets, and command input.");
		if (Compat.CozyLivingCompat.IsAvailable) {
			sb.Append("- ").Append(ThingLink(PcMotherboardRegistrar.ModdedPrefabName, PcMotherboardRegistrar.ModdedDisplayName))
				.AppendLine(" (Bootleg Electronics Printer, Tier 2): Contraband-flashed PC Motherboard adding standalone orbital Radio and TV apps on desktop Computers wired to Passive Speakers and a locked geostationary relay dish.");
		}
		sb.AppendLine();
		sb.AppendLine("<b>Tablet Cartridges</b>");
		sb.Append("- ").Append(ThingLink(BureaucracyCartridgeRegistrar.NotebookPrefabName, BureaucracyCartridgeRegistrar.NotebookDisplayName))
			.AppendLine(" (Electronics Printer, Tier 1): 64 KB Markdown notebook binder for Tablets with interactive checklist toggles.");
		sb.Append("- ").Append(ThingLink(BureaucracyCartridgeRegistrar.CalculatorPrefabName, BureaucracyCartridgeRegistrar.CalculatorDisplayName))
			.AppendLine(" (Electronics Printer, Tier 1): Handheld standard and scientific calculator with clickable history tape.");
		return sb.ToString().TrimEnd();
	}

	private static string ThingLink(string prefabName, string fallbackLabel) =>
		PrefabStationpedia.ThingLink(prefabName, fallbackLabel);
}
