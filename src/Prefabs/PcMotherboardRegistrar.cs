// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Motherboards;
using Bureaucracy.Compat;
using Bureaucracy.Hardware;
using Reagents;
using Stationeers.PrefabKit;
using UnityEngine;

namespace Bureaucracy.Prefabs;

/// <summary>
/// Registers <c>MotherboardPC</c> and the bootleg <c>MotherboardPCModded</c> (cloned from
/// <c>MotherboardLogic</c> with a <see cref="PcMotherboard"/> component swap and Tier 2 superalloy recipes;
/// <c>MotherboardPCModded</c> is only craftable on a contraband-flashed Electronics Printer when Cozy Living is installed).
/// </summary>
internal static class PcMotherboardRegistrar {
	/// <summary>Prefab name for the stock PC Motherboard.</summary>
	public const string PrefabName = "MotherboardPC";

	/// <summary>Display name for the stock PC Motherboard.</summary>
	public const string DisplayName = "PC Motherboard";

	/// <summary>Prefab name for the contraband Modified PC Motherboard.</summary>
	public const string ModdedPrefabName = "MotherboardPCModded";

	/// <summary>Display name for the contraband Modified PC Motherboard.</summary>
	public const string ModdedDisplayName = "Modified PC Motherboard";

	private const string SourceMotherboardName = "MotherboardLogic";

	/// <summary>Stable prefab hash for <c>MotherboardPC</c>.</summary>
	public static readonly int PrefabHash = Animator.StringToHash(PrefabName);

	/// <summary>Stable prefab hash for <c>MotherboardPCModded</c>.</summary>
	public static readonly int ModdedPrefabHash = Animator.StringToHash(ModdedPrefabName);

	private static readonly SwapPrefabRegistrar<LogicMotherboard, PcMotherboard> StockRegistrar = new(
		sourceName: SourceMotherboardName,
		prefabName: PrefabName,
		displayName: DisplayName,
		description: "Recatek workstation motherboard running rOS with 512 KB storage (C:) and Data Disk support. Fits Computers and Laptops.\n"
			+ $"{{LINK:{BureaucracyStationpediaRegistrar.GuidePageKey};Recatek Workstations}}",
		accentHue: 0.11f,
		thumbnailName: "MotherboardPC_Thumb",
		tier: MachineTier.TierTwo,
		recipeFactory: CreateSuperalloyRecipe,
		logError: msg => BureaucracyPlugin.Log?.LogError(msg)
	);

	private static readonly SwapPrefabRegistrar<LogicMotherboard, PcMotherboard> ModdedRegistrar = new(
		sourceName: SourceMotherboardName,
		prefabName: ModdedPrefabName,
		displayName: ModdedDisplayName,
		description: "Modified Recatek PC Motherboard with patched rOS orbital Radio and TV receivers. Requires a desktop Computer, Passive Speakers, and a locked Satellite Dish.\n"
			+ $"{{LINK:{BureaucracyStationpediaRegistrar.GuidePageKey};Recatek Workstations}}",
		accentHue: 0.82f,
		thumbnailName: "MotherboardPCModded_Thumb",
		tier: MachineTier.TierTwo,
		recipeFactory: CreateSuperalloyRecipe,
		canRegisterRecipe: () => CozyLivingCompat.IsAvailable,
		onBeforeInjectRecipe: () => CozyLivingCompat.RegisterGatedRecipe(ModdedPrefabName),
		logError: msg => BureaucracyPlugin.Log?.LogError(msg)
	);

	/// <summary>Registers <c>MotherboardPC</c> and <c>MotherboardPCModded</c> once vanilla prefabs are loaded.</summary>
	public static void EnsureRegistered() {
		StockRegistrar.Register();
		ModdedRegistrar.Register();
	}

	/// <summary>Injects Tier 2 superalloy recipes into the Electronics Printer, gating <c>MotherboardPCModded</c> behind Cozy Living's contraband firmware.</summary>
	public static void EnsureRecipesRegistered() {
		StockRegistrar.EnsureRecipesRegistered();
		ModdedRegistrar.EnsureRecipesRegistered();
	}

	/// <summary>Syncs generated thumbnails onto <c>InputPrefabs</c>.</summary>
	public static void SyncThumbnail() {
		StockRegistrar.SyncThumbnail();
		ModdedRegistrar.SyncThumbnail();
	}

	/// <summary>Clears cached thumbnail references on prefab teardown.</summary>
	public static void Reset() {
		StockRegistrar.Reset();
		ModdedRegistrar.Reset();
	}

	private static Recipe CreateSuperalloyRecipe() => new() {
		Time = 20f,
		Energy = 2500f,
		Gold = 10f,
		Silicon = 10f,
		Electrum = 8f,
		Inconel = 6f,
		Astroloy = 4f
	};
}
