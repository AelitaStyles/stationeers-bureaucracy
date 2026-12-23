// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Items;
using Assets.Scripts.Objects.Motherboards;
using Assets.Scripts.Util;
using Bureaucracy.Hardware;
using Reagents;
using Stationeers.PrefabKit;
using UnityEngine;

namespace Bureaucracy.Prefabs;

/// <summary>
/// Registers <c>MotherboardPC</c> (cloned from <c>MotherboardLogic</c> with a
/// <see cref="PcMotherboard"/> component swap, elite gold-accent PCB tint, and Tier 2 superalloy recipe).
/// </summary>
internal static class PcMotherboardRegistrar {
	/// <summary>Prefab name for the PC Motherboard.</summary>
	public const string PrefabName = "MotherboardPC";

	/// <summary>Display name for the PC Motherboard.</summary>
	public const string DisplayName = "PC Motherboard";

	private const string SourceMotherboardName = "MotherboardLogic";

	/// <summary>Stable prefab hash for <c>MotherboardPC</c>.</summary>
	public static readonly int PrefabHash = Animator.StringToHash(PrefabName);

	private static Sprite _thumbnail;

	/// <summary>Registers <c>MotherboardPC</c> once vanilla prefabs are loaded.</summary>
	public static void EnsureRegistered() {
		Motherboard existing = Prefab.Find<Motherboard>(PrefabName);
		if (existing != null) {
			PrefabCloneHelper.EnsureInputPrefabsEntry(existing, _thumbnail);
			return;
		}
		PrefabLocalization.RegisterThing(
			PrefabHash,
			DisplayName,
			"Multi-app workstation motherboard with file storage and Data Disk formatting."
		);
		// Elite gold-amber PCB accent hue (0.11) distinguishes the Tier 2 superalloy board from standard PCBs.
		PrefabCloneHelper.CloneAndRegisterWithSwap<LogicMotherboard, PcMotherboard>(
			SourceMotherboardName,
			PrefabName,
			PrefabHash,
			DisplayName,
			targetAccentHue: 0.11f,
			thumbnailName: "MotherboardPC_Thumb",
			out _thumbnail
		);
	}

	/// <summary>Injects the expensive Tier 2 Advanced Furnace superalloy recipe into the Electronics Printer.</summary>
	public static void InjectRecipes(DynamicThingRecipeComparable target) {
		Recipe recipe = new() {
			Time = 20f,
			Energy = 2500f,
			Gold = 10f,
			Silicon = 10f,
			Electrum = 8f,
			Inconel = 6f,
			Astroloy = 4f
		};
		PrefabRecipeHelper.TryInjectRecipe(target, PrefabName, recipe, MachineTier.TierTwo);
	}

	/// <summary>Syncs the generated thumbnail onto <c>InputPrefabs</c>.</summary>
	public static void SyncThumbnail() => PrefabCloneHelper.SyncThumbnail(PrefabHash, _thumbnail);

	/// <summary>Clears cached thumbnail reference on prefab teardown.</summary>
	public static void Reset() => _thumbnail = null;
}
