// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS;

/// <summary>
/// Shared UIKit layout helpers for Bureaucracy OS apps and Tablet cartridges,
/// aligned with Delightful Diegetics' workstation terminal visual standards.
/// </summary>
internal static class BureaucracyUiHelpers {
	/// <summary>Creates a full-stretch vertical page container inside <paramref name="parent"/>.</summary>
	public static GameObject CreatePage(Transform parent, string name, float spacing = 5f) {
		GameObject page = ScreenBuilder.CreatePage(parent, name, spacing);
		UiPrimitives.StretchFull(page.GetComponent<RectTransform>());
		return page;
	}

	/// <summary>Creates a fixed-height horizontal row container.</summary>
	public static GameObject CreateRow(Transform parent, string name, float height, float spacing = 4f) =>
		ScreenBuilder.CreateRow(parent, name, height: height, spacing: spacing);

	/// <summary>Creates a themed label with optional accent/muted colour, bold style, and flexible width.</summary>
	public static TextMeshProUGUI CreateLabel(
		Transform parent,
		string text,
		float size,
		bool accent = false,
		bool muted = false,
		bool bold = false,
		bool flexWidth = false
	) {
		Color color = ResolveTextColor(accent, muted);
		TextMeshProUGUI lbl = UiPrimitives.CreateLabel(parent, text, size, color, bold ? FontStyles.Bold : FontStyles.Normal);
		lbl.raycastTarget = false;
		if (flexWidth) {
			lbl.enableWordWrapping = false;
			lbl.overflowMode = TextOverflowModes.Ellipsis;
			UiPrimitives.SetFlexibleWidth(lbl, 1f);
		}
		return lbl;
	}

	private static Color ResolveTextColor(bool accent, bool muted) {
		if (accent) return ScreenTheme.VariantAccent;
		return muted ? ScreenTheme.TextMuted : ScreenTheme.TextPrimary;
	}

	/// <summary>Creates a compact text button with optional flexible horizontal sizing.</summary>
	public static Button CreateBtn(
		Transform parent,
		string label,
		Action onClick,
		float width,
		float height = 24f,
		bool flexWidth = false,
		ScreenVariant variant = ScreenVariant.Neutral,
		float fontSize = 11f
	) => ScreenButtonBuilder.CreateCompactButton(parent, label, onClick, width: width, height: height, fontSize: fontSize, variant: variant, flexWidth: flexWidth);

	/// <summary>Creates a square icon button using proportional workstation padding or a centred fixed icon size.</summary>
	public static Button CreateIconBtn(
		Transform parent,
		string name,
		Sprite icon,
		Action onClick,
		float size = 24f,
		ScreenVariant variant = ScreenVariant.Neutral,
		float iconPadding = -1f,
		float iconSize = -1f
	) => ScreenButtonBuilder.CreateIconButton(parent, name, icon, onClick, size: size, variant: variant, iconPadding: iconPadding, iconSize: iconSize);

	/// <summary>Creates a compact button with a left-aligned monochrome icon and bold label.</summary>
	public static Button CreateIconLabelBtn(
		Transform parent,
		string label,
		Sprite icon,
		Action onClick,
		float width,
		float height = 24f,
		ScreenVariant variant = ScreenVariant.Neutral,
		bool flexWidth = false,
		float fontSize = 11f
	) => ScreenButtonBuilder.CreateIconLabelButton(parent, label, icon, onClick, width: width, height: height, fontSize: fontSize, variant: variant, flexWidth: flexWidth);

	/// <summary>Updates the displayed label on a UIKit button.</summary>
	public static void SetBtnLabel(Button btn, string label) => ScreenButtonBuilder.SetLabel(btn, label);

	/// <summary>Toggles the active segmented highlight state on a UIKit button.</summary>
	public static void SetBtnActive(Button btn, bool active) => ScreenButtonBuilder.SetSegmentedActive(btn, active);

	/// <summary>Sets the visual variant on a UIKit button.</summary>
	public static void SetBtnVariant(Button btn, ScreenVariant variant) => ScreenButtonBuilder.SetVariant(btn, variant);

	/// <summary>
	/// Formats a VFS filename with its trailing extension (such as <c>.md</c> or <c>.ic10</c>)
	/// rendered in muted text while safely escaping any rich-text characters.
	/// </summary>
	public static string FormatFileName(string name, bool isDirectory = false, bool selected = false) {
		if (string.IsNullOrEmpty(name)) {
			return string.Empty;
		}
		int dot = isDirectory ? -1 : name.LastIndexOf('.');
		if (dot <= 0 || dot >= name.Length - 1) {
			return UiTextFormatter.EscapeRichText(name);
		}
		string stem = UiTextFormatter.EscapeRichText(name.Substring(0, dot));
		string ext = UiTextFormatter.EscapeRichText(name.Substring(dot));
		string extHex = selected ? "686E78" : ColorUtility.ToHtmlStringRGB(ScreenTheme.TextMuted);
		return $"{stem}<color=#{extHex}>{ext}</color>";
	}

	/// <summary>Creates a selectable list row button with an optional left icon and right-aligned tag.</summary>
	public static Button CreateListRow(
		Transform parent,
		string label,
		Action onClick,
		string rightTag = null,
		bool selected = false,
		float height = 26f,
		Sprite icon = null,
		Color? iconColor = null
	) {
		Button row = icon != null
			? ScreenListBuilder.CreateItem(parent, label, icon, onClick, selected: selected, height: height, iconColor: iconColor, fontSize: 12f)
			: ScreenListBuilder.CreateItem(parent, label, onClick, selected: selected, height: height, fontSize: 12f);
		if (!string.IsNullOrEmpty(rightTag)) {
			ScreenListBuilder.AttachRightTag(row, rightTag, selected, tagWidth: 68f, color: selected ? ScreenTheme.TextDark : ScreenTheme.TextMuted);
		}
		return row;
	}

	/// <summary>Creates a scrollable list container for desktop or handheld screens.</summary>
	public static (ScrollRect Scroll, RectTransform Content, GameObject Wrapper) CreateScrollList(
		Transform parent,
		float height = -1f,
		bool showStepButtons = false,
		float itemSpacing = 2f,
		bool lcdBackdrop = false,
		bool showFrame = true
	) {
		var (scroll, content, _, _) = ScreenListBuilder.Create(
			parent,
			height: height,
			showFrame: showFrame,
			autoHideStepButtons: showStepButtons,
			showStepButtons: showStepButtons,
			itemSpacing: itemSpacing,
			lcdBackdrop: lcdBackdrop
		);
		return (scroll, content, scroll.transform.parent.gameObject);
	}

	/// <summary>Creates a single-line or multi-line inline input field configured with layout flexibility.</summary>
	public static ScreenInlineInput CreateInput(
		Transform parent,
		string placeholder,
		string initial,
		Action<string> onSubmitted = null,
		Action<string> onChanged = null,
		float height = 26f,
		float fontSize = 12f,
		bool unlockCursor = false,
		Func<bool> focusValidator = null,
		bool multiLine = false,
		bool markdown = false
	) {
		ScreenInlineInput inp = ScreenInputBuilder.CreateInlineInput(
			parent,
			placeholder: placeholder,
			initialValue: initial,
			onValueChanged: onChanged,
			onSubmitted: onSubmitted,
			height: height,
			fontSize: fontSize,
			unlockCursorWhenFocused: unlockCursor,
			focusValidator: focusValidator,
			multiLine: multiLine,
			markdown: markdown,
			showScrollbar: multiLine
		);
		LayoutElement le = inp.GetComponent<LayoutElement>();
		if (multiLine && height < 0f) le.flexibleHeight = 1f;
		else le.flexibleWidth = 1f;
		return inp;
	}

	/// <summary>Destroys all immediate child GameObjects of <paramref name="parent"/>.</summary>
	public static void ClearChildren(Transform parent) => UiPrimitives.ClearChildren(parent);

	public static bool HandleTabletScroll(ScrollRect scroll, Vector2 delta) =>
		ScreenListBuilder.HandleScrollDelta(scroll, delta);

	public static bool HandleEditScroll(ScreenInlineInput editor, ScrollRect checklistScroll, bool showChecklist, Vector2 delta) {
		if (delta == Vector2.zero) {
			return false;
		}
		if (showChecklist && (editor == null || !UiPrimitives.IsPointerOver(editor.transform as RectTransform))) {
			return ScreenListBuilder.HandleScrollDelta(checklistScroll, delta);
		}
		return ScreenInputBuilder.HandleScrollDelta(editor, delta);
	}
}
