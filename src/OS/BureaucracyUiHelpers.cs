// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS;

/// <summary>
/// Shared UIKit layout helpers for Bureaucracy OS apps and Tablet cartridges,
/// keeping individual view controllers lean and well below Roslyn coupling limits.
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
	public static TextMeshProUGUI CreateLabel(Transform parent, string text, float size, bool accent = false, bool muted = false, bool bold = false, bool flexWidth = false) {
		Color color = ResolveTextColor(accent, muted);
		TextMeshProUGUI lbl = UiPrimitives.CreateLabel(parent, text, size, color, bold ? FontStyles.Bold : FontStyles.Normal);
		if (flexWidth) {
			lbl.enableWordWrapping = false;
			lbl.overflowMode = TextOverflowModes.Ellipsis;
			lbl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
		}
		return lbl;
	}

	private static Color ResolveTextColor(bool accent, bool muted) {
		if (accent) return ScreenTheme.VariantAccent;
		return muted ? ScreenTheme.TextMuted : ScreenTheme.TextPrimary;
	}

	/// <summary>Creates a compact button with optional flexible horizontal sizing.</summary>
	public static Button CreateBtn(Transform parent, string label, Action onClick, float width, float height = 24f, bool flexWidth = false) {
		Button btn = ScreenButtonBuilder.CreateCompactButton(parent, label, onClick, width: width, height: height);
		if (flexWidth) {
			btn.GetComponent<LayoutElement>().flexibleWidth = 1f;
		}
		return btn;
	}

	/// <summary>Updates the displayed label on a UIKit button.</summary>
	public static void SetBtnLabel(Button btn, string label) => ScreenButtonBuilder.SetLabel(btn, label);

	/// <summary>Toggles the active segmented highlight state on a UIKit button.</summary>
	public static void SetBtnActive(Button btn, bool active) => ScreenButtonBuilder.SetSegmentedActive(btn, active);

	/// <summary>Creates a selectable list row button with an optional right-aligned tag.</summary>
	public static Button CreateListRow(Transform parent, string label, Action onClick, string rightTag = null, bool selected = false, float height = 26f) {
		Button row = ScreenListBuilder.CreateItem(parent, label, onClick, height: height);
		if (!string.IsNullOrEmpty(rightTag)) {
			ScreenListBuilder.AttachRightTag(row, rightTag, selected, color: ScreenTheme.TextMuted);
		}
		ScreenListBuilder.SetItemSelected(row, selected);
		return row;
	}

	/// <summary>Creates a framed scrollable list container that expands vertically when <paramref name="height"/> is negative.</summary>
	public static (ScrollRect Scroll, RectTransform Content, GameObject Wrapper) CreateScrollList(Transform parent, float height = -1f) {
		var (scroll, content, _, _) = ScreenListBuilder.Create(parent, height: height, showFrame: true, autoHideStepButtons: true);
		GameObject wrapper = scroll.transform.parent.gameObject;
		if (height < 0f) {
			wrapper.GetComponent<LayoutElement>().flexibleHeight = 1f;
		}
		return (scroll, content, wrapper);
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
	public static void ClearChildren(Transform parent) => UiPrimitives.DestroyChildren(parent);

	/// <summary>Applies mouse-wheel scroll deltas to a Tablet <see cref="ScrollRect"/>.</summary>
	public static bool HandleTabletScroll(ScrollRect scroll, Vector2 delta) =>
		ScreenListBuilder.HandleScrollDelta(scroll, delta);

	/// <summary>Shows a UIKit text prompt modal and invokes <paramref name="onSubmit"/> with trimmed non-empty input.</summary>
	public static void PromptText(string title, string placeholder, string initial, Action<string> onSubmit) =>
		BureaucracyModals.PromptText(title, placeholder, initial, onSubmit);

	/// <summary>Shows a UIKit confirmation modal for destructive actions.</summary>
	public static void PromptConfirm(string title, string body, string confirmLabel, Action onConfirm) =>
		BureaucracyModals.PromptConfirm(title, body, confirmLabel, onConfirm);
}

/// <summary>UIKit modal prompt helpers separated to keep widget builder coupling low.</summary>
internal static class BureaucracyModals {
	/// <summary>Displays a UIKit text input modal.</summary>
	public static void PromptText(string title, string placeholder, string initial, Action<string> onSubmit) {
		TextPromptModal.Show(
			title,
			initial ?? string.Empty,
			val => {
				if (!string.IsNullOrWhiteSpace(val)) onSubmit?.Invoke(val.Trim());
			},
			placeholder: placeholder
		);
	}

	/// <summary>Displays a UIKit two-button confirmation modal.</summary>
	public static void PromptConfirm(string title, string body, string confirmLabel, Action onConfirm) =>
		ConfirmModal.ShowConfirm(title, body, confirmLabel, onConfirm);
}
