// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Items;
using Assets.Scripts.Util;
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

	private static Sprite _notebookThumb;
	private static Sprite _calculatorThumb;

	/// <summary>Registers both handheld cartridges once vanilla prefabs are loaded.</summary>
	public static void EnsureRegistered() {
		RegisterCartridge<NotebookCartridge>(
			NotebookPrefabName,
			NotebookPrefabHash,
			NotebookDisplayName,
			"Markdown notebook and checklist binder for Tablets.",
			"CartridgeNotebook_Thumb",
			ref _notebookThumb
		);
		RegisterCartridge<CalculatorCartridge>(
			CalculatorPrefabName,
			CalculatorPrefabHash,
			CalculatorDisplayName,
			"Standard and scientific calculator for Tablets.",
			"CartridgeCalculator_Thumb",
			ref _calculatorThumb
		);
	}

	/// <summary>Injects Tier 1 Electronics Printer recipes for both cartridges.</summary>
	public static void InjectRecipes(DynamicThingRecipeComparable target) {
		PrefabRecipeHelper.TryInjectRecipe(target, NotebookPrefabName, CreateTierOneRecipe(), MachineTier.TierOne);
		PrefabRecipeHelper.TryInjectRecipe(target, CalculatorPrefabName, CreateTierOneRecipe(), MachineTier.TierOne);
	}

	/// <summary>Syncs generated thumbnails onto <c>InputPrefabs</c>.</summary>
	public static void SyncThumbnails() {
		PrefabCloneHelper.SyncThumbnail(NotebookPrefabHash, _notebookThumb);
		PrefabCloneHelper.SyncThumbnail(CalculatorPrefabHash, _calculatorThumb);
	}

	/// <summary>Clears cached thumbnail references on prefab teardown.</summary>
	public static void Reset() {
		_notebookThumb = null;
		_calculatorThumb = null;
	}

	private static Recipe CreateTierOneRecipe() => new() {
		Time = 5f,
		Energy = 500f,
		Iron = 2f,
		Copper = 2f,
		Gold = 1f,
		Silicon = 1f
	};

	private static void RegisterCartridge<T>(
		string prefabName,
		int prefabHash,
		string displayName,
		string description,
		string thumbName,
		ref Sprite cachedThumb
	) where T : Cartridge {
		Cartridge existing = Prefab.Find<Cartridge>(prefabName);
		if (existing != null) {
			PrefabCloneHelper.EnsureInputPrefabsEntry(existing, cachedThumb);
			return;
		}
		PrefabLocalization.RegisterThing(prefabHash, displayName, description);
		// Untinted default vanilla cartridge PCB texture (targetAccentHue: null).
		PrefabCloneHelper.CloneAndRegisterWithSwap<ConfigCartridge, T>(
			SourceCartridgeName,
			prefabName,
			prefabHash,
			displayName,
			targetAccentHue: null,
			thumbnailName: thumbName,
			out cachedThumb
		);
	}
}
