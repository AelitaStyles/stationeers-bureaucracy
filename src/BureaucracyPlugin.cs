// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

extern alias DD;

using System;
using BepInEx;
using BepInEx.Logging;
using Bureaucracy.Cartridges;
using Bureaucracy.Compat;
using Bureaucracy.Hardware;
using Bureaucracy.Networking;
using Bureaucracy.OS;
using Bureaucracy.Prefabs;
using Bureaucracy.Storage;
using DD::DelightfulDiegetics;
using DD::DelightfulDiegetics.Api;
using HarmonyLib;
using LaunchPadBooster;
using LaunchPadBooster.Networking;
using Stationeers.ModKit;
using Stationeers.PrefabKit;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using StationeersMods.Interface;

namespace Bureaucracy;

internal static class BureaucracyBootstrap {
	public static Mod CreateBoosterMod(string guid, string version) {
		Mod mod = new(guid, version);
		mod.AddSaveDataType<PcMotherboardSaveData>();
		mod.AddSaveDataType<NotebookCartridgeSaveData>();
		mod.Networking.Required = true;
		mod.Networking.VersionValidator = VersionValidators.SameMinor(mod);
		BureaucracyNetworkSetup.Register(mod);
		return mod;
	}

	public static void RegisterEmbeds() {
		DiegeticEmbedApi.RegisterBoardFactory(typeof(PcMotherboard), board => new PcBoardAdapter((PcMotherboard)board));
		DiegeticEmbedApi.RegisterCartridgeFactory(typeof(NotebookCartridge), c => new NotebookCartridgeAdapter((NotebookCartridge)c));
		DiegeticEmbedApi.RegisterCartridgeFactory(typeof(CalculatorCartridge), c => new CalculatorCartridgeAdapter((CalculatorCartridge)c));
	}

	public static void UnregisterEmbeds() {
		DiegeticEmbedApi.UnregisterBoardFactory(typeof(PcMotherboard));
		DiegeticEmbedApi.UnregisterCartridgeFactory(typeof(NotebookCartridge));
		DiegeticEmbedApi.UnregisterCartridgeFactory(typeof(CalculatorCartridge));
	}
}

internal static class BureaucracyLifecycle {
	public static void Configure(ModLifecycle lifecycle) {
		lifecycle.OnPrefabsLoaded(() => {
			PcMotherboardRegistrar.EnsureRegistered();
			BureaucracyCartridgeRegistrar.EnsureRegistered();
			PcMotherboardRegistrar.EnsureRecipesRegistered();
			BureaucracyCartridgeRegistrar.EnsureRecipesRegistered();
			BureaucracyStationpediaRegistrar.Register();
		});
		lifecycle.OnAfterLoadDataFiles(() => {
			PcMotherboardRegistrar.EnsureRecipesRegistered();
			BureaucracyCartridgeRegistrar.EnsureRecipesRegistered();
		});
		lifecycle.OnWorldLoading(SidecarWorldStore.OnWorldLoading);
		lifecycle.OnWorldSaving(SidecarWorldStore.FlushOnWorldSave);
		lifecycle.OnBeforePopulateInputPrefabs(() => {
			PcMotherboardRegistrar.EnsureRegistered();
			BureaucracyCartridgeRegistrar.EnsureRegistered();
		});
		lifecycle.OnInputPrefabsPopulated(() => {
			PcMotherboardRegistrar.SyncThumbnail();
			BureaucracyCartridgeRegistrar.SyncThumbnails();
		});
		lifecycle.OnClearWorld(() => {
			SidecarWorldStore.Clear();
			VfsClientCache.Clear();
			BureaucracyNetwork.Clear();
			PcMotherboard.ClearSessionState();
			LoudAndClearCompat.Reset();
			Vt10Compat.Reset();
			CozyLivingCompat.Reset();
		});
		lifecycle.OnClearPrefabs(() => {
			PcMotherboardRegistrar.Reset();
			BureaucracyCartridgeRegistrar.Reset();
			BureaucracyIcons.Reset();
			PrefabCloneHelper.Reset();
		});
		lifecycle.OnShutdown(() => {
			BureaucracyStationpediaRegistrar.Shutdown();
			BureaucracyIcons.Reset();
			PrefabCloneHelper.Reset();
			PrefabLocalization.Reset();
			ScreenKit.Shutdown();
			UiKit.Shutdown();
		});
	}
}

/// <summary>
/// BepInEx and StationeersLaunchPad entry point for the Bureaucracy mod.
/// </summary>
[StationeersMod(PluginGuid, PluginName, PluginVersion)]
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency(DelightfulDiegeticsPlugin.PluginGuid, BepInDependency.DependencyFlags.HardDependency)]
public sealed class BureaucracyPlugin : BaseUnityPlugin {
	/// <summary>Unique BepInEx plugin GUID.</summary>
	public const string PluginGuid = ThisAssembly.ModInfo.AssemblyGuid;

	/// <summary>Display name of the plugin.</summary>
	public const string PluginName = "Bureaucracy";

	/// <summary>Semantic version string.</summary>
	public const string PluginVersion = ThisAssembly.ModInfo.Version;

	/// <summary>Shared BepInEx logger.</summary>
	public static ManualLogSource Log { get; private set; }

	/// <summary>LaunchPadBooster mod instance.</summary>
	public static Mod BoosterMod { get; private set; }

	/// <summary>Shared lifecycle registry for teardown and reload hooks.</summary>
	public static ModLifecycle Lifecycle { get; } = new();

	private Harmony _harmony;

	private void Awake() {
		Log = Logger;
		try {
			BoosterMod = BureaucracyBootstrap.CreateBoosterMod(PluginGuid, PluginVersion);
			BureaucracyBootstrap.RegisterEmbeds();
			BureaucracyLifecycle.Configure(Lifecycle);

			_harmony = new Harmony(PluginGuid);
			Lifecycle.Patch(_harmony, ex => Log?.LogError($"Error during lifecycle callback: {ex}"));
			_harmony.PatchAll(typeof(BureaucracyPlugin).Assembly);
			Log.LogInfo($"Bureaucracy {PluginVersion} initialised.");
		} catch (Exception ex) {
			Log.LogError($"Bureaucracy Awake failed: {ex}");
		}
	}

	private void OnDestroy() {
		BureaucracyBootstrap.UnregisterEmbeds();
		LoudAndClearCompat.Dispose();
		Vt10Compat.Dispose();
		CozyLivingCompat.Dispose();
		Lifecycle.RunShutdown();
		Lifecycle.Clear();
		_harmony?.UnpatchSelf();
	}
}
