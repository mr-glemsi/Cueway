# RustyFiles Packaging Assets

Files in this directory support building and publishing Cueway for the [RustyFiles](https://github.com/gelenmedya/rustyfiles) Community Add-ons store:

- `Package-RustyFilesAddon.ps1` — builds `cueway_rf_glass.dll` (`--locked`) and Native AOT `cueway.exe` (`-p:CuewayDistribution=RustyFiles`), validates the flat ZIP layout, writes `cueway-<version>-x64.zip` and `.sha256`, and generates the manifest entry.
- `GenerateManifest.ps1` — populates `addon.template.json` from a real built ZIP's SHA-256 and exact byte size, and optionally creates a minimal `addons.json` unified patch.
- `addon.template.json` — RustyFiles `addons.json` template with English and Turkish (`locales.tr`) store metadata.
- `cueway-256.png` — 256×256 PNG icon derived directly from `Assets/logo.png`.
- `THIRD-PARTY-NOTICES.txt` — MIT notice for `rf-glass` bundled in the RustyFiles add-on ZIP.

See [`docs/rustyfiles.md`](../../docs/rustyfiles.md) for full architecture, testing, and release instructions.
