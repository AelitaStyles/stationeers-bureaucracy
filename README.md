# Bureaucracy

PC Motherboard, formatted Data Disk storage, and Notebook/Calculator Tablet Cartridges for Stationeers.

## Components
- **MotherboardPC**: Desktop Computer and Laptop motherboard. Tier 2 Electronics Printer (`Gold`, `Silicon`, `Electrum`, `Inconel`, `Astroloy`). Elite tinted PCB.
- **Formatted Data Disks**: Format vanilla `ItemDataDisk` items in-OS into 128 KB removable storage (`D:`) or unformat back to standard config disks.
- **Storage & Sync**: Per-volume sidecar files under `<WorldDir>/bureaucracy/` (outside `world.xml`). Clients upload writes to host and lazy-load listings and file bodies on demand.
- **PC Apps**: Files, IC10 Code Editor (Delightful Diegetics), Markdown Notes with checklists, Formula Spreadsheets, Engineer Calculator (`PV = nRT`, conversions, base converter, `HASH`), Stationpedia, and optional Loud & Clear VHF Chat with 1200-baud packet-radio file transfer. Optional 4-digit PIN lock.
- **Tablet Cartridges**: Tier 1 `CartridgeNotebook` (64 KB Markdown binder) and `CartridgeCalculator` (Standard + Scientific). Untinted vanilla PCB.

## Dependencies
- StationeersLaunchPad, BepInEx
- Delightful Diegetics (required)
- Loud & Clear (optional)
