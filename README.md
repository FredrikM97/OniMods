# No More Dispenser Loops

Prevent duplicants from repeatedly picking up a dispenser's dropped debris to
refill Automatic Dispensers. Other errands and Auto-Sweepers are unaffected.

## Mods

- [No More Dispenser Loops](./NoMoreDispenserLoops/README.md)
- [Suit Networks](./SuitNetworks/README.md)
- [No Accidental Uprooting](./NoAccidentalUprooting/README.md)
- [Duplicant Footprints](./DuplicantFootprints/README.md)
- [Which Plant Died?](./WhichPlantDied/README.md)

## Build and test

In the dev container, download the ONI assemblies using a Steam account:

```bash
bash scripts/download-oni-local.sh
```

Builds use the downloaded assemblies or fall back to `lib/`. Set
`ONI_MANAGED_DIR` to use another Managed directory. Build packages or run checks:

```bash
bash scripts/package.sh  # ZIPs in dist/
bash scripts/check.sh    # formatting and tests
```

## Releases

Pushes to `main` update a draft release. The **Dependabot Auto-merge** workflow
can also be run manually to check open Dependabot PRs; it merges only PRs with
successful checks and refreshes the draft notes after a merge. This does not
start a Dependabot scan.

To publish, first check out the `main` commit to be released and build locally
with local assemblies, DLLs in `lib/`, or `ONI_MANAGED_DIR`. Install the GitHub CLI and
make sure the **Unreleased** draft exists. With a clean `main` checkout
matching the pushed GitHub branch, run:

```bash
bash scripts/release.sh
```
