# No More Dispenser Loops

Prevent duplicants from repeatedly picking up a dispenser's dropped debris to
refill Automatic Dispensers. Other errands and Auto-Sweepers are unaffected.

## Mods

- [No More Dispenser Loops](./NoMoreDispenserLoops/README.md)
- [Suit Networks](./SuitNetworks/README.md)
- [No Accidental Uprooting](./NoAccidentalUprooting/README.md)
- [Duplicant Footprints](./DuplicantFootprints/README.md)
- [Which Plant Died?](./WhichPlantDied/README.md)

## Install and use

1. Copy the entire `dist/NoMoreDispenserLoops/` folder to Klei's `mods/Local/`
   folder (create `Local` if needed). The DLL, `mod.yaml`, and `mod_info.yaml`
   must be directly inside `Local/NoMoreDispenserLoops/`.
2. Enable the mod in the game's Mods menu and restart.
3. Select a dispenser, expand **No More Dispenser Loops** at the bottom of its
   settings, and enable **Exclude Drop Tile** (off by default). The
   protected landing cell is highlighted while the dispenser is selected.
   Items selected in its filter are protected from dispenser deliveries.
   Items not selected can be collected by other dispensers, provided their
   filters accept them. Ordinary storage bins can collect items regardless of
   this protection. If protected cells overlap, each dispenser's filter and
   priority exception applies.
   When a bin haul includes a protected pile, conflicting dispenser deliveries
   are left out of that haul instead of preventing the bin from collecting it.

Optionally enable **Allow Higher-Priority Dispensers** on a source dispenser.
The game's mod options can disable this exception globally, hiding its
per-dispenser checkbox.
The mod is built against game build 764025 but has not been tested in-game;
back up your save.
When upgrading from an earlier build, remove the old mod folder, re-enable the
mod, and check its settings; the new ID and component name may reset them.

## Build and test

The Dev Container runs on x86-64 (`linux/amd64`) and includes .NET 8, Git,
GitHub CLI, SSH, SteamCMD, zsh, `zip`, and `unzip`. ARM hosts require Docker's
x86 emulation. Its integrated terminal uses zsh by default. Run **Dev
Containers: Rebuild Container** after changes to its configuration. Outside the
container, install the tools you need yourself.

After rebuilding, log into SteamCMD interactively:

```bash
steamcmd +login YOUR_USERNAME +quit
```

Complete the password and Steam Guard prompts in your terminal. SteamCMD stores
its session in `/opt/steamcmd/config/config.vdf`; treat it as a credential and
never commit it. The session is lost when the container is rebuilt.

Run format checks and tests locally with:

```bash
bash scripts/check.sh
```

Build with `ONI_MANAGED_DIR` set to your game's Managed directory, or use
reference assemblies in `lib/`. CI and releases prefer the tracked references
there and download pinned references as a fallback if they are missing. The
weekly **Update ONI libraries** workflow uses Refasmer to generate game
reference assemblies; other dependency DLLs are retained under their licenses.
Game reference assemblies contain stubs, not game implementations. DLLs in
`lib/` are not included in the built mod. Build with:

```bash
bash scripts/package.sh
```

The script creates `dist/NoMoreDispenserLoops/` and `dist/NoMoreDispenserLoops.zip`.
Both are ignored by Git. Tests use game stubs and do not verify in-game behavior.

## Releases

Pushes to `main` update a draft release. The **Dependabot Auto-merge** workflow
can also be run manually to check open Dependabot PRs; it merges only PRs with
successful checks and refreshes the draft notes after a merge. This does not
start a Dependabot scan.

To publish, first check out the `main` commit to be released and build locally
with DLLs in `lib/` or `ONI_MANAGED_DIR`. Install the GitHub CLI and
make sure the **Unreleased** draft exists. With a clean `main` checkout
matching the pushed GitHub branch, run:

```bash
bash scripts/release.sh
```
