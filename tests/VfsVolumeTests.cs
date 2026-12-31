// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using Bureaucracy.Core;
using Stationeers.ModKit;
using Stationeers.UiKit;
using Xunit;

namespace Bureaucracy.Tests;

public sealed class VfsVolumeTests {
	[Fact]
	public void PathHelperRejectsTraversalAndInvalidChars() {
		Assert.False(VfsPathHelper.TryNormalise("/docs/../secret.md", out _, out _));
		Assert.False(VfsPathHelper.TryNormalise("/docs/bad:name.md", out _, out _));
		Assert.True(VfsPathHelper.TryNormalise("docs\\notes.md", out string norm, out _));
		Assert.Equal("/docs/notes.md", norm);
		Assert.Equal("512 B", VfsPathHelper.FormatBytes(512));
		Assert.Equal("1.5 KB", VfsPathHelper.FormatBytes(1536));
	}

	[Fact]
	public void NestedDirectoriesCrudAndQuotaWork() {
		VfsVolume vol = new("pc_test", 1024);
		Assert.True(vol.CreateDirectory("/docs/ops").Ok);
		Assert.True(vol.WriteFile("/docs/ops/plan.md", "# Station Plan\n- [ ] Pressurise").Ok);
		Assert.True(vol.TryReadFile("/docs/ops/plan.md", out string body));
		Assert.Contains("Pressurise", body);

		// Quota exceeded should fail without corrupting existing files.
		VfsResult big = vol.WriteFile("/docs/huge.txt", new string('A', 2000));
		Assert.False(big.Ok);
		Assert.True(vol.TryReadFile("/docs/ops/plan.md", out _));

		// Move and copy to another drive.
		Assert.True(vol.Move("/docs/ops/plan.md", "/docs/plan.md").Ok);
		VfsVolume disk = new("disk_test", VfsQuotas.DataDiskBytes);
		Assert.True(vol.CopyFileTo("/docs/plan.md", disk, "/plan.md").Ok);
		Assert.True(disk.TryReadFile("/plan.md", out string copied));
		Assert.Equal(body, copied);

		// Recursive delete frees space.
		Assert.True(vol.Delete("/docs").Ok);
		Assert.Equal(0, vol.UsedBytes);
	}

	[Fact]
	public void SerialiseRoundTripPreservesFilesAndFolders() {
		VfsVolume vol = new("pc_rt", VfsQuotas.PcInternalBytes);
		vol.CreateDirectory("/empty");
		vol.WriteFile("/code/airlock.ic10", "alias door d0\n# line | pipe \\ slash");
		string wire = vol.Serialise();

		VfsVolume restored = VfsVolume.Deserialise(wire, "fallback", VfsQuotas.PcInternalBytes);
		Assert.Equal("pc_rt", restored.VolumeId);
		Assert.True(restored.TryReadFile("/code/airlock.ic10", out string code));
		Assert.Equal("alias door d0\n# line | pipe \\ slash", code);
		VfsDirectoryListing root = restored.ListDirectory("/");
		Assert.Equal(2, root.Entries.Count);
	}

	[Fact]
	public void ResolveFilePathAppendsDefaultExtensionAndValidates() {
		Assert.True(VfsPathHelper.TryResolveFilePath("plan", ".md", "/notes", out string p1, out _));
		Assert.Equal("/notes/plan.md", p1);

		Assert.True(VfsPathHelper.TryResolveFilePath("/custom/airlock.ic10", ".ic10", "/code", out string p2, out _));
		Assert.Equal("/custom/airlock.ic10", p2);

		Assert.False(VfsPathHelper.TryResolveFilePath("../escape.md", ".md", "/notes", out _, out _));
		Assert.False(VfsPathHelper.TryResolveFilePath("   ", ".md", "/notes", out _, out _));
	}

	[Fact]
	public void VolumeRejectsFileAncestorCollisionsAndHandlesBom() {
		VfsVolume vol = new("pc_edge", 4096);
		Assert.True(vol.WriteFile("/docs", "plain file").Ok);
		Assert.False(vol.CreateDirectory("/docs/sub").Ok);
		Assert.False(vol.WriteFile("/docs/sub/note.md", "hi").Ok);

		Assert.True(vol.CreateDirectory("/real").Ok);
		int revAfterFirst = vol.Revision;
		Assert.True(vol.CreateDirectory("/real").Ok);
		Assert.Equal(revAfterFirst, vol.Revision);

		// UTF-8 BOM prefix and duplicate file entries must not corrupt header or UsedBytes.
		string bomPayload = "\uFEFFBVFS1|pc_bom|4096|3\nF|/a.txt|0|hello\nF|/a.txt|0|hi\n";
		VfsVolume restored = VfsVolume.Deserialise(bomPayload, "fallback", 4096);
		Assert.Equal("pc_bom", restored.VolumeId);
		Assert.Equal(2, restored.UsedBytes);
		Assert.True(restored.TryReadFile("/a.txt", out string body));
		Assert.Equal("hi", body);
	}

	[Fact]
	public void AuthoritativeQuotaResolutionValidatesInputs() {
		Assert.True(VfsQuotas.TryResolveForVolumeId("pc_0123456789", out int pcQuota));
		Assert.Equal(VfsQuotas.PcInternalBytes, pcQuota);

		Assert.True(VfsQuotas.TryResolveForVolumeId("disk_abcdef0123", out int diskQuota));
		Assert.Equal(VfsQuotas.DataDiskBytes, diskQuota);

		Assert.True(VfsQuotas.TryResolveForVolumeId("nb_fedcba9876", out int nbQuota));
		Assert.Equal(VfsQuotas.NotebookCartridgeBytes, nbQuota);

		Assert.False(VfsQuotas.TryResolveForVolumeId("unknown_123", out _));
		Assert.False(VfsQuotas.TryResolveForVolumeId("pc_../escape", out _));
		Assert.False(VfsQuotas.TryResolveForVolumeId("", out _));
		Assert.False(VfsQuotas.TryResolveForVolumeId("pc_" + new string('a', 80), out _));
	}

	[Fact]
	public void MarkdownChecklistParsesAndTogglesCleanly() {
		string doc = "# Checklist\n- [ ] Pressurise airlock\n  - [X] Check filters\n* [ ] Refill oxygen\nPlain line";
		List<MarkdownChecklistItem> items = UiTextFormatter.ParseChecklistItems(doc);
		Assert.Equal(3, items.Count);
		Assert.Equal(1, items[0].LineIndex);
		Assert.False(items[0].IsChecked);
		Assert.Equal("Pressurise airlock", items[0].Text);
		Assert.True(items[1].IsChecked);
		Assert.Equal("Check filters", items[1].Text);
		Assert.False(items[2].IsChecked);

		string toggled = UiTextFormatter.ToggleChecklistLine(doc, 1);
		Assert.Contains("- [x] Pressurise airlock", toggled);

		string untoggled = UiTextFormatter.ToggleChecklistLine(toggled, 2);
		Assert.Contains("  - [ ] Check filters", untoggled);

		// Non-checklist line and out-of-range index leave text untouched.
		Assert.Equal(untoggled, UiTextFormatter.ToggleChecklistLine(untoggled, 0));
		Assert.Equal(untoggled, UiTextFormatter.ToggleChecklistLine(untoggled, 99));
	}
}
