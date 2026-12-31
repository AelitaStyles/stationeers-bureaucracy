# Bureaucracy Agent Notes

## Layout
- `src/Core/`: Pure C# VFS (`VfsModels`, `VfsPathHelper`, `VfsVolume`), `MarkdownChecklistHelper`, and Calculator (`CalculatorEngine`, `EngineerTools`). Linked directly into `tests/Bureaucracy.Tests.csproj` alongside `NetworkChunkBuffer` and `StationeersHash` from `stationeers-modkit`.
- `src/Storage/`: Sidecar world storage (`SidecarWorldStore`, `DataDiskRegistry`) stored under `<WorldDir>/bureaucracy/` (never in `world.xml`), plus client-side lazy-load cache (`VfsClientCache`).
- `src/Networking/`: `LaunchPadBooster` sync (`BureaucracyNetwork`, `VfsMessages`). Uploads writes to server; clients lazy-load listings and file bodies on demand.
- `src/Hardware/` & `src/Prefabs/`: `PcMotherboard` (`MotherboardPC` and contraband `MotherboardPCModded`, Tier 2 superalloys), `NotebookCartridge` (`CartridgeNotebook`), `CalculatorCartridge` (`CartridgeCalculator`), `BureaucracyStationpediaRegistrar` (`Recatek Workstations`), and `BureaucracyPatches`.
- `src/OS/` & `src/OS/Apps/`: `PcBoardAdapter`, `PcOsContext`, `PcOsShell`, `PcOsShellChrome`, `BureaucracyUiHelpers`, `CalculatorKeypadPanel`, and apps (`FilesAppView`, `NotesAppView`, `CalculatorAppView`, `CodeEditorAppView`, `StationpediaAppView`, `ChatAppView`, `TerminalAppView`, `CozyMediaAppViews`).
- `src/Cartridges/`: `NotebookCartridgeAdapter` (interactive Markdown checklists) and `CalculatorCartridgeAdapter`.
- `src/Compat/`: Soft reflection bridges `LoudAndClearCompat` (VHF radio chat), `Vt10Compat` (VT10 IC10 serial terminal), and `CozyLivingCompat` (contraband printer gating and orbital Radio/TV).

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
