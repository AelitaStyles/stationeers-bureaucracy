// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

extern alias DD;

using Bureaucracy.Hardware;
using DD::DelightfulDiegetics.Api;
using UnityEngine;

namespace Bureaucracy.OS;

/// <summary>
/// Hosts <see cref="PcOsShell"/> inside Delightful Diegetics' <c>ConsoleBoardHost</c>
/// on <see cref="PcMotherboard"/> (<c>MotherboardPC</c>) for Computers and Laptops.
/// </summary>
public sealed class PcBoardAdapter : IDiegeticBoardCallbacks {
	private readonly PcMotherboard _pcBoard;
	private PcOsShell _shell;

	/// <summary>Creates a screen host callback bridge for <paramref name="board"/>.</summary>
	public PcBoardAdapter(PcMotherboard board) {
		_pcBoard = board;
	}

	/// <inheritdoc />
	public float LiveReferenceSize => 520f;

	/// <inheritdoc />
	public float RefreshInterval => 0.2f;

	/// <inheritdoc />
	public void BuildLiveScreen(RectTransform content) {
		_shell = new PcOsShell(_pcBoard, content);
	}

	/// <inheritdoc />
	public void RefreshLive() => _shell?.Refresh();

	/// <inheritdoc />
	public void OnViewportResized(Vector2 virtualSize) => _shell?.OnViewportResized(virtualSize);

	/// <inheritdoc />
	public void OnDeactivated() => _shell?.OnDeactivated();

	/// <inheritdoc />
	public void Dispose() {
		_shell?.Dispose();
		_shell = null;
	}
}
