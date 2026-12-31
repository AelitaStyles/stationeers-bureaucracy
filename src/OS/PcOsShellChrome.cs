// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Assets.Scripts.Objects;
using Bureaucracy.Compat;
using Bureaucracy.Core;
using Bureaucracy.OS.Apps;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS;

internal static class PcOsAppFactory {
	public static string ResolveAppForPath(string path) => VfsPathHelper.GetExtension(path) switch {
		".ic10" => PcAppIds.Code,
		_ => PcAppIds.Notes
	};

	public static IPcAppView Create(string appId, RectTransform stage, PcOsContext ctx) => appId switch {
		PcAppIds.Files => new FilesAppView(stage, ctx),
		PcAppIds.Notes => new NotesAppView(stage, ctx),
		PcAppIds.Calc => new CalculatorAppView(stage, ctx),
		PcAppIds.Code => new CodeEditorAppView(stage, ctx),
		PcAppIds.Stationpedia => new StationpediaAppView(stage, ctx),
		PcAppIds.Chat => new ChatAppView(stage, ctx),
		PcAppIds.Terminal => new TerminalAppView(stage, ctx),
		PcAppIds.Radio => new RadioAppView(stage, ctx),
		PcAppIds.Tv => new TvAppView(stage, ctx),
		_ => null
	};
}

internal readonly struct ShellChromeHandles {
	public readonly Button HomeBtn;
	public readonly Transform TabStrip;
	public readonly Button DiskPillBtn;
	public readonly RectTransform Stage;

	public ShellChromeHandles(Button homeBtn, Transform tabStrip, Button diskPillBtn, RectTransform stage) {
		HomeBtn = homeBtn;
		TabStrip = tabStrip;
		DiskPillBtn = diskPillBtn;
		Stage = stage;
	}
}

internal static class PcOsShellChrome {
	public static ShellChromeHandles BuildShellFrame(
		RectTransform content,
		Action onHome,
		Action onOpenFiles
	) {
		GameObject barBg = UiPrimitives.CreateChild(
			content, "TaskbarFrame", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
		UiPrimitives.ConfigureSlicedImage(barBg.GetComponent<Image>(), ScreenAssets.FlatFill, ScreenTheme.WellFill, raycastTarget: false);
		UiPrimitives.ConfigureHorizontalLayout(
			barBg.GetComponent<HorizontalLayoutGroup>(),
			spacing: 5f,
			padding: new RectOffset(5, 5, 4, 4),
			expandHeight: false,
			alignment: TextAnchor.MiddleLeft
		);
		UiPrimitives.SetFixedHeight(barBg.GetComponent<LayoutElement>(), 34f, flexibleWidth: 1f);

		Button homeBtn = BureaucracyUiHelpers.CreateIconBtn(
			barBg.transform, "HomeBtn", BureaucracyIcons.HomeOutline, onHome, size: 26f, variant: ScreenVariant.Neutral, iconSize: 15f);

		GameObject tabsGo = BureaucracyUiHelpers.CreateRow(barBg.transform, "AppTabs", height: 26f, spacing: 4f);
		HorizontalLayoutGroup tabLayout = tabsGo.GetComponent<HorizontalLayoutGroup>();
		tabLayout.childForceExpandWidth = false;
		tabsGo.GetComponent<LayoutElement>().flexibleWidth = 1f;

		Button diskPill = BureaucracyUiHelpers.CreateIconLabelBtn(
			barBg.transform, "C:", BureaucracyIcons.Harddisk, onOpenFiles, width: 52f, height: 26f, variant: ScreenVariant.Neutral, fontSize: 10.5f);

		GameObject stageGo = UiPrimitives.CreateChild(content, "OsStage", typeof(RectTransform), typeof(LayoutElement));
		LayoutElement stageLe = stageGo.GetComponent<LayoutElement>();
		stageLe.flexibleWidth = 1f;
		stageLe.flexibleHeight = 1f;
		return new ShellChromeHandles(homeBtn, tabsGo.transform, diskPill, stageGo.GetComponent<RectTransform>());
	}

	/// <summary>Builds a unified taskbar tab pill with app icon, title, and embedded close button.</summary>
	public static void CreateAppTab(
		Transform tabStrip,
		string appId,
		string title,
		bool active,
		Action onSwitch,
		Action onClose
	) => PcTaskbarTabBuilder.Create(tabStrip, appId, title, active, onSwitch, onClose);
}

internal static class PcTaskbarTabBuilder {
	private static readonly ColorBlock CloseBtnColors = UiTheme.CreateColorBlock(
		normal: Color.clear,
		highlighted: ScreenTheme.VariantDanger,
		pressed: Color.Lerp(ScreenTheme.VariantDanger, Color.black, 0.2f),
		disabled: Color.clear
	);

	public static void Create(
		Transform tabStrip,
		string appId,
		string title,
		bool active,
		Action onSwitch,
		Action onClose
	) {
		ScreenVariant variant = active ? ScreenVariant.Light : ScreenVariant.Neutral;
		Color fg = ScreenTheme.GetVariantColors(variant).text;

		GameObject pill = UiPrimitives.CreateChild(
			tabStrip, $"Tab_{appId}", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
		UiPrimitives.ConfigureSlicedImage(
			pill.GetComponent<Image>(),
			ScreenAssets.FlatFill,
			active ? ScreenTheme.VariantLight : ScreenTheme.RowFill,
			raycastTarget: false
		);
		UiPrimitives.ConfigureHorizontalLayout(
			pill.GetComponent<HorizontalLayoutGroup>(),
			spacing: 0f,
			padding: new RectOffset(0, 2, 0, 0),
			expandHeight: true,
			alignment: TextAnchor.MiddleLeft
		);
		LayoutElement pillLe = pill.GetComponent<LayoutElement>();
		pillLe.minWidth = 54f;
		pillLe.preferredWidth = -1f;
		pillLe.flexibleWidth = 0f;
		pillLe.minHeight = 26f;
		pillLe.preferredHeight = 26f;

		CreateTabSwitchRegion(pill.transform, appId, title, active, fg, onSwitch);
		CreateTabCloseButton(pill.transform, active, onClose);
	}

	private static void CreateTabSwitchRegion(
		Transform parent,
		string appId,
		string title,
		bool active,
		Color fg,
		Action onSwitch
	) {
		GameObject btnGo = UiPrimitives.CreateChild(
			parent, "Switch", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
		Image bg = UiPrimitives.ConfigureSlicedImage(btnGo.GetComponent<Image>(), ScreenAssets.FlatFill, Color.white);
		ColorBlock colors = active ? ScreenTheme.InteractiveColors(ScreenVariant.Light) : ScreenTheme.RowColors;
		UiPrimitives.ConfigureButton(btnGo.GetComponent<Button>(), bg, colors, onSwitch);
		ScreenAudio.Attach(btnGo);
		UiPrimitives.ConfigureHorizontalLayout(
			btnGo.GetComponent<HorizontalLayoutGroup>(),
			spacing: 5f,
			padding: new RectOffset(6, 4, 0, 0),
			expandHeight: false,
			alignment: TextAnchor.MiddleLeft
		);
		LayoutElement le = btnGo.GetComponent<LayoutElement>();
		le.flexibleWidth = 1f;
		le.flexibleHeight = 1f;

		UiPrimitives.CreateInlineIcon(btnGo.transform, "Icon", BureaucracyIcons.ForApp(appId), 12f, fg);
		TextMeshProUGUI lbl = UiPrimitives.CreateLabel(btnGo.transform, title, 11f, fg, FontStyles.Bold);
		lbl.enableWordWrapping = false;
		lbl.overflowMode = TextOverflowModes.Ellipsis;
		lbl.raycastTarget = false;
		LayoutElement lblLe = lbl.gameObject.AddComponent<LayoutElement>();
		lblLe.minWidth = 0f;
		lblLe.preferredWidth = UiPrimitives.MeasurePreferredTextWidth(lbl, title);
		lblLe.flexibleWidth = 1f;
	}

	private static void CreateTabCloseButton(Transform parent, bool active, Action onClose) {
		GameObject closeGo = UiPrimitives.CreateChild(
			parent, "Close", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
		Image bg = UiPrimitives.ConfigureSlicedImage(closeGo.GetComponent<Image>(), ScreenAssets.FlatFill, Color.white);
		UiPrimitives.ConfigureButton(closeGo.GetComponent<Button>(), bg, CloseBtnColors, onClose);
		ScreenAudio.Attach(closeGo);
		UiPrimitives.SetFixedSize(closeGo.GetComponent<LayoutElement>(), 18f, 20f);

		Color glyphColor = active ? ScreenTheme.TextDark : ScreenTheme.TextMuted;
		Image icon = UiPrimitives.CreateStretchedImage(
			closeGo.transform, "Icon", BureaucracyIcons.Close, glyphColor,
			raycastTarget: false, sliced: false,
			offsetMin: new Vector2(4f, 4f), offsetMax: new Vector2(-4f, -4f));
		icon.preserveAspect = true;
	}
}

internal readonly struct LauncherWidgets {
	public readonly GameObject Root;
	public readonly TextMeshProUGUI TitleLabel;

	public LauncherWidgets(GameObject root, TextMeshProUGUI titleLabel) {
		Root = root;
		TitleLabel = titleLabel;
	}
}

/// <summary>Builds the launcher app card grid for <see cref="PcLauncherBuilder"/>.</summary>
internal static class PcLauncherGridBuilder {
	private const int Columns = 3;

	public static void Build(Transform parent, Action<string> onLaunch, bool showVt10, bool showCozyMedia, bool cozyMediaSupported) {
		List<(string Title, string Subtitle, string AppId, bool Disabled)> tiles = CollectLauncherTiles(showVt10, showCozyMedia, cozyMediaSupported);
		GameObject gridArea = UiPrimitives.CreateChild(parent, "LauncherGrid", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
		int rowCount = (tiles.Count + Columns - 1) / Columns;
		float rowHeight = rowCount >= 3 ? 66f : 88f;
		float rowSpacing = rowCount >= 3 ? 6f : 8f;
		UiPrimitives.ConfigureVerticalLayout(gridArea.GetComponent<VerticalLayoutGroup>(), spacing: rowSpacing, padding: new RectOffset(0, 0, 4, 0), expandHeight: false);
		LayoutElement gridLe = gridArea.GetComponent<LayoutElement>();
		gridLe.flexibleWidth = 1f;
		gridLe.flexibleHeight = 0f;

		ScreenListBuilder.CreateMultiColumnGrid(
			gridArea.transform,
			tiles,
			Columns,
			"LauncherRow",
			rowHeight,
			spacing: 8f,
			(row, tile) => PcLauncherCardBuilder.BuildAppCard(row, tile.Title, tile.Subtitle, tile.AppId, tile.Disabled, rowHeight, onLaunch)
		);
	}

	private static List<(string Title, string Subtitle, string AppId, bool Disabled)> CollectLauncherTiles(
		bool showVt10,
		bool showCozyMedia,
		bool cozyMediaSupported
	) {
		List<(string Title, string Subtitle, string AppId, bool Disabled)> tiles = new(9) {
			("FILES", null, PcAppIds.Files, false),
			("CODE", null, PcAppIds.Code, false),
			("NOTES", null, PcAppIds.Notes, false),
			("CALCULATOR", null, PcAppIds.Calc, false),
			("STATIONPEDIA", null, PcAppIds.Stationpedia, false)
		};
		if (LoudAndClearCompat.IsAvailable) {
			tiles.Add(("CHAT", null, PcAppIds.Chat, false));
		}
		if (showVt10) {
			tiles.Add(("VT10", null, PcAppIds.Terminal, false));
		}
		if (showCozyMedia) {
			bool locked = !cozyMediaSupported;
			string note = locked ? "Unsupported Hardware" : null;
			tiles.Add(("RADIO", note, PcAppIds.Radio, locked));
			tiles.Add(("TV", note, PcAppIds.Tv, locked));
		}
		return tiles;
	}
}

/// <summary>Builds individual launcher app cards.</summary>
internal static class PcLauncherCardBuilder {
	public static void BuildAppCard(Transform parent, string title, string subtitle, string appId, bool disabled, float rowHeight, Action<string> onLaunch) {
		GameObject card = UiPrimitives.CreateChild(
			parent, $"Card_{appId}",
			typeof(RectTransform), typeof(Image), typeof(Button), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
		Image bg = UiPrimitives.ConfigureSlicedImage(card.GetComponent<Image>(), ScreenAssets.FlatFill, Color.white);
		Button btn = UiPrimitives.ConfigureButton(card.GetComponent<Button>(), bg, ScreenTheme.RowColors, () => onLaunch(appId));
		btn.interactable = !disabled;
		ScreenAudio.Attach(card);
		UiPrimitives.ConfigureHorizontalLayout(
			card.GetComponent<HorizontalLayoutGroup>(),
			spacing: 10f,
			padding: new RectOffset(10, 10, 6, 6),
			expandHeight: false,
			alignment: TextAnchor.MiddleLeft
		);
		LayoutElement le = card.GetComponent<LayoutElement>();
		le.minWidth = 0f;
		le.preferredWidth = 0f;
		le.flexibleWidth = 1f;
		UiPrimitives.SetFixedHeight(le, rowHeight);

		Color iconTint = disabled ? UiTheme.WithAlpha(ScreenTheme.TextMuted, 0.45f) : ScreenTheme.TextPrimary;
		Color titleColor = disabled ? ScreenTheme.TextMuted : ScreenTheme.TextPrimary;
		Color subColor = disabled ? UiTheme.WithAlpha(ScreenTheme.TextMuted, 0.72f) : ScreenTheme.TextMuted;

		GameObject badge = UiPrimitives.CreateChild(card.transform, "IconBadge", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
		UiPrimitives.ConfigureSlicedImage(badge.GetComponent<Image>(), ScreenAssets.FlatFill, ScreenTheme.WellFill, raycastTarget: false);
		UiPrimitives.SetFixedSize(badge.GetComponent<LayoutElement>(), 36f, 36f);
		Image icon = UiPrimitives.CreateStretchedImage(
			badge.transform, "Icon", BureaucracyIcons.ForApp(appId), iconTint,
			raycastTarget: false, sliced: false,
			offsetMin: new Vector2(6f, 6f), offsetMax: new Vector2(-6f, -6f));
		icon.preserveAspect = true;

		GameObject textCol = ScreenBuilder.CreateColumn(card.transform, "Labels", spacing: 2f);
		VerticalLayoutGroup vlg = textCol.GetComponent<VerticalLayoutGroup>();
		vlg.childAlignment = TextAnchor.MiddleLeft;
		vlg.childForceExpandHeight = false;

		bool hasSubtitle = !string.IsNullOrEmpty(subtitle);
		TextMeshProUGUI titleLbl = UiPrimitives.CreateLabel(textCol.transform, title, hasSubtitle ? 13.5f : 14f, titleColor, FontStyles.Bold);
		titleLbl.enableWordWrapping = false;
		titleLbl.overflowMode = TextOverflowModes.Ellipsis;
		titleLbl.raycastTarget = false;
		UiPrimitives.SetFixedHeight(titleLbl.gameObject.AddComponent<LayoutElement>(), hasSubtitle ? 17f : 20f, flexibleWidth: 1f);

		if (hasSubtitle) {
			TextMeshProUGUI subLbl = UiPrimitives.CreateLabel(textCol.transform, subtitle, 10f, subColor, FontStyles.Normal);
			subLbl.enableWordWrapping = false;
			subLbl.overflowMode = TextOverflowModes.Ellipsis;
			subLbl.raycastTarget = false;
			UiPrimitives.SetFixedHeight(subLbl.gameObject.AddComponent<LayoutElement>(), 14f, flexibleWidth: 1f);
		}
	}
}

/// <summary>Static UI hierarchy builder for <see cref="PcLauncherView"/>.</summary>
internal static class PcLauncherBuilder {
	public static LauncherWidgets Build(
		RectTransform stage,
		string hostKind,
		Action<string> onLaunch,
		bool showVt10,
		bool showCozyMedia,
		bool cozyMediaSupported
	) {
		GameObject root = BureaucracyUiHelpers.CreatePage(stage, "LauncherPage", spacing: 8f);
		var (titleLabel, _) = ScreenLayoutBuilder.CreateBadgedHeader(
			root.transform, "WORKSTATION", hostKind, height: 24f, titleSize: 14f, badgeSize: 10.5f);

		PcLauncherGridBuilder.Build(root.transform, onLaunch, showVt10, showCozyMedia, cozyMediaSupported);
		return new LauncherWidgets(root, titleLabel);
	}
}

/// <summary>
/// Workstation Home Launcher featuring Delightful Diegetics dark tactile app cards
/// with Pictogrammers icons.
/// </summary>
internal sealed class PcLauncherView {
	private readonly PcOsContext _ctx;
	private readonly LauncherWidgets _ui;

	public GameObject Root => _ui.Root;

	public PcLauncherView(RectTransform stage, PcOsContext ctx, Action<string> onLaunch, bool showVt10, bool showCozyMedia, bool cozyMediaSupported) {
		_ctx = ctx;
		string baseKind = ctx.Board != null && ctx.Board.SupportsVt10 ? "DESKTOP" : "LAPTOP";
		string hostKind = ctx.Board != null && ctx.Board.IsModded ? $"{baseKind} [MOD]" : baseKind;
		_ui = PcLauncherBuilder.Build(stage, hostKind, onLaunch, showVt10, showCozyMedia, cozyMediaSupported);
		Refresh();
	}

	public void Refresh() {
		if (_ctx.Board == null) return;
		string title = ScreenBuilder.GetCustomThingTitle(_ctx.Board.ParentComputer as Thing) ?? "WORKSTATION";
		UiPrimitives.SetTextIfChanged(_ui.TitleLabel, title);
	}
}
