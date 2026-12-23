// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Reflection;
using Assets.Scripts.Objects.Items;
using Stationeers.ModKit;

namespace Bureaucracy.Compat;

/// <summary>
/// Soft reflection bridge into <c>LoudAndClear.CommsTerminalApi</c> so the PC OS Chat app
/// and VHF packet-radio file transfers activate seamlessly when Loud &amp; Clear is installed
/// and stay hidden otherwise.
/// </summary>
public static class LoudAndClearCompat {
	private const string ApiTypeName = "LoudAndClear.CommsTerminalApi";

	private static readonly AssemblyProbe Probe = new();
	private static Type _apiType;
	private static MethodInfo _register;
	private static MethodInfo _unregister;
	private static MethodInfo _setFreq;
	private static MethodInfo _send;
	private static MethodInfo _getStatus;
	private static MethodInfo _evalLink;
	private static MethodInfo _findReceivers;

	/// <summary>Whether Loud &amp; Clear's <c>CommsTerminalApi</c> is currently loaded.</summary>
	public static bool IsAvailable {
		get {
			EnsureProbed();
			return _apiType != null;
		}
	}

	/// <summary>Releases the <see cref="AssemblyProbe"/> subscription on plugin shutdown.</summary>
	public static void Dispose() {
		Probe.Dispose();
		_apiType = null;
	}

	/// <summary>Registers a <see cref="Motherboard"/> as a Loud &amp; Clear VHF terminal.</summary>
	public static void RegisterTerminal(Motherboard board, int frequencyDeciMHz, Action<string, int, string, float> onDelivery) {
		if (!IsAvailable || _register == null || board == null) return;
		TryInvoke(_register, board, frequencyDeciMHz, onDelivery);
	}

	/// <summary>Unregisters a motherboard terminal.</summary>
	public static void UnregisterTerminal(long motherboardId) {
		if (!IsAvailable || _unregister == null || motherboardId == 0L) return;
		TryInvoke(_unregister, motherboardId);
	}

	/// <summary>Updates the terminal's tuned VHF frequency in tenths of a MHz.</summary>
	public static void SetTerminalFrequency(long motherboardId, int frequencyDeciMHz) {
		if (!IsAvailable || _setFreq == null || motherboardId == 0L) return;
		TryInvoke(_setFreq, motherboardId, frequencyDeciMHz);
	}

	/// <summary>Transmits a VHF text message from a registered terminal.</summary>
	public static void SendFromTerminal(long motherboardId, string callsign, int frequencyDeciMHz, string body) {
		if (!IsAvailable || _send == null || motherboardId == 0L) return;
		TryInvoke(_send, motherboardId, callsign, frequencyDeciMHz, body);
	}

	/// <summary>Returns the terminal's formatted mast/dish status line.</summary>
	public static string GetTerminalStatus(long motherboardId) {
		if (!IsAvailable || _getStatus == null || motherboardId == 0L) return "Loud & Clear unavailable";
		return TryInvoke(_getStatus, motherboardId) as string ?? "Offline";
	}

	/// <summary>Evaluates current VHF RF link quality (<c>0..1</c>) between two PC terminals.</summary>
	public static float EvaluateTerminalLinkQuality(long senderId, long receiverId, int frequencyDeciMHz) {
		if (!IsAvailable || _evalLink == null) return 0f;
		object res = TryInvoke(_evalLink, senderId, receiverId, frequencyDeciMHz);
		return res is float f ? f : 0f;
	}

	/// <summary>Returns IDs of all reachable PC terminals tuned to <paramref name="frequencyDeciMHz"/>.</summary>
	public static long[] FindReachableReceivers(long senderId, int frequencyDeciMHz) {
		if (!IsAvailable || _findReceivers == null) return Array.Empty<long>();
		return TryInvoke(_findReceivers, senderId, frequencyDeciMHz) as long[] ?? Array.Empty<long>();
	}

	private static void EnsureProbed() {
		if (!Probe.ShouldProbe()) {
			return;
		}
		_apiType = FindApiType();
		if (_apiType == null) {
			return;
		}
		_register = _apiType.GetMethod("RegisterTerminal", BindingFlags.Public | BindingFlags.Static);
		_unregister = _apiType.GetMethod("UnregisterTerminal", BindingFlags.Public | BindingFlags.Static);
		_setFreq = _apiType.GetMethod("SetTerminalFrequency", BindingFlags.Public | BindingFlags.Static);
		_send = _apiType.GetMethod("SendFromTerminal", BindingFlags.Public | BindingFlags.Static);
		_getStatus = _apiType.GetMethod("GetTerminalStatus", BindingFlags.Public | BindingFlags.Static);
		_evalLink = _apiType.GetMethod("EvaluateTerminalLinkQuality", BindingFlags.Public | BindingFlags.Static);
		_findReceivers = _apiType.GetMethod("FindReachableReceivers", BindingFlags.Public | BindingFlags.Static);
	}

	private static Type FindApiType() {
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		for (int i = 0; i < assemblies.Length; i++) {
			Type t = assemblies[i].GetType(ApiTypeName, throwOnError: false);
			if (t != null) {
				return t;
			}
		}
		return null;
	}

	private static object TryInvoke(MethodInfo method, params object[] args) {
		try {
			return method.Invoke(null, args);
		} catch (Exception ex) {
			BureaucracyPlugin.Log?.LogWarning($"Loud & Clear bridge error: {ex.Message}");
			return null;
		}
	}
}
