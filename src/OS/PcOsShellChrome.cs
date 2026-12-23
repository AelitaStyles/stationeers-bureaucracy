// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Bureaucracy.Compat;
using Bureaucracy.OS.Apps;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS;

/// <summary>Factory mapping <see cref="PcAppIds"/> keys and file extensions to fullscreen OS application views.</summary>
internal static class PcOsAppFactory {
	/// <summary>Resolves the default application key for a VFS file path by extension.</summary>
	public static string ResolveAppForPath(string path) => Bureaucracy.Core.VfsPathHelper.GetExtension(path) switch {
		".ic10" => PcAppIds.Code,
		".csv" or ".sheet" => PcAppIds.Sheets,
		_ => PcAppIds.Notes
	};

	/// <summary>Creates an application view instance for <paramref name="appId"/> inside <paramref name="stage"/>.</summary>
	public static IPcAppView Create(string appId, RectTransform stage, PcOsContext ctx) => appId switch {
		PcAppIds.Files => new FilesAppView(stage, ctx),
		PcAppIds.Notes => new NotesAppView(stage, ctx),
		PcAppIds.Sheets => new SpreadsheetsAppView(stage, ctx),
		PcAppIds.Calc => new CalculatorAppView(stage, ctx),
		PcAppIds.Code => new CodeEditorAppView(stage, ctx),
		PcAppIds.Stationpedia => new StationpediaAppView(stage, ctx),
		PcAppIds.Chat => new ChatAppView(stage, ctx),
		_ => null
	};
}

/// <summary>
/// Builds the PC OS taskbar, Home launcher grid, and PIN lock keypad.
/// </summary>
internal static class PcOsShellChrome {

	/// <summary>Builds the persistent top taskbar and main application stage container.</summary>
	public static (GameObject TopBar, Transform TabStrip, TextMeshProUGUI RadioBadge, TextMeshProUGUI DiskBadge, Button LockBtn, RectTransform Stage) BuildShellFrame(
		RectTransform content,
		Action onHome,
		Action onLock,
		Action onPinSettings
	) {
		GameObject topBar = BureaucracyUiHelpers.CreateRow(content, "Taskbar", height: 28f, spacing: 4f);
		BureaucracyUiHelpers.CreateBtn(topBar.transform, "HOME", onHome, width: 48f, height: 26f);

		GameObject tabsGo = BureaucracyUiHelpers.CreateRow(topBar.transform, "AppTabs", height: 26f, spacing: 3f);
		tabsGo.GetComponent<LayoutElement>().flexibleWidth = 1f;

		TextMeshProUGUI radioBadge = CreateBadge(topBar.transform, string.Empty, ScreenTheme.VariantAccent);
		TextMeshProUGUI diskBadge = CreateBadge(topBar.transform, "C:", ScreenTheme.TextMuted);
		Button lockBtn = BureaucracyUiHelpers.CreateBtn(topBar.transform, "LOCK", onLock, width: 46f, height: 26f);
		BureaucracyUiHelpers.CreateBtn(topBar.transform, "PIN", onPinSettings, width: 38f, height: 26f);

		GameObject stageGo = UiPrimitives.CreateChild(content, "OsStage", typeof(RectTransform), typeof(LayoutElement));
		LayoutElement stageLe = stageGo.GetComponent<LayoutElement>();
		stageLe.flexibleWidth = 1f;
		stageLe.flexibleHeight = 1f;
		return (topBar, tabsGo.transform, radioBadge, diskBadge, lockBtn, stageGo.GetComponent<RectTransform>());
	}

	/// <summary>Builds the Home desktop launcher grid with tiles for installed applications.</summary>
	public static GameObject BuildLauncher(RectTransform stage, Action<string> onLaunch) {
		GameObject root = BureaucracyUiHelpers.CreatePage(stage, "LauncherPage", spacing: 8f);
		ScreenBuilder.CreateSectionHeader(root.transform, "WORKSTATION");

		GameObject row1 = BureaucracyUiHelpers.CreateRow(root.transform, "LauncherRow1", height: 74f, spacing: 8f);
		AddTile(row1.transform, "FILES", "C: / D:", PcAppIds.Files, onLaunch);
		AddTile(row1.transform, "CODE", "IC10", PcAppIds.Code, onLaunch);
		AddTile(row1.transform, "NOTES", "Markdown", PcAppIds.Notes, onLaunch);

		GameObject row2 = BureaucracyUiHelpers.CreateRow(root.transform, "LauncherRow2", height: 74f, spacing: 8f);
		AddTile(row2.transform, "SHEETS", "Formulas", PcAppIds.Sheets, onLaunch);
		AddTile(row2.transform, "CALC", "Engineer", PcAppIds.Calc, onLaunch);
		AddTile(row2.transform, "PEDIA", "Reference", PcAppIds.Stationpedia, onLaunch);

		if (LoudAndClearCompat.IsAvailable) {
			GameObject row3 = BureaucracyUiHelpers.CreateRow(root.transform, "LauncherRow3", height: 74f, spacing: 8f);
			AddTile(row3.transform, "CHAT", "VHF Radio", PcAppIds.Chat, onLaunch);
		}
		return root;
	}

	/// <summary>Builds the fullscreen 4-digit PIN keypad overlay.</summary>
	public static (GameObject Root, TextMeshProUGUI Display, TextMeshProUGUI Error) BuildPinOverlay(
		RectTransform stage,
		Action<string> onDigit,
		Action onClear,
		Action onUnlock
	) {
		GameObject root = BureaucracyUiHelpers.CreatePage(stage, "PinLockPage", spacing: 8f);
		ScreenBuilder.CreateSectionHeader(root.transform, "LOCKED");

		TextMeshProUGUI display = BureaucracyUiHelpers.CreateLabel(root.transform, "----", 22f, accent: true, bold: true);
		display.alignment = TextAlignmentOptions.Center;
		TextMeshProUGUI error = UiPrimitives.CreateLabel(root.transform, string.Empty, 12f, ScreenTheme.VariantDanger, FontStyles.Normal);
		error.alignment = TextAlignmentOptions.Center;

		BuildKeyRow(root.transform, "1", "2", "3", onDigit);
		BuildKeyRow(root.transform, "4", "5", "6", onDigit);
		BuildKeyRow(root.transform, "7", "8", "9", onDigit);

		GameObject bottom = BureaucracyUiHelpers.CreateRow(root.transform, "PinRow4", height: 34f, spacing: 6f);
		ScreenButtonBuilder.Create(bottom.transform, "CLR", onClear, height: 32f);
		ScreenButtonBuilder.Create(bottom.transform, "0", () => onDigit("0"), height: 32f);
		ScreenButtonBuilder.Create(bottom.transform, "UNLOCK", onUnlock, height: 32f, variant: ScreenVariant.Accent);
		return (root, display, error);
	}

	private static void AddTile(Transform parent, string title, string subtitle, string appId, Action<string> onLaunch) {
		Button pad = ScreenButtonBuilder.CreateActionPad(parent, title, () => onLaunch(appId), ScreenVariant.Light, subtitle);
		pad.GetComponent<LayoutElement>().flexibleWidth = 1f;
	}

	private static void BuildKeyRow(Transform parent, string a, string b, string c, Action<string> onDigit) {
		GameObject row = BureaucracyUiHelpers.CreateRow(parent, "PinRow", height: 34f, spacing: 6f);
		ScreenButtonBuilder.Create(row.transform, a, () => onDigit(a), height: 32f);
		ScreenButtonBuilder.Create(row.transform, b, () => onDigit(b), height: 32f);
		ScreenButtonBuilder.Create(row.transform, c, () => onDigit(c), height: 32f);
	}

	private static TextMeshProUGUI CreateBadge(Transform parent, string text, Color color) {
		TextMeshProUGUI lbl = UiPrimitives.CreateLabel(parent, text, 11f, color, FontStyles.Bold);
		lbl.enableWordWrapping = false;
		lbl.raycastTarget = false;
		lbl.gameObject.AddComponent<LayoutElement>().minWidth = 36f;
		return lbl;
	}
}
