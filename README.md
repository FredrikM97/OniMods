# No More Dispenser Loops

Prevent duplicants from repeatedly picking up a dispenser's dropped debris to
refill Automatic Dispensers. Other errands and Auto-Sweepers are unaffected.

## Mods

- [No More Dispenser Loops](./NoMoreDispenserLoops/README.md)
- [Suit Networks](./SuitNetworks/README.md)
- [Suit Dock Resupply](./SuitDockResupply/README.md)
- [No Accidental Uprooting](./NoAccidentalUprooting/README.md)
- [Duplicant Footprints](./DuplicantFootprints/README.md)
- [Duplicant Priority Groups](./DuplicantPriorityGroups/README.md)
- [Which Plant Died?](./WhichPlantDied/README.md)
- [Solar Panel Auto Clearing](./SolarPanelAutoClearing/README.md)
- [Building Auto Clearing](./BuildingAutoClearing/README.md)
- [Auto Printerceptor](./AutoPrinterceptor/README.md)
- [Machine Recipe Priority](./MachineRecipePriority/README.md)
- [Liquid Mass Guard](./LiquidMassGuard/README.md)
- [Auto Filling Critter Dropoffs](./AutoFillingCritterDropoffs/README.md)
- [Transit Tube Overlay (Fixed)](./transitTubeOverlayFixed/README.md)
- [Mod Menu Override](./ModMenuOverride/README.md)

## Build and test

In the dev container, download the ONI assemblies using a Steam account:

```bash
python3 scripts/download_oni_local.py
```

Builds use the downloaded assemblies or fall back to `lib/`. Set
`ONI_MANAGED_DIR` to use another Managed directory. Build packages or run checks:

```bash
python3 scripts/package.py  # mod-named folders in dist/
python3 .github/scripts/check.py  # formatting and tests
python3 scripts/render_ui.py  # UI previews; see tests/Shared/README.md
```
