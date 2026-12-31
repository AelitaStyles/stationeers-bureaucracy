// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Reflection;
using Assets.Scripts.Objects;
using Stationeers.ModKit;
using UnityEngine;

namespace Bureaucracy.Compat;

/// <summary>
/// Wrapper around a reflected Cozy Living embedded media view controller (<c>CozyEmbeddedRadioController</c>
/// or <c>CozyEmbeddedTvController</c>).
/// </summary>
public sealed class CozyEmbeddedMediaView : IDisposable {
	private readonly IDisposable _controller;
	private readonly Action _refresh;
	private bool _disposed;

	internal CozyEmbeddedMediaView(IDisposable controller, Action refresh) {
		_controller = controller;
		_refresh = refresh;
	}

	/// <summary>Refreshes the mounted Radio or TV WorldSpace screen.</summary>
	public void Refresh() {
		if (_disposed || _refresh == null) return;
		try {
			_refresh();
		} catch (Exception ex) {
			BureaucracyPlugin.Log?.LogWarning($"Cozy Living bridge error: {ex.Message}");
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		if (_disposed) return;
		_disposed = true;
		try {
			_controller?.Dispose();
		} catch (Exception ex) {
			BureaucracyPlugin.Log?.LogWarning($"Cozy Living bridge error: {ex.Message}");
		}
	}
}

/// <summary>
/// Soft reflection bridge into Cozy Living's <c>CozyMediaApi</c> and <c>ContrabandFirmwareApi</c>
/// so Bureaucracy's Modified PC Motherboard gates its recipe behind bootleg printer firmware and
/// embeds satellite Radio and TV apps with zero compile-time dependency on <c>CozyLiving.dll</c>.
/// </summary>
public static class CozyLivingCompat {
	private static readonly SoftApiBridge<CozyMediaApiMethods> Bridge = new("CozyLiving.CozyMediaApi", CozyMediaApiBinder.TryBind);

	/// <summary>Whether Cozy Living's <c>CozyMediaApi</c> (v1+) is currently loaded.</summary>
	public static bool IsAvailable => Bridge.IsAvailable;

	/// <summary>Clears cached reflection handles and re-arms probing after world teardown.</summary>
	public static void Reset() => Bridge.Reset();

	/// <summary>Releases assembly-load subscriptions on plugin shutdown.</summary>
	public static void Dispose() => Bridge.Dispose();

	/// <summary>Registers <paramref name="prefabName"/> as a contraband-flashed Electronics Printer recipe.</summary>
	public static bool RegisterGatedRecipe(string prefabName) {
		if (string.IsNullOrEmpty(prefabName) || !Bridge.TryGet(out CozyMediaApiMethods m) || m.RegisterGatedRecipe == null) {
			return false;
		}
		InvokeStatic(m.RegisterGatedRecipe, prefabName);
		return true;
	}

	/// <summary>Registers or updates an external desktop Computer media host keyed by <paramref name="boardReferenceId"/>.</summary>
	public static object RegisterExternalHost(long boardReferenceId, Thing hostDevice) =>
		boardReferenceId != 0L && Bridge.TryGet(out CozyMediaApiMethods m)
			? InvokeStatic(m.RegisterExternalHost, boardReferenceId, hostDevice)
			: null;

	/// <summary>Unregisters and releases media streams for <paramref name="boardReferenceId"/>.</summary>
	public static void UnregisterExternalHost(long boardReferenceId) {
		if (boardReferenceId != 0L && Bridge.TryGet(out CozyMediaApiMethods m)) {
			InvokeStatic(m.UnregisterExternalHost, boardReferenceId);
		}
	}

	/// <summary>Looks up an active external media host handle by <paramref name="boardReferenceId"/>.</summary>
	public static object TryGetExternalHost(long boardReferenceId) {
		if (boardReferenceId == 0L || !Bridge.TryGet(out CozyMediaApiMethods m)) return null;
		object[] args = { boardReferenceId, null };
		object found = InvokeStaticArgs(m.TryGetExternalHost, args);
		return found is bool ok && ok ? args[1] : null;
	}

	/// <summary>Mounts an embedded satellite Radio screen inside <paramref name="parent"/>.</summary>
	public static CozyEmbeddedMediaView CreateEmbeddedRadioView(
		RectTransform parent,
		object hostHandle,
		Action<string, string, string, Action<string>> promptCallback
	) => Bridge.TryGet(out CozyMediaApiMethods m)
		? CreateEmbeddedView(m.CreateEmbeddedRadioView, parent, hostHandle, promptCallback)
		: null;

	/// <summary>Mounts an embedded satellite TV screen inside <paramref name="parent"/>.</summary>
	public static CozyEmbeddedMediaView CreateEmbeddedTvView(
		RectTransform parent,
		object hostHandle,
		Action<string, string, string, Action<string>> promptCallback
	) => Bridge.TryGet(out CozyMediaApiMethods m)
		? CreateEmbeddedView(m.CreateEmbeddedTvView, parent, hostHandle, promptCallback)
		: null;

	/// <summary>Exports an XML-safe persistence snapshot of Radio state.</summary>
	public static string ExportRadioSnapshot(object hostHandle) =>
		hostHandle != null && Bridge.TryGet(out CozyMediaApiMethods m)
			? InvokeStatic(m.ExportRadioSnapshot, hostHandle) as string ?? string.Empty
			: string.Empty;

	/// <summary>Restores Radio state from a saved snapshot.</summary>
	public static bool ImportRadioSnapshot(object hostHandle, string payload) =>
		hostHandle != null && !string.IsNullOrEmpty(payload) && Bridge.TryGet(out CozyMediaApiMethods m)
		&& InvokeStatic(m.ImportRadioSnapshot, hostHandle, payload) is bool ok && ok;

	/// <summary>Exports an XML-safe persistence snapshot of TV state.</summary>
	public static string ExportTvSnapshot(object hostHandle) =>
		hostHandle != null && Bridge.TryGet(out CozyMediaApiMethods m)
			? InvokeStatic(m.ExportTvSnapshot, hostHandle) as string ?? string.Empty
			: string.Empty;

	/// <summary>Restores TV state from a saved snapshot.</summary>
	public static bool ImportTvSnapshot(object hostHandle, string payload) =>
		hostHandle != null && !string.IsNullOrEmpty(payload) && Bridge.TryGet(out CozyMediaApiMethods m)
		&& InvokeStatic(m.ImportTvSnapshot, hostHandle, payload) is bool ok && ok;

	private static CozyEmbeddedMediaView CreateEmbeddedView(
		MethodInfo factory,
		RectTransform parent,
		object hostHandle,
		Action<string, string, string, Action<string>> promptCallback
	) {
		if (parent == null || hostHandle == null || factory == null) return null;
		if (InvokeStatic(factory, parent, hostHandle, promptCallback) is not IDisposable ctrl) return null;
		MethodInfo refreshMethod = ctrl.GetType().GetMethod("Refresh", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
		Action refresh = SoftModCompat.TryCreateDelegate<Action>(ctrl, refreshMethod, msg => BureaucracyPlugin.Log?.LogWarning(msg));
		return new CozyEmbeddedMediaView(ctrl, refresh);
	}

	private static object InvokeStatic(MethodInfo method, params object[] args) => InvokeStaticArgs(method, args);

	private static object InvokeStaticArgs(MethodInfo method, object[] args) =>
		SoftModCompat.TryInvokeStatic(method, args, msg => BureaucracyPlugin.Log?.LogWarning(msg));
}

internal sealed class CozyMediaApiMethods {
	public MethodInfo RegisterGatedRecipe;
	public MethodInfo RegisterExternalHost;
	public MethodInfo UnregisterExternalHost;
	public MethodInfo TryGetExternalHost;
	public MethodInfo CreateEmbeddedRadioView;
	public MethodInfo CreateEmbeddedTvView;
	public MethodInfo ExportRadioSnapshot;
	public MethodInfo ImportRadioSnapshot;
	public MethodInfo ExportTvSnapshot;
	public MethodInfo ImportTvSnapshot;
}

internal static class CozyMediaApiBinder {
	private const string ContrabandApiTypeName = "CozyLiving.ContrabandFirmwareApi";
	private const BindingFlags StaticPublic = BindingFlags.Public | BindingFlags.Static;

	public static CozyMediaApiMethods TryBind(Type mediaType) {
		if (SoftModCompat.ReadApiVersion(mediaType, logWarning: msg => BureaucracyPlugin.Log?.LogWarning(msg)) < 1) {
			return null;
		}

		Type promptType = typeof(Action<string, string, string, Action<string>>);
		CozyMediaApiMethods m = new() {
			RegisterExternalHost = mediaType.GetMethod("RegisterExternalHost", StaticPublic, null, new[] { typeof(long), typeof(Thing) }, null),
			UnregisterExternalHost = mediaType.GetMethod("UnregisterExternalHost", StaticPublic, null, new[] { typeof(long) }, null),
			TryGetExternalHost = mediaType.GetMethod("TryGetExternalHost", StaticPublic, null, new[] { typeof(long), typeof(object).MakeByRefType() }, null),
			CreateEmbeddedRadioView = mediaType.GetMethod("CreateEmbeddedRadioView", StaticPublic, null, new[] { typeof(RectTransform), typeof(object), promptType }, null),
			CreateEmbeddedTvView = mediaType.GetMethod("CreateEmbeddedTvView", StaticPublic, null, new[] { typeof(RectTransform), typeof(object), promptType }, null),
			ExportRadioSnapshot = mediaType.GetMethod("ExportRadioSnapshot", StaticPublic, null, new[] { typeof(object) }, null),
			ImportRadioSnapshot = mediaType.GetMethod("ImportRadioSnapshot", StaticPublic, null, new[] { typeof(object), typeof(string) }, null),
			ExportTvSnapshot = mediaType.GetMethod("ExportTvSnapshot", StaticPublic, null, new[] { typeof(object) }, null),
			ImportTvSnapshot = mediaType.GetMethod("ImportTvSnapshot", StaticPublic, null, new[] { typeof(object), typeof(string) }, null)
		};
		if (m.RegisterExternalHost == null || m.UnregisterExternalHost == null || m.TryGetExternalHost == null
			|| m.CreateEmbeddedRadioView == null || m.CreateEmbeddedTvView == null) {
			return null;
		}
		if (SoftModCompat.TryFindType(ContrabandApiTypeName, out Type contrabandType)) {
			m.RegisterGatedRecipe = contrabandType.GetMethod("RegisterGatedRecipe", StaticPublic, null, new[] { typeof(string) }, null);
		}
		return m;
	}
}
