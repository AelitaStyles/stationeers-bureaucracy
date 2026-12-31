// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Assets.Scripts.Objects.Items;
using Bureaucracy.Hardware;
using Bureaucracy.Storage;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using UnityEngine;

namespace Bureaucracy.OS;

/// <summary>Identifier keys for built-in PC OS applications.</summary>
public static class PcAppIds {
	/// <summary>Home launcher desktop.</summary>
	public const string Home = "home";
	/// <summary>Files and Data Disk manager.</summary>
	public const string Files = "files";
	/// <summary>IC10 Code Editor (Delightful Diegetics).</summary>
	public const string Code = "code";
	/// <summary>Markdown Notes and checklists.</summary>
	public const string Notes = "notes";
	/// <summary>Calculator suite.</summary>
	public const string Calc = "calc";
	/// <summary>In-world Stationpedia browser.</summary>
	public const string Stationpedia = "stationpedia";
	/// <summary>Optional Loud &amp; Clear VHF radio chat.</summary>
	public const string Chat = "chat";
	/// <summary>Optional VT10 IC10 serial terminal.</summary>
	public const string Terminal = "terminal";
	/// <summary>Optional Cozy Living satellite Radio tuner (Modified PC Motherboard on desktop Computer).</summary>
	public const string Radio = "radio";
	/// <summary>Optional Cozy Living satellite TV receiver (Modified PC Motherboard on desktop Computer).</summary>
	public const string Tv = "tv";
}

/// <summary>Common interface implemented by all fullscreen PC OS application views.</summary>
public interface IPcAppView : IDisposable {
	/// <summary>Unique app key from <see cref="PcAppIds"/>.</summary>
	string AppId { get; }

	/// <summary>Short label displayed on taskbar tabs.</summary>
	string Title { get; }

	/// <summary>Root GameObject toggled when switching apps.</summary>
	GameObject Root { get; }

	/// <summary>Called periodically while this app is the active visible view.</summary>
	void Refresh();

	/// <summary>Called when the user switches away from this app or powers off the PC.</summary>
	void OnDeactivated();

	/// <summary>Called when the enclosing viewport resizes.</summary>
	void OnViewportResized(Vector2 virtualSize);

	/// <summary>Optional hook to open a specific VFS file in this app.</summary>
	void OpenFile(string volumeId, int quotaBytes, string path);
}

/// <summary>Shared services and drive helpers passed to every <see cref="IPcAppView"/>.</summary>
public sealed class PcOsContext {
	/// <summary>Owning PC motherboard instance.</summary>
	public PcMotherboard Board { get; }

	/// <summary>Opens a VFS file in the appropriate application based on its extension.</summary>
	public Action<string, int, string> OpenFileInApp { get; set; }

	/// <summary>Opens or focuses an application by <see cref="PcAppIds"/> key.</summary>
	public Action<string> SwitchToApp { get; set; }

	/// <summary>Diegetic in-screen dialog overlay hosted on the workstation monitor.</summary>
	public ScreenDialogOverlay Dialogs { get; set; }

	/// <summary>Creates an OS context for <paramref name="board"/>.</summary>
	public PcOsContext(PcMotherboard board) {
		Board = board;
	}

	/// <summary>Returns <c>true</c> while the host Computer or Laptop is alive, switched on, and powered.</summary>
	public bool IsOperational() => Board != null && Board.IsOperational();

	/// <summary>Resolves the currently inserted formatted Data Disk metadata, if any.</summary>
	public bool TryGetMountedDisk(out DataDisk disk, out FormattedDiskInfo info) {
		disk = Board != null ? Board.GetInsertedDataDisk() : null;
		info = null;
		return disk != null && DataDiskRegistry.TryGet(disk.ReferenceId, out info);
	}

	/// <summary>Returns the inserted vanilla Data Disk when present and not yet formatted.</summary>
	public DataDisk GetUnformattedDisk() {
		DataDisk disk = Board != null ? Board.GetInsertedDataDisk() : null;
		return disk != null && !DataDiskRegistry.IsFormatted(disk.ReferenceId) ? disk : null;
	}

	/// <summary>Mounts the diegetic in-screen dialog overlay onto <paramref name="hostRoot"/>.</summary>
	public void AttachDialogHost(RectTransform hostRoot) =>
		Dialogs = ScreenDialogOverlay.Create(hostRoot, unlockCursor: false, focusValidator: IsOperational);

	/// <summary>Dismisses any open in-screen prompt or confirmation dialog.</summary>
	public void DismissDialogs() => Dialogs?.Dismiss();

	/// <summary>Shows a diegetic in-screen text prompt for naming files, folders, or labels.</summary>
	public void PromptText(string title, string placeholder, string initial, Action<string> onSubmit) {
		if (Board != null) Dialogs?.ShowPrompt(title, placeholder, initial, onSubmit);
	}

	/// <summary>Shows a diegetic in-screen confirmation dialog for destructive actions.</summary>
	public void PromptConfirm(string title, string body, string confirmLabel, Action onConfirm) {
		if (Board != null) Dialogs?.ShowConfirm(title, body, confirmLabel, onConfirm);
	}

	/// <summary>Resolves a human-readable drive prefix (<c>C:</c> or <c>D:</c>) for a volume ID.</summary>
	public string GetDrivePrefix(string volumeId) {
		if (Board != null && string.Equals(volumeId, Board.VolumeId, StringComparison.OrdinalIgnoreCase)) {
			return "C:";
		}
		return "D:";
	}
}
