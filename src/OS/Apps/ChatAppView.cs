// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Assets.Scripts.Objects.Electrical;
using Bureaucracy.Compat;
using Bureaucracy.Core;
using Bureaucracy.Hardware;
using Bureaucracy.Networking;
using Stationeers.UiKit;
using TMPro;
using UnityEngine;

namespace Bureaucracy.OS.Apps;

/// <summary>Builds the UI hierarchy for <see cref="ChatAppView"/>.</summary>
internal sealed class ChatAppWidgets {
	public GameObject Root;
	public TextMeshProUGUI FreqLabel;
	public TextMeshProUGUI StatusLabel;
	public TextMeshProUGUI LogLabel;
	public ScreenInlineInput MsgInput;
	public GameObject OfferBanner;
	public TextMeshProUGUI OfferText;
	public GameObject TransferBanner;
	public TextMeshProUGUI TransferText;
	public UnityEngine.UI.Button TransferCancelBtn;

	public static ChatAppWidgets Build(
		RectTransform stage,
		string initialFreq,
		Func<bool> isOperational,
		Action<int> onStepFreq,
		Action onSendFile,
		Action onAccept,
		Action onDecline,
		Action onCancel,
		Action<string> onSendText
	) {
		ChatAppWidgets w = new() { Root = BureaucracyUiHelpers.CreatePage(stage, "ChatApp") };
		GameObject freqRow = BureaucracyUiHelpers.CreateRow(w.Root.transform, "FreqRow", height: 26f);
		BureaucracyUiHelpers.CreateBtn(freqRow.transform, "-1", () => onStepFreq(-10), width: 32f);
		BureaucracyUiHelpers.CreateBtn(freqRow.transform, "-.1", () => onStepFreq(-1), width: 34f);
		w.FreqLabel = BureaucracyUiHelpers.CreateLabel(freqRow.transform, initialFreq, 13f, accent: true, bold: true, flexWidth: true);
		w.FreqLabel.alignment = TextAlignmentOptions.Center;
		BureaucracyUiHelpers.CreateBtn(freqRow.transform, "+.1", () => onStepFreq(1), width: 34f);
		BureaucracyUiHelpers.CreateBtn(freqRow.transform, "+1", () => onStepFreq(10), width: 32f);
		BureaucracyUiHelpers.CreateBtn(freqRow.transform, "Send File", onSendFile, width: 72f);

		w.StatusLabel = BureaucracyUiHelpers.CreateLabel(w.Root.transform, string.Empty, 11f, muted: true);

		w.OfferBanner = BureaucracyUiHelpers.CreateRow(w.Root.transform, "OfferBanner", height: 28f);
		w.OfferText = BureaucracyUiHelpers.CreateLabel(w.OfferBanner.transform, string.Empty, 11f, accent: true, bold: true, flexWidth: true);
		BureaucracyUiHelpers.CreateBtn(w.OfferBanner.transform, "Accept", onAccept, width: 56f);
		BureaucracyUiHelpers.CreateBtn(w.OfferBanner.transform, "Decline", onDecline, width: 58f);
		w.OfferBanner.SetActive(false);

		w.TransferBanner = BureaucracyUiHelpers.CreateRow(w.Root.transform, "TransferBanner", height: 26f);
		w.TransferText = BureaucracyUiHelpers.CreateLabel(w.TransferBanner.transform, string.Empty, 11f, flexWidth: true);
		w.TransferCancelBtn = BureaucracyUiHelpers.CreateBtn(w.TransferBanner.transform, "Cancel", onCancel, width: 54f, height: 22f);
		w.TransferBanner.SetActive(false);

		(_, RectTransform logContent, _) = BureaucracyUiHelpers.CreateScrollList(w.Root.transform);
		w.LogLabel = BureaucracyUiHelpers.CreateLabel(logContent, string.Empty, 11.5f);

		GameObject inputRow = BureaucracyUiHelpers.CreateRow(w.Root.transform, "SendRow", height: 28f);
		w.MsgInput = BureaucracyUiHelpers.CreateInput(inputRow.transform, "Message...", string.Empty, onSubmitted: onSendText, focusValidator: isOperational);
		BureaucracyUiHelpers.CreateBtn(inputRow.transform, "TX", () => onSendText(w.MsgInput.Value), width: 42f, height: 26f);
		return w;
	}

	/// <summary>Formats the most recent VHF chat entries for display in the scroll log.</summary>
	public static string FormatChatLog(List<PcChatEntry> log) {
		if (log == null || log.Count == 0) return string.Empty;
		StringBuilder sb = new(512);
		int start = Math.Max(0, log.Count - 16);
		for (int i = start; i < log.Count; i++) {
			PcChatEntry e = log[i];
			if (i > start) sb.Append('\n');
			sb.Append('[').Append(FormatFreq(e.FrequencyDeciMHz)).Append("] ").Append(e.Callsign).Append(": ").Append(e.Body);
		}
		return sb.ToString();
	}

	/// <summary>Formats a VHF frequency in tenths of a MHz.</summary>
	public static string FormatFreq(int deciMHz) =>
		string.Format(CultureInfo.InvariantCulture, "{0:0.0} MHz", deciMHz / 10.0);
}

/// <summary>
/// Soft-compat Loud &amp; Clear VHF Radio Chat application with painfully slow
/// 1200-baud packet-radio file transfer (<c>C:/inbox/</c> delivery).
/// </summary>
internal sealed class ChatAppView : IPcAppView {
	private readonly PcOsContext _ctx;
	private readonly ChatAppWidgets _ui;
	private int _lastChatRevision = -1;
	private int _lastFreqDeciMHz;
	private float _nextStatusRefresh;
	private volatile bool _transferDirty = true;

	public string AppId => PcAppIds.Chat;
	public string Title => "Chat";
	public GameObject Root => _ui.Root;

	public ChatAppView(RectTransform stage, PcOsContext ctx) {
		_ctx = ctx;
		_ui = ChatAppWidgets.Build(
			stage, ChatAppWidgets.FormatFreq(ctx.Board.CommsFrequencyDeciMHz), ctx.IsOperational,
			StepFreq, OnSendFileClicked, OnAcceptOffer, OnDeclineOffer, OnCancelTransfer, SendMessage);
		_lastFreqDeciMHz = ctx.Board.CommsFrequencyDeciMHz;
		RadioFileTransferService.OnTransferStateChanged += OnTransferChanged;
		Refresh();
	}

	public void Refresh() {
		if (_ctx.Board.CommsFrequencyDeciMHz != _lastFreqDeciMHz) {
			_lastFreqDeciMHz = _ctx.Board.CommsFrequencyDeciMHz;
			_ui.FreqLabel.text = ChatAppWidgets.FormatFreq(_lastFreqDeciMHz);
		}
		if (Time.unscaledTime >= _nextStatusRefresh) {
			_nextStatusRefresh = Time.unscaledTime + 1.5f;
			_ui.StatusLabel.text = LoudAndClearCompat.GetTerminalStatus(_ctx.Board.ReferenceId);
		}
		RefreshChatLog();
		if (_transferDirty) {
			_transferDirty = false;
			RefreshTransferBanners();
		}
	}

	public void OnDeactivated() => _ui.MsgInput?.Blur();
	public void OnViewportResized(Vector2 virtualSize) { }
	public void OpenFile(string volumeId, int quotaBytes, string path) { }

	public void Dispose() {
		RadioFileTransferService.OnTransferStateChanged -= OnTransferChanged;
	}

	private void OnTransferChanged(long motherboardId) {
		if (_ctx.Board != null && motherboardId == _ctx.Board.ReferenceId) {
			_transferDirty = true;
		}
	}

	private void StepFreq(int deltaDeciMHz) {
		int clamped = Math.Max(1300, Math.Min(1740, _ctx.Board.CommsFrequencyDeciMHz + deltaDeciMHz));
		BureaucracyNetwork.RequestCommsFrequency(_ctx.Board.ReferenceId, clamped);
		_lastFreqDeciMHz = _ctx.Board.CommsFrequencyDeciMHz;
		_ui.FreqLabel.text = ChatAppWidgets.FormatFreq(_lastFreqDeciMHz);
	}

	private void SendMessage(string body) {
		if (string.IsNullOrWhiteSpace(body)) return;
		LoudAndClearCompat.SendFromTerminal(_ctx.Board.ReferenceId, ResolveCallsign(), _ctx.Board.CommsFrequencyDeciMHz, body.Trim());
		_ui.MsgInput.SetValue(string.Empty);
	}

	private void OnSendFileClicked() {
		_ctx.PromptText("Send File", "/code/script.ic10", "/notes/untitled.md", raw => {
			if (!VfsPathHelper.TryNormalise(raw, out string path, out string err) || path == "/") {
				_ui.StatusLabel.text = string.IsNullOrEmpty(err) ? "Invalid file path." : err;
				return;
			}
			RadioFileTransferService.InitiateOffer(
				_ctx.Board.ReferenceId, ResolveCallsign(), _ctx.Board.CommsFrequencyDeciMHz,
				_ctx.Board.VolumeId, path);
		});
	}

	private void OnAcceptOffer() {
		PendingRadioOffer offer = RadioFileTransferService.GetPendingOffer(_ctx.Board.ReferenceId);
		if (offer != null) RadioFileTransferService.SendAction(offer.TransferId, _ctx.Board.ReferenceId, 1);
	}

	private void OnDeclineOffer() {
		PendingRadioOffer offer = RadioFileTransferService.GetPendingOffer(_ctx.Board.ReferenceId);
		if (offer != null) RadioFileTransferService.SendAction(offer.TransferId, _ctx.Board.ReferenceId, 2);
	}

	private void OnCancelTransfer() {
		RadioTransferStatus tx = RadioFileTransferService.GetStatus(_ctx.Board.ReferenceId);
		if (tx != null && tx.IsActive) RadioFileTransferService.SendAction(tx.TransferId, _ctx.Board.ReferenceId, 3);
	}

	private void RefreshChatLog() {
		int rev = _ctx.Board.ChatRevision;
		if (rev == _lastChatRevision) return;
		_lastChatRevision = rev;
		_ui.LogLabel.text = ChatAppWidgets.FormatChatLog(_ctx.Board.SnapshotChatLog());
	}

	private void RefreshTransferBanners() {
		PendingRadioOffer offer = RadioFileTransferService.GetPendingOffer(_ctx.Board.ReferenceId);
		_ui.OfferBanner.SetActive(offer != null);
		if (offer != null) {
			_ui.OfferText.text = $"RX Offer: {offer.FileName} ({RadioTransferModel.FormatBytes(offer.TotalBytes)}) from {offer.SenderCallsign}";
		}
		RadioTransferStatus tx = RadioFileTransferService.GetStatus(_ctx.Board.ReferenceId);
		bool showTx = tx != null && !string.IsNullOrEmpty(tx.StatusNote);
		_ui.TransferBanner.SetActive(showTx);
		if (showTx) {
			if (_ui.TransferCancelBtn != null) _ui.TransferCancelBtn.gameObject.SetActive(tx.IsActive);
			string dir = tx.IsSending ? "TX" : "RX";
			int pct = RadioTransferModel.ComputePercent(tx.BytesSent, tx.TotalBytes);
			_ui.TransferText.text = tx.IsActive ? $"{dir} {tx.FileName} ({pct}%) | {tx.StatusNote}" : $"{dir} {tx.FileName}: {tx.StatusNote}";
		}
	}

	private string ResolveCallsign() =>
		_ctx.Board.ParentComputer is Computer comp && !string.IsNullOrWhiteSpace(comp.CustomName) ? comp.CustomName : "PC-TERM";
}
