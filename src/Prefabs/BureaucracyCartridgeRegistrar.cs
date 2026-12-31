// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Items;
using Bureaucracy.Hardware;
using Reagents;
using Stationeers.PrefabKit;
using UnityEngine;

namespace Bureaucracy.Prefabs;

/// <summary>
/// Registers <c>CartridgeNotebook</c> and <c>CartridgeCalculator</c> using the default
/// untinted vanilla cartridge PCB texture and Tier 1 Electronics Printer recipes.
/// </summary>
internal static class BureaucracyCartridgeRegistrar {
	/// <summary>Prefab name for the Notebook Tablet Cartridge.</summary>
	public const string NotebookPrefabName = "CartridgeNotebook";

	/// <summary>Display name for the Notebook Tablet Cartridge.</summary>
	public const string NotebookDisplayName = "Cartridge (Notebook)";

	/// <summary>Prefab name for the Calculator Tablet Cartridge.</summary>
	public const string CalculatorPrefabName = "CartridgeCalculator";

	/// <summary>Display name for the Calculator Tablet Cartridge.</summary>
	public const string CalculatorDisplayName = "Cartridge (Calculator)";

	private const string SourceCartridgeName = "CartridgeConfiguration";

	/// <summary>Stable prefab hash for <c>CartridgeNotebook</c>.</summary>
	public static readonly int NotebookPrefabHash = Animator.StringToHash(NotebookPrefabName);

	/// <summary>Stable prefab hash for <c>CartridgeCalculator</c>.</summary>
	public static readonly int CalculatorPrefabHash = Animator.StringToHash(CalculatorPrefabName);

	private static readonly SwapPrefabRegistrar<ConfigCartridge, NotebookCartridge> NotebookRegistrar = new(
		sourceName: SourceCartridgeName,
		prefabName: NotebookPrefabName,
		displayName: NotebookDisplayName,
		description: "64 KB Markdown notebook and checklist binder for Tablets.\n"
			+ $"{{LINK:{BureaucracyStationpediaRegistrar.GuidePageKey};Recatek Workstations}}",
		accentHue: null,
		thumbnailName: "CartridgeNotebook_Thumb",
		tier: MachineTier.TierOne,
		recipeFactory: CreateTierOneRecipe,
		logError: msg => BureaucracyPlugin.Log?.LogError(msg)
	);

	private static readonly SwapPrefabRegistrar<ConfigCartridge, CalculatorCartridge> CalculatorRegistrar = new(
		sourceName: SourceCartridgeName,
		prefabName: CalculatorPrefabName,
		displayName: CalculatorDisplayName,
		description: "Standard and scientific calculator for Tablets.\n"
			+ $"{{LINK:{BureaucracyStationpediaRegistrar.GuidePageKey};Recatek Workstations}}",
		accentHue: null,
		thumbnailName: "CartridgeCalculator_Thumb",
		tier: MachineTier.TierOne,
		recipeFactory: CreateTierOneRecipe,
		logError: msg => BureaucracyPlugin.Log?.LogError(msg)
	);

	/// <summary>Registers both handheld cartridges once vanilla prefabs are loaded.</summary>
	public static void EnsureRegistered() {
		NotebookRegistrar.Register();
		CalculatorRegistrar.Register();
	}

	/// <summary>Injects Tier 1 Electronics Printer recipes for both cartridges.</summary>
	public static void EnsureRecipesRegistered() {
		NotebookRegistrar.EnsureRecipesRegistered();
		CalculatorRegistrar.EnsureRecipesRegistered();
	}

	/// <summary>Syncs generated thumbnails onto <c>InputPrefabs</c>.</summary>
	public static void SyncThumbnails() {
		NotebookRegistrar.SyncThumbnail();
		CalculatorRegistrar.SyncThumbnail();
	}

	/// <summary>Clears cached thumbnail references on prefab teardown.</summary>
	public static void Reset() {
		NotebookRegistrar.Reset();
		CalculatorRegistrar.Reset();
	}

	private static Recipe CreateTierOneRecipe() => new() {
		Time = 5f,
		Energy = 500f,
		Iron = 2f,
		Copper = 2f,
		Gold = 1f,
		Silicon = 1f
	};
}
