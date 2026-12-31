// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Reflection;
using Assets.Scripts.Objects.Items;
using Stationeers.ModKit;

namespace Bureaucracy.Compat;

/// <summary>
/// Soft reflection bridge into <c>LoudAndClear.CommsTerminalApi</c> so the PC OS Chat app
/// activates when Loud &amp; Clear is installed and stays hidden otherwise.
/// </summary>
public static class LoudAndClearCompat {
	private const string ApiTypeName = "LoudAndClear.CommsTerminalApi";
	private const BindingFlags StaticPublic = BindingFlags.Public | BindingFlags.Static;

	private sealed class Members {
		public MethodInfo Register;
		public MethodInfo Unregister;
		public MethodInfo SetFreq;
		public MethodInfo Send;
		public MethodInfo GetStatus;
	}

	private static readonly SoftApiBridge<Members> Bridge = new(ApiTypeName, Bind);

	/// <summary>Whether Loud &amp; Clear's <c>CommsTerminalApi</c> is currently loaded.</summary>
	public static bool IsAvailable => Bridge.IsAvailable;

	/// <summary>Clears cached reflection handles and re-arms probing after world teardown.</summary>
	public static void Reset() => Bridge.Reset();

	/// <summary>Releases assembly-load subscriptions on plugin shutdown.</summary>
	public static void Dispose() => Bridge.Dispose();

	/// <summary>Registers a <see cref="Motherboard"/> as a Loud &amp; Clear VHF terminal.</summary>
	public static void RegisterTerminal(Motherboard board, int frequencyDeciMHz, Action<string, int, string, float> onDelivery) {
		if (board != null && Bridge.TryGet(out Members m)) {
			TryInvoke(m.Register, board, frequencyDeciMHz, onDelivery);
		}
	}

	/// <summary>Unregisters a motherboard terminal.</summary>
	public static void UnregisterTerminal(long motherboardId) {
		if (motherboardId != 0L && Bridge.TryGet(out Members m)) {
			TryInvoke(m.Unregister, motherboardId);
		}
	}

	/// <summary>Updates the terminal's tuned VHF frequency in tenths of a MHz.</summary>
	public static void SetTerminalFrequency(long motherboardId, int frequencyDeciMHz) {
		if (motherboardId != 0L && Bridge.TryGet(out Members m)) {
			TryInvoke(m.SetFreq, motherboardId, frequencyDeciMHz);
		}
	}

	/// <summary>Transmits a VHF text message from a registered terminal.</summary>
	public static void SendFromTerminal(long motherboardId, string callsign, int frequencyDeciMHz, string body) {
		if (motherboardId != 0L && Bridge.TryGet(out Members m)) {
			TryInvoke(m.Send, motherboardId, callsign, frequencyDeciMHz, body);
		}
	}

	/// <summary>Returns the terminal's formatted mast or dish status line.</summary>
	public static string GetTerminalStatus(long motherboardId) {
		if (motherboardId == 0L || !Bridge.TryGet(out Members m) || m.GetStatus == null) {
			return "Loud & Clear unavailable";
		}
		return TryInvoke(m.GetStatus, motherboardId) as string ?? "Offline";
	}

	private static Members Bind(Type candidate) => new() {
		Register = candidate.GetMethod("RegisterTerminal", StaticPublic),
		Unregister = candidate.GetMethod("UnregisterTerminal", StaticPublic),
		SetFreq = candidate.GetMethod("SetTerminalFrequency", StaticPublic),
		Send = candidate.GetMethod("SendFromTerminal", StaticPublic),
		GetStatus = candidate.GetMethod("GetTerminalStatus", StaticPublic)
	};

	private static object TryInvoke(MethodInfo method, params object[] args) =>
		SoftModCompat.TryInvokeStatic(method, args, msg => BureaucracyPlugin.Log?.LogWarning(msg));
}
