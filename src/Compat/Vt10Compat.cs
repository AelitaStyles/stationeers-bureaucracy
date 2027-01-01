// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Reflection;
using Stationeers.ModKit;
using UnityEngine;

namespace Bureaucracy.Compat;

/// <summary>
/// Wrapper around a reflected <c>Vt10.Vt10EmbeddedViewController</c> instance created via
/// <see cref="Vt10Compat.CreateEmbeddedView"/>.
/// </summary>
public sealed class Vt10EmbeddedView : IDisposable {
	private readonly IDisposable _controller;
	private readonly Action _refresh;
	private readonly Action<int> _setTheme;
	private readonly Action _clear;
	private readonly Func<int> _getTheme;
	private bool _disposed;

	internal Vt10EmbeddedView(
		IDisposable controller,
		Action refresh,
		Action<int> setTheme,
		Action clear,
		Func<int> getTheme
	) {
		_controller = controller;
		_refresh = refresh;
		_setTheme = setTheme;
		_clear = clear;
		_getTheme = getTheme;
	}

	/// <summary>Active phosphor theme index (<c>0</c>=Green, <c>1</c>=Amber, <c>2</c>=Cyan, <c>3</c>=White).</summary>
	public int ThemeIndex {
		get {
			if (_disposed || _getTheme == null) {
				return 0;
			}
			try {
				return _getTheme();
			} catch (Exception ex) {
				BureaucracyPlugin.Log?.LogWarning($"VT10 bridge error: {ex.Message}");
				return 0;
			}
		}
	}

	/// <summary>Refreshes the mounted CRT text, soft-keys, and theme when terminal state has changed.</summary>
	public void Refresh() {
		if (_disposed || _refresh == null) {
			return;
		}
		try {
			_refresh();
		} catch (Exception ex) {
			BureaucracyPlugin.Log?.LogWarning($"VT10 bridge error: {ex.Message}");
		}
	}

	/// <summary>Changes the phosphor theme index (<c>0..3</c>), syncing in multiplayer.</summary>
	public void SetTheme(int themeIndex) {
		if (_disposed || _setTheme == null) {
			return;
		}
		try {
			_setTheme(themeIndex);
		} catch (Exception ex) {
			BureaucracyPlugin.Log?.LogWarning($"VT10 bridge error: {ex.Message}");
		}
	}

	/// <summary>Clears the terminal screen, syncing in multiplayer.</summary>
	public void Clear() {
		if (_disposed || _clear == null) {
			return;
		}
		try {
			_clear();
		} catch (Exception ex) {
			BureaucracyPlugin.Log?.LogWarning($"VT10 bridge error: {ex.Message}");
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		if (_disposed) {
			return;
		}
		_disposed = true;
		try {
			_controller?.Dispose();
		} catch (Exception ex) {
			BureaucracyPlugin.Log?.LogWarning($"VT10 bridge error: {ex.Message}");
		}
	}
}

/// <summary>
/// Soft reflection bridge into <c>Vt10.Vt10Api</c> so <see cref="Hardware.PcMotherboard"/> registers
/// an external IC10 serial terminal host and exposes the Terminal app when VT10 is installed,
/// with zero compile-time dependency on <c>Vt10.dll</c>.
/// </summary>
public static class Vt10Compat {
	/// <summary>Default VT10 terminal column count.</summary>
	public const int DefaultCols = 52;

	/// <summary>Default VT10 terminal row count.</summary>
	public const int DefaultRows = 14;

	private const string ApiTypeName = "Vt10.Vt10Api";
	private const int MinimumApiVersion = 1;
	private const BindingFlags StaticPublic = BindingFlags.Public | BindingFlags.Static;
	private const BindingFlags InstancePublic = BindingFlags.Public | BindingFlags.Instance;

	private static readonly object CtrlGate = new();
	private static readonly SoftApiBridge<Vt10ApiMembers> Bridge = new(ApiTypeName, TryBindApi);

	private static Type _controllerType;
	private static MethodInfo _ctrlRefresh;
	private static MethodInfo _ctrlSetTheme;
	private static MethodInfo _ctrlClear;
	private static MethodInfo _ctrlGetTheme;

	/// <summary>Whether VT10's <c>Vt10Api</c> (version 1 or newer) is currently loaded.</summary>
	public static bool IsAvailable => Bridge.IsAvailable;

	/// <summary>Clears cached reflection handles and re-arms probing after world teardown.</summary>
	public static void Reset() {
		Bridge.Reset();
		ClearControllerCache();
	}

	/// <summary>Releases assembly-load subscriptions on plugin shutdown.</summary>
	public static void Dispose() {
		Bridge.Dispose();
		ClearControllerCache();
	}

	/// <summary>
	/// Registers an external VT10 host bound to <paramref name="referenceId"/> so IC10 instructions
	/// targeting that desktop Computer route into it.
	/// </summary>
	public static object RegisterExternalHost(long referenceId, int cols = DefaultCols, int rows = DefaultRows) =>
		referenceId != 0L && Bridge.TryGet(out Vt10ApiMembers m)
			? TryInvoke(m.RegisterExternalHost, referenceId, cols, rows)
			: null;

	/// <summary>Unregisters the external VT10 host bound to <paramref name="referenceId"/>.</summary>
	public static void UnregisterExternalHost(long referenceId) {
		if (referenceId != 0L && Bridge.TryGet(out Vt10ApiMembers m)) {
			TryInvoke(m.UnregisterExternalHost, referenceId);
		}
	}

	/// <summary>Looks up an already-registered external VT10 host handle by <paramref name="referenceId"/>.</summary>
	public static object TryGetExternalHost(long referenceId) {
		if (referenceId == 0L || !Bridge.TryGet(out Vt10ApiMembers m)) {
			return null;
		}
		object[] args = { referenceId, null };
		object found = TryInvokeArgs(m.TryGetExternalHost, args);
		return found is bool ok && ok ? args[1] : null;
	}

	/// <summary>
	/// Mounts a live VT10 CRT view inside <paramref name="parent"/> for <paramref name="hostHandle"/>,
	/// returning a controller wrapper or <c>null</c> if VT10 is unavailable.
	/// </summary>
	public static Vt10EmbeddedView CreateEmbeddedView(
		RectTransform parent,
		object hostHandle,
		Action<string, string, Action<string>> promptCallback = null
	) {
		if (parent == null || hostHandle == null || !Bridge.TryGet(out Vt10ApiMembers m)) {
			return null;
		}
		if (TryInvoke(m.CreateEmbeddedView, parent, hostHandle, promptCallback) is not IDisposable controller) {
			return null;
		}
		return WrapController(controller);
	}

	/// <summary>Exports an XML-safe persistence snapshot string from <paramref name="hostHandle"/>.</summary>
	public static string ExportSnapshot(object hostHandle) =>
		hostHandle != null && Bridge.TryGet(out Vt10ApiMembers m)
			? TryInvoke(m.ExportSnapshot, hostHandle) as string ?? string.Empty
			: string.Empty;

	/// <summary>Restores terminal state on <paramref name="hostHandle"/> from a string produced by <see cref="ExportSnapshot"/>.</summary>
	public static bool ImportSnapshot(object hostHandle, string payload) =>
		hostHandle != null && !string.IsNullOrEmpty(payload) && Bridge.TryGet(out Vt10ApiMembers m)
		&& TryInvoke(m.ImportSnapshot, hostHandle, payload) is bool ok && ok;

	private static Vt10ApiMembers TryBindApi(Type candidate) {
		if (SoftModCompat.ReadApiVersion(candidate, logWarning: msg => BureaucracyPlugin.Log?.LogWarning(msg)) < MinimumApiVersion) {
			return null;
		}
		MethodInfo register = candidate.GetMethod("RegisterExternalHost", StaticPublic, null, new[] { typeof(long), typeof(int), typeof(int) }, null);
		MethodInfo unregister = candidate.GetMethod("UnregisterExternalHost", StaticPublic, null, new[] { typeof(long) }, null);
		MethodInfo tryGet = candidate.GetMethod("TryGetExternalHost", StaticPublic, null, new[] { typeof(long), typeof(object).MakeByRefType() }, null);
		MethodInfo createView = candidate.GetMethod(
			"CreateEmbeddedView",
			StaticPublic,
			null,
			new[] { typeof(RectTransform), typeof(object), typeof(Action<string, string, Action<string>>) },
			null
		);
		if (register == null || unregister == null || tryGet == null || createView == null) {
			return null;
		}
		return new Vt10ApiMembers {
			RegisterExternalHost = register,
			UnregisterExternalHost = unregister,
			TryGetExternalHost = tryGet,
			CreateEmbeddedView = createView,
			ExportSnapshot = candidate.GetMethod("ExportSnapshot", StaticPublic, null, new[] { typeof(object) }, null),
			ImportSnapshot = candidate.GetMethod("ImportSnapshot", StaticPublic, null, new[] { typeof(object), typeof(string) }, null)
		};
	}

	private static Vt10EmbeddedView WrapController(IDisposable controller) {
		EnsureControllerMethods(controller.GetType());
		Action<string> warn = msg => BureaucracyPlugin.Log?.LogWarning(msg);
		return new Vt10EmbeddedView(
			controller,
			SoftModCompat.TryCreateDelegate<Action>(controller, _ctrlRefresh, warn),
			SoftModCompat.TryCreateDelegate<Action<int>>(controller, _ctrlSetTheme, warn),
			SoftModCompat.TryCreateDelegate<Action>(controller, _ctrlClear, warn),
			SoftModCompat.TryCreateDelegate<Func<int>>(controller, _ctrlGetTheme, warn)
		);
	}

	private static void EnsureControllerMethods(Type ctrlType) {
		lock (CtrlGate) {
			if (_controllerType == ctrlType) {
				return;
			}
			_controllerType = ctrlType;
			_ctrlRefresh = ctrlType.GetMethod("Refresh", InstancePublic, null, Type.EmptyTypes, null);
			_ctrlSetTheme = ctrlType.GetMethod("SetTheme", InstancePublic, null, new[] { typeof(int) }, null);
			_ctrlClear = ctrlType.GetMethod("Clear", InstancePublic, null, Type.EmptyTypes, null);
			_ctrlGetTheme = ctrlType.GetProperty("ThemeIndex", InstancePublic)?.GetGetMethod();
		}
	}

	private static void ClearControllerCache() {
		lock (CtrlGate) {
			_controllerType = null;
			_ctrlRefresh = null;
			_ctrlSetTheme = null;
			_ctrlClear = null;
			_ctrlGetTheme = null;
		}
	}

	private static object TryInvoke(MethodInfo method, params object[] args) => TryInvokeArgs(method, args);

	private static object TryInvokeArgs(MethodInfo method, object[] args) =>
		SoftModCompat.TryInvokeStatic(method, args, msg => BureaucracyPlugin.Log?.LogWarning(msg));
}

internal sealed class Vt10ApiMembers {
	public MethodInfo RegisterExternalHost;
	public MethodInfo UnregisterExternalHost;
	public MethodInfo TryGetExternalHost;
	public MethodInfo CreateEmbeddedView;
	public MethodInfo ExportSnapshot;
	public MethodInfo ImportSnapshot;
}
