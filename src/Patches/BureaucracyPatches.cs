// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Electrical;
using Assets.Scripts.Objects.Items;
using Assets.Scripts.Serialization;
using Assets.Scripts.Util;
using Bureaucracy.Prefabs;
using Bureaucracy.Storage;
using HarmonyLib;

namespace Bureaucracy.Patches;

/// <summary>
/// Harmony patches for prefab/recipe injection, sidecar world persistence hooks,
/// and formatted Data Disk console-config protection.
/// </summary>
[HarmonyPatch]
internal static class BureaucracyPatches {
	[HarmonyPatch(typeof(DynamicThingRecipeComparable), nameof(DynamicThingRecipeComparable.GenerateRecipieList))]
	[HarmonyPrefix]
	private static void GenerateRecipieListPrefix(DynamicThingRecipeComparable __instance) {
		if (__instance == null || __instance != ElectronicsPrinter.RecipeComparable) {
			return;
		}
		PcMotherboardRegistrar.EnsureRegistered();
		BureaucracyCartridgeRegistrar.EnsureRegistered();
		PcMotherboardRegistrar.InjectRecipes(__instance);
		BureaucracyCartridgeRegistrar.InjectRecipes(__instance);
	}

	[HarmonyPatch(typeof(XmlSaveLoad), nameof(XmlSaveLoad.LoadWorld))]
	[HarmonyPrefix]
	private static void XmlSaveLoadLoadWorldPrefix() {
		SidecarWorldStore.OnWorldLoading();
	}

	[HarmonyPatch(typeof(XmlSaveLoad), nameof(XmlSaveLoad.GetWorldData))]
	[HarmonyPostfix]
	private static void XmlSaveLoadGetWorldDataPostfix() {
		SidecarWorldStore.FlushOnWorldSave();
	}

	[HarmonyPatch(typeof(Circuitboard), nameof(Circuitboard.SetMode))]
	[HarmonyPrefix]
	private static bool CircuitboardSetModePrefix(Circuitboard __instance, int mode) {
		// Prevent formatted Bureaucracy VFS Data Disks from triggering vanilla Console config mode.
		if (mode != 1 || __instance?.ParentComputer is not Console console || console.Slots == null) {
			return true;
		}
		for (int i = 0; i < console.Slots.Count; i++) {
			if (console.Slots[i]?.Get() is DataDisk disk && DataDiskRegistry.IsFormatted(disk.ReferenceId)) {
				return false;
			}
		}
		return true;
	}

	[HarmonyPatch(typeof(DataDisk), nameof(DataDisk.GetPassiveTooltip))]
	[HarmonyPostfix]
	private static void DataDiskTooltipPostfix(DataDisk __instance, ref PassiveTooltip __result) {
		if (__instance == null || !DataDiskRegistry.TryGet(__instance.ReferenceId, out FormattedDiskInfo info)) {
			return;
		}
		string tag = $"\n<color=#F6B756>[{info.Label}]</color>";
		if (__result.Extended == null || !__result.Extended.Contains(tag)) {
			__result.Extended = (__result.Extended ?? string.Empty) + tag;
		}
	}
}
