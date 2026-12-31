// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Text;
using Assets.Scripts.Objects;
using Bureaucracy.Compat;
using Bureaucracy.Hardware;
using Bureaucracy.Networking;
using Stationeers.ModKit;
using Stationeers.ScreenKit;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bureaucracy.OS.Apps;

internal static class ChatLogFormatter {
	public static string FormatChatLog(List<PcChatEntry> log) {
		if (log == null || log.Count == 0) return string.Empty;
		StringBuilder sb = new(512);
		int start = Math.Max(0, log.Count - 24);
		for (int i = start; i < log.Count; i++) {
			PcChatEntry e = log[i];
			if (i > start) sb.Append('\n');
			sb.Append('[')
				.Append(FormatFreq(e.FrequencyDeciMHz))
				.Append("] ")
				.Append(UiTextFormatter.EscapeRichText(e.Callsign))
				.Append(": ")
				.Append(UiTextFormatter.EscapeRichText(e.Body));
		}
		return sb.ToString();
	}

	public static string FormatFreq(int deciMHz) =>
		UnitFormatting.FormatFrequencyMHz(deciMHz / 10.0);
}

internal sealed class ChatAppWidgets {
	public GameObject Root;
	public TextMeshProUGUI FreqLabel;
	public TextMeshProUGUI StatusLabel;
	public TextMeshProUGUI LogLabel;
	public ScreenInlineInput MsgInput;

	public static ChatAppWidgets Build(
		RectTransform stage,
		string initialFreq,
		Func<bool> isOperational,
		Action<int> onStepFreq,
		Action<string> onSendText
	) {
		ChatAppWidgets w = new() { Root = BureaucracyUiHelpers.CreatePage(stage, "ChatApp", spacing: 5f) };
		BuildTuner(w, initialFreq, onStepFreq);
		BuildLogAndInput(w, isOperational, onSendText);
		return w;
	}

	private static void BuildTuner(ChatAppWidgets w, string initialFreq, Action<int> onStepFreq) {
		RectTransform tunerPanel = ScreenBuilder.CreateFramedPanel(w.Root.transform, "TunerPanel", padding: 7, spacing: 4f);
		UiPrimitives.SetFixedHeight(tunerPanel.GetComponent<LayoutElement>(), 58f, flexibleWidth: 1f);

		GameObject headerRow = BureaucracyUiHelpers.CreateRow(tunerPanel, "RadioHeader", height: 16f, spacing: 5f);
		UiPrimitives.CreateInlineIcon(headerRow.transform, "RadioIcon", BureaucracyIcons.Radio, 13f, ScreenTheme.TextMuted);
		BureaucracyUiHelpers.CreateLabel(headerRow.transform, "VHF RADIO", 10.5f, muted: true, bold: true);
		w.StatusLabel = BureaucracyUiHelpers.CreateLabel(headerRow.transform, string.Empty, 10.5f, muted: true, flexWidth: true);
		w.StatusLabel.alignment = TextAlignmentOptions.MidlineRight;

		GameObject freqRow = BureaucracyUiHelpers.CreateRow(tunerPanel, "FreqRow", height: 24f, spacing: 4f);
		BureaucracyUiHelpers.CreateBtn(freqRow.transform, "-1", () => onStepFreq(-10), width: 34f, height: 23f);
		BureaucracyUiHelpers.CreateBtn(freqRow.transform, "-0.1", () => onStepFreq(-1), width: 38f, height: 23f);

		GameObject freqWell = ScreenLayoutBuilder.CreateLcdWell(freqRow.transform, "FreqLcd", height: 23f, padX: 8, padY: 1, spacing: 0f);
		w.FreqLabel = BureaucracyUiHelpers.CreateLabel(freqWell.transform, initialFreq, 13f, bold: true, flexWidth: true);
		w.FreqLabel.alignment = TextAlignmentOptions.Center;

		BureaucracyUiHelpers.CreateBtn(freqRow.transform, "+0.1", () => onStepFreq(1), width: 38f, height: 23f);
		BureaucracyUiHelpers.CreateBtn(freqRow.transform, "+1", () => onStepFreq(10), width: 34f, height: 23f);
	}

	private static void BuildLogAndInput(ChatAppWidgets w, Func<bool> isOperational, Action<string> onSendText) {
		(_, RectTransform logContent, _) = BureaucracyUiHelpers.CreateScrollList(w.Root.transform, height: -1f, showStepButtons: false, lcdBackdrop: true);

		w.LogLabel = ScreenDisplayBuilder.CreateWrappedText(logContent, "No VHF transmissions received.", ScreenTheme.TextMuted, 11.5f);
		w.LogLabel.lineSpacing = 8f;

		GameObject inputRow = BureaucracyUiHelpers.CreateRow(w.Root.transform, "SendRow", height: 26f, spacing: 5f);
		w.MsgInput = BureaucracyUiHelpers.CreateInput(inputRow.transform, "Transmit message...", string.Empty, onSubmitted: onSendText, height: 25f, focusValidator: isOperational);
		BureaucracyUiHelpers.CreateIconLabelBtn(inputRow.transform, "TX", BureaucracyIcons.Send, () => onSendText(w.MsgInput.Value), width: 58f, height: 25f, variant: ScreenVariant.Accent);
	}
}

/// <summary>
/// Optional Loud &amp; Clear VHF Radio Chat application for viewing and transmitting VHF text messages.
/// </summary>
internal sealed class ChatAppView : IPcAppView {
	private readonly PcOsContext _ctx;
	private readonly ChatAppWidgets _ui;
	private int _lastChatRevision = -1;
	private int _lastFreqDeciMHz;
	private float _nextStatusRefresh;

	public string AppId => PcAppIds.Chat;
	public string Title => "Chat";
	public GameObject Root => _ui.Root;

	public ChatAppView(RectTransform stage, PcOsContext ctx) {
		_ctx = ctx;
		_ui = ChatAppWidgets.Build(
			stage,
			ChatLogFormatter.FormatFreq(ctx.Board.CommsFrequencyDeciMHz),
			ctx.IsOperational,
			StepFreq,
			SendMessage
		);
		_lastFreqDeciMHz = ctx.Board.CommsFrequencyDeciMHz;
		Refresh();
	}

	public void Refresh() {
		if (_ctx.Board.CommsFrequencyDeciMHz != _lastFreqDeciMHz) {
			_lastFreqDeciMHz = _ctx.Board.CommsFrequencyDeciMHz;
			_ui.FreqLabel.text = ChatLogFormatter.FormatFreq(_lastFreqDeciMHz);
		}
		if (Time.unscaledTime >= _nextStatusRefresh) {
			_nextStatusRefresh = Time.unscaledTime + 1.5f;
			_ui.StatusLabel.text = LoudAndClearCompat.GetTerminalStatus(_ctx.Board.ReferenceId);
		}
		RefreshChatLog();
	}

	public void OnDeactivated() => _ui.MsgInput?.Blur();
	public void OnViewportResized(Vector2 virtualSize) { }
	public void OpenFile(string volumeId, int quotaBytes, string path) { }
	public void Dispose() { }

	private void StepFreq(int deltaDeciMHz) {
		int clamped = Math.Max(1300, Math.Min(1740, _ctx.Board.CommsFrequencyDeciMHz + deltaDeciMHz));
		BureaucracyNetwork.RequestCommsFrequency(_ctx.Board.ReferenceId, clamped);
		_lastFreqDeciMHz = _ctx.Board.CommsFrequencyDeciMHz;
		_ui.FreqLabel.text = ChatLogFormatter.FormatFreq(_lastFreqDeciMHz);
	}

	private void SendMessage(string body) {
		if (string.IsNullOrWhiteSpace(body)) return;
		LoudAndClearCompat.SendFromTerminal(_ctx.Board.ReferenceId, ResolveCallsign(), _ctx.Board.CommsFrequencyDeciMHz, body.Trim());
		_ui.MsgInput.SetValue(string.Empty);
	}

	private void RefreshChatLog() {
		int rev = _ctx.Board.ChatRevision;
		if (rev == _lastChatRevision) return;
		_lastChatRevision = rev;
		string formatted = ChatLogFormatter.FormatChatLog(_ctx.Board.SnapshotChatLog());
		bool hasLog = !string.IsNullOrEmpty(formatted);
		_ui.LogLabel.color = hasLog ? ScreenTheme.TextPrimary : ScreenTheme.TextMuted;
		_ui.LogLabel.text = hasLog ? formatted : "No VHF transmissions received.";
	}

	private string ResolveCallsign() =>
		ScreenBuilder.GetCustomThingTitle(_ctx.Board.ParentComputer as Thing) ?? "PC-TERM";
}
