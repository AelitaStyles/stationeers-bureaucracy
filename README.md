# Bureaucracy

Workstation OS (`rOS`), formatted Data Disk storage, and Notebook/Calculator Tablet Cartridges for Stationeers.

## Hardware
- **MotherboardPC**: Desktop Computer and Laptop motherboard. Tier 2 Electronics Printer (`Gold`, `Silicon`, `Electrum`, `Inconel`, `Astroloy`). 512 KB internal storage (`C:`).
- **MotherboardPCModded**: Contraband-flashed variant (requires Cozy Living) adding orbital Radio and TV apps on desktop Computers wired to Passive Speakers and a locked Satellite Dish.
- **Formatted Data Disks**: Format vanilla `ItemDataDisk` items into 128 KB removable drives (`D:`). Formatted disks bypass Console config mode until unformatted.
- **CartridgeNotebook / CartridgeCalculator**: Tier 1 Electronics Printer Tablet cartridges (64 KB Markdown/checklist binder; standard/scientific calculator).

## Apps
- **Files**: Nested directory browser for `C:` and `D:`, previews, drive copy, and disk formatting.
- **Code**: IC10 editor with `C:`/`D:` script storage and export to local or cabled IC housings.
- **Notes**: Markdown notes with interactive checklists (`- [ ]` / `- [x]`).
- **Calculator**: Standard/scientific evaluator, Stationeers unit conversions, `PV = nRT` solver, 64-bit base converter, and `HASH("...")` lookup.
- **Stationpedia**: Built-in reference browser.
- **Optional**: VHF Chat (Loud & Clear), 40x14 IC10 serial terminal (VT10, desktop Computers), orbital Radio/TV (Cozy Living, `MotherboardPCModded` on desktop Computers).

## Storage & Sync
- Per-volume sidecar files under `<WorldDir>/bureaucracy/` (outside `world.xml`; `*SaveData` holds metadata only).
- Clients upload writes to the host and lazy-load listings and file bodies on demand.
- Stationpedia guide registered under `Recatek Workstations`.

## Dependencies
- StationeersLaunchPad, BepInEx
- Delightful Diegetics (required)
- VT10, Cozy Living, Loud & Clear (optional)

## Building & Testing

```bash
./build.sh --no-deploy
dotnet test tests/Bureaucracy.Tests.csproj -c Release
```
