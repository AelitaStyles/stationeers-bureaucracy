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
using Stationeers.UiKit;
using StationeersMods.Interface;

namespace Bureaucracy;

/// <summary>
/// Registers LaunchPadBooster networking, SaveData types, Delightful Diegetics adapters,
/// and <see cref="ModLifecycle"/> teardown hooks for Bureaucracy.
/// </summary>
internal static class BureaucracyBootstrap {
	/// <summary>Creates and configures the LaunchPadBooster mod instance.</summary>
	public static Mod CreateBoosterMod(string guid, string version) {
		Mod mod = new(guid, version);
		mod.AddSaveDataType<PcMotherboardSaveData>();
		mod.AddSaveDataType<NotebookCartridgeSaveData>();
		mod.Networking.Required = true;
		mod.Networking.VersionValidator = VersionValidators.SameMinor(mod);
		BureaucracyNetworkSetup.Register(mod);
		return mod;
	}

	/// <summary>Registers diegetic screen factories with Delightful Diegetics.</summary>
	public static void RegisterEmbeds() {
		DiegeticEmbedApi.RegisterBoardFactory(typeof(PcMotherboard), board => new PcBoardAdapter((PcMotherboard)board));
		DiegeticEmbedApi.RegisterCartridgeFactory(typeof(NotebookCartridge), c => new NotebookCartridgeAdapter((NotebookCartridge)c));
		DiegeticEmbedApi.RegisterCartridgeFactory(typeof(CalculatorCartridge), c => new CalculatorCartridgeAdapter((CalculatorCartridge)c));
	}

	/// <summary>Unregisters diegetic screen factories on plugin teardown.</summary>
	public static void UnregisterEmbeds() {
		DiegeticEmbedApi.UnregisterBoardFactory(typeof(PcMotherboard));
		DiegeticEmbedApi.UnregisterCartridgeFactory(typeof(NotebookCartridge));
		DiegeticEmbedApi.UnregisterCartridgeFactory(typeof(CalculatorCartridge));
	}
}

/// <summary>Wires prefab registration, world unload, and shutdown hooks into <see cref="ModLifecycle"/>.</summary>
internal static class BureaucracyLifecycle {
	/// <summary>Configures all lifecycle callbacks for Bureaucracy.</summary>
	public static void Configure(ModLifecycle lifecycle) {
		PcMotherboard.OnBoardDestroyed += RadioFileTransferService.OnBoardDestroyed;
		lifecycle.OnPrefabsLoaded(() => {
			PcMotherboardRegistrar.EnsureRegistered();
			BureaucracyCartridgeRegistrar.EnsureRegistered();
		});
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
			RadioFileTransferService.Clear();
			PcMotherboard.ClearSessionState();
		});
		lifecycle.OnClearPrefabs(() => {
			PcMotherboardRegistrar.Reset();
			BureaucracyCartridgeRegistrar.Reset();
			PrefabCloneHelper.Reset();
		});
		lifecycle.OnShutdown(() => {
			PcMotherboard.OnBoardDestroyed -= RadioFileTransferService.OnBoardDestroyed;
			UiAssets.Reset();
			ScreenAssets.Reset();
			ModalWindowBase.ShutdownStaticHooks();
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
			Lifecycle.Patch(_harmony);
			_harmony.PatchAll(typeof(BureaucracyPlugin).Assembly);
			Log.LogInfo($"Bureaucracy {PluginVersion} initialised.");
		} catch (Exception ex) {
			Log.LogError($"Bureaucracy Awake failed: {ex}");
		}
	}

	private void Update() {
		if (_harmony != null) {
			RadioFileTransferService.UpdateHostTick();
		}
	}

	private void OnDestroy() {
		BureaucracyBootstrap.UnregisterEmbeds();
		LoudAndClearCompat.Dispose();
		Lifecycle.RunShutdown();
		_harmony?.UnpatchSelf();
	}
}
