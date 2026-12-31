// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Electrical;
using Assets.Scripts.Objects.Items;
using Bureaucracy.Storage;
using HarmonyLib;

namespace Bureaucracy.Patches;

/// <summary>
/// Harmony patches protecting formatted Data Disks from triggering vanilla Console config mode
/// and surfacing their custom volume labels in item tooltips.
/// </summary>
[HarmonyPatch]
internal static class BureaucracyPatches {
	[HarmonyPatch(typeof(Circuitboard), nameof(Circuitboard.SetMode))]
	[HarmonyPrefix]
	private static bool CircuitboardSetModePrefix(Circuitboard __instance, bool isNormal) {
		// Prevent formatted Bureaucracy VFS Data Disks from triggering vanilla Console config mode.
		if (isNormal || __instance?.ParentComputer is not Console console || console.Slots == null) {
			return true;
		}
		for (int i = 0; i < console.Slots.Count; i++) {
			if (console.Slots[i]?.Get() is DataDisk disk && DataDiskRegistry.IsFormatted(disk.ReferenceId)) {
				return false;
			}
		}
		return true;
	}

	[HarmonyPatch(typeof(Thing), nameof(Thing.GetPassiveTooltip))]
	[HarmonyPostfix]
	private static void DataDiskTooltipPostfix(Thing __instance, ref PassiveTooltip __result) {
		if (__instance is not DataDisk disk || !DataDiskRegistry.TryGet(disk.ReferenceId, out FormattedDiskInfo info)) {
			return;
		}
		string tag = $"<color=#F6B756>[{info.Label}]</color>";
		if (__result.Extended == null || !__result.Extended.Contains(tag)) {
			Stationeers.ModKit.InteractionHelper.AppendPassiveTooltipLine(ref __result, tag);
		}
	}
}
