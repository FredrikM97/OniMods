# Oxygen Not Included Mods

A repository for multiple Oxygen Not Included mods.

## Mods

- [No More Dispenser Loops](./NoMoreDispenserLoops/README.md)
- [Suit Networks](./SuitNetworks/README.md)
- [No Accidental Uprooting](./NoAccidentalUprooting/README.md)

## Releases

Each published package is named `<Mod>-<version>.zip`. The release workflow
uses the newest published package for each mod as its version baseline,
searching older releases when a mod was not included in the newest one. If a
mod has never been released, its `mod_info.yaml` version (`1.0.0`) is the
baseline. The selected patch, minor, or major bump is written into the
packaged `mod_info.yaml`; source files are not changed.

Each publishing run creates one generic GitHub release. Use `publish_all` to
release every mod or `publish_selected` and check the mod folders to release
only selected mods.

## Development

To format staged C# files automatically before committing, enable the
repository's pre-commit hook once:

```sh
git config core.hooksPath .githooks
```

The devcontainer configures this automatically. The hook requires the .NET SDK
and formats only staged C# files.
