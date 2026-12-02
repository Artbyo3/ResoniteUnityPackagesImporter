# UnityPackageImporter

![AI-generated content disclosure](docs/images/ai-disclosure.png)

An experimental [ResoniteModLoader](https://github.com/resonite-modding-group/ResoniteModLoader) mod for importing Unity packages (`.unitypackage`) directly into [Resonite](https://resonite.com/).

---

Version: **0.0.8**. See the [changelog](CHANGELOG.md).

[Download the latest ZIP](https://github.com/Artbyo3/ResoniteUnityPackagesImporter/releases/latest/download/UnityPackageImporter-testing-build.zip) · [Release notes](https://github.com/Artbyo3/ResoniteUnityPackagesImporter/releases/latest)

With Resonite closed, extract the ZIP and copy its `rml_mods` and `rml_libs` folders into your Resonite installation. ResoniteModLoader must already be installed. See the [installation guide](https://artbyo3.github.io/ResoniteUnityPackagesImporter/getting-started/installation/) for the full steps.

## Resolute distribution

The next release uses the mod identity Artbyo3.UnityPackageImporter. Resolute catalog submission is being prepared; the mod is not listed there yet. Continue using the ZIP installation until the community manifest submission is approved.

Maintainers: [release packaging and Resolute submission](docs/RESOLUTE_DISTRIBUTION.md).

## 📖 Documentation

Full documentation, installation guides, and feature compatibility details are available on the documentation site:

👉 **[https://artbyo3.github.io/ResoniteUnityPackagesImporter/](https://artbyo3.github.io/ResoniteUnityPackagesImporter/)**

---

## 🛠️ Building from Source

### Prerequisites
- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)
- Resonite installed with [ResoniteModLoader](https://github.com/resonite-modding-group/ResoniteModLoader) 5.0.4 or newer (the .NET 11 build with Harmony 3)

### Commands
```powershell
# Build Release mod DLL
dotnet build UnityPackageImporter/UnityPackageImporter.csproj -c Release

# Run regression test suite
dotnet run --project Tests/Importer.RegressionTests.csproj -c Release
```

If Resonite is not installed in the default Steam location, set the `GAMEPATH` environment variable (e.g. `$env:GAMEPATH = "C:\Path\To\Resonite\"` or `export GAMEPATH="/path/to/Resonite/"`) or specify `-p:GamePath="<path-to-resonite>"`.

Run `pwsh -File scripts/Verify-Release.ps1` to verify a release (requires the prerequisites above).
It builds Release, runs the standalone regression tests, then audits the built DLL's UI bundle.
Each step prints PASS/FAIL; any failed step returns a nonzero exit code. The script works from any directory.

Failed imports save a bounded, privacy-filtered [local diagnostic report](docs/IMPORT_REPORTS.md).
Names are excluded by default and reports are never uploaded automatically.

---

## 📄 License & Credits

Maintained by **Artbyo3**.
Built from the original foundation by [dfgHiatus](https://github.com/dfgHiatus/ResoniteUnityPackagesImporter) and its contributors.

Licensed under the [MIT License](LICENSE).
