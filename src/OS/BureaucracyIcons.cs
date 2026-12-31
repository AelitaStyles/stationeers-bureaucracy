// Copyright (c) 2026 Aelita Styles
// SPDX-License-Identifier: MIT

using Stationeers.PrefabKit;
using UnityEngine;

namespace Bureaucracy.OS;

/// <summary>
/// Embedded monochrome Pictogrammers Material Design Icon sprites for Bureaucracy's PC OS
/// and Tablet cartridges, backed by <see cref="EmbeddedAssetPack.LoadMonochromeIconSprite"/>.
/// </summary>
internal static class BureaucracyIcons {
	private static readonly EmbeddedAssetPack Pack = new(typeof(BureaucracyIcons).Assembly, "Bureaucracy.Assets.Icons.");

	public static Sprite HomeOutline => Get("Icon_MdiHomeOutline.png");
	public static Sprite Close => Get("Icon_MdiClose.png");
	public static Sprite FolderOpen => Get("Icon_MdiFolderOpen.png");
	public static Sprite Folder => Get("Icon_MdiFolder.png");
	public static Sprite FolderPlus => Get("Icon_MdiFolderPlusOutline.png");
	public static Sprite CodeBraces => Get("Icon_MdiCodeBraces.png");
	public static Sprite NotebookEdit => Get("Icon_MdiNotebookEditOutline.png");
	public static Sprite Calculator => Get("Icon_MdiCalculatorVariant.png");
	public static Sprite BookOpen => Get("Icon_MdiBookOpenVariant.png");
	public static Sprite Console => Get("Icon_MdiConsole.png");
	public static Sprite Radio => Get("Icon_MdiRadioHandheld.png");
	public static Sprite BroadcastRadio => Get("Icon_MdiBroadcastRadio.png");
	public static Sprite Television => Get("Icon_MdiTelevision.png");
	public static Sprite Harddisk => Get("Icon_MdiHarddisk.png");
	public static Sprite Floppy => Get("Icon_MdiFloppy.png");
	public static Sprite FileDocument => Get("Icon_MdiFileDocumentOutline.png");
	public static Sprite FileCode => Get("Icon_MdiFileCodeOutline.png");
	public static Sprite FilePlus => Get("Icon_MdiFilePlusOutline.png");
	public static Sprite ContentCopy => Get("Icon_MdiContentCopy.png");
	public static Sprite Pencil => Get("Icon_MdiPencilOutline.png");
	public static Sprite TrashCan => Get("Icon_MdiTrashCanOutline.png");
	public static Sprite ArrowUp => Get("Icon_MdiArrowUp.png");
	public static Sprite ArrowLeft => Get("Icon_MdiArrowLeft.png");
	public static Sprite OpenInApp => Get("Icon_MdiOpenInApp.png");
	public static Sprite ContentSave => Get("Icon_MdiContentSaveOutline.png");
	public static Sprite Checklist => Get("Icon_MdiFormatListChecks.png");
	public static Sprite Backspace => Get("Icon_MdiBackspaceOutline.png");
	public static Sprite History => Get("Icon_MdiHistory.png");
	public static Sprite DeleteSweep => Get("Icon_MdiDeleteSweepOutline.png");
	public static Sprite Send => Get("Icon_MdiSend.png");
	public static Sprite Chip => Get("Icon_MdiChip.png");

	/// <summary>Returns the canonical icon sprite for a PC OS application key.</summary>
	public static Sprite ForApp(string appId) => appId switch {
		PcAppIds.Files => FolderOpen,
		PcAppIds.Code => CodeBraces,
		PcAppIds.Notes => NotebookEdit,
		PcAppIds.Calc => Calculator,
		PcAppIds.Stationpedia => BookOpen,
		PcAppIds.Chat => Radio,
		PcAppIds.Terminal => Console,
		PcAppIds.Radio => BroadcastRadio,
		PcAppIds.Tv => Television,
		_ => HomeOutline
	};

	/// <summary>Returns the canonical icon sprite for a VFS file or directory entry.</summary>
	public static Sprite ForVfsEntry(bool isDirectory, string path) {
		if (isDirectory) return Folder;
		return Core.VfsPathHelper.GetExtension(path) switch {
			".ic10" => FileCode,
			_ => FileDocument
		};
	}

	/// <summary>Releases all cached embedded icon textures and sprites.</summary>
	public static void Reset() => Pack.Unload();

	private static Sprite Get(string fileName) =>
		Pack.LoadMonochromeIconSprite(fileName, tightCrop: false);
}
