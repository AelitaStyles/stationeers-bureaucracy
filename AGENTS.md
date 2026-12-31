# Bureaucracy Agent Notes

## Layout
- `src/Core/`: Pure C# VFS (`VfsModels`, `VfsPathHelper`, `VfsVolume`), `MarkdownChecklistHelper`, and Calculator (`CalculatorEngine`, `EngineerTools`). Linked directly into `tests/Bureaucracy.Tests.csproj` alongside `NetworkChunkBuffer` and `StationeersHash` from `stationeers-modkit`.
- `src/Storage/`: Sidecar world storage (`SidecarWorldStore`, `DataDiskRegistry`) stored under `<WorldDir>/bureaucracy/` (never in `world.xml`), plus client-side lazy-load cache (`VfsClientCache`).
- `src/Networking/`: `LaunchPadBooster` sync (`BureaucracyNetwork`, `VfsMessages`). Uploads writes to server; clients lazy-load listings and file bodies on demand.
- `src/Hardware/` & `src/Prefabs/`: `PcMotherboard` (`MotherboardPC`, elite tinted PCB, Tier 2 superalloys), `NotebookCartridge` (`CartridgeNotebook`, untinted), `CalculatorCartridge` (`CartridgeCalculator`, untinted), `BureaucracyStationpediaRegistrar`, and `BureaucracyPatches`.
- `src/OS/` & `src/OS/Apps/`: `PcBoardAdapter`, `PcOsContext`, `PcOsShell`, `PcOsShellChrome`, `BureaucracyUiHelpers`, `CalculatorKeypadPanel`, and apps (`FilesAppView`, `NotesAppView`, `CalculatorAppView`, `CodeEditorAppView`, `StationpediaAppView`, `ChatAppView`, `TerminalAppView`).
- `src/Cartridges/`: `NotebookCartridgeAdapter` (with interactive Markdown checklist toggles) and `CalculatorCartridgeAdapter`.
- `src/Compat/`: `LoudAndClearCompat` soft reflection bridge for optional VHF radio chat, and `Vt10Compat` soft reflection bridge for optional VT10 IC10 serial terminal hosting and embedded views.

## Build & Deploy
- `net48`, `LangVersion latest`, `Krafs.Publicizer` (`CS0436` suppressed). Imports `stationeers-modkit`, `stationeers-prefabkit`, `stationeers-uikit`. Hard dependency on `DelightfulDiegetics`.
- Build: `dotnet build Bureaucracy.csproj -c Release` (0 warnings, 0 errors).
- Test & deploy: `./build.sh`.

## Invariants
- Register all `*SaveData` types via `BoosterMod.AddSaveDataType<T>()` in `Awake()`.
- Never store VFS file bodies in `world.xml`; keep `*SaveData` metadata-only.
- Guard visuals, thumbnails, Stationpedia guide registration, and UI with `!GameManager.IsBatchMode`.
- Fully qualify `UnityEngine.UI.Mask`.
- Tabs, file-scoped namespace `Bureaucracy`, MIT header, concise XML `<summary>` docs on public APIs and non-obvious types only, British English.
