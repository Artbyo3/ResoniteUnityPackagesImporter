# RESONITE UNITY PACKAGES IMPORTER

- Work on feature branches off `master`; never push to or merge into `master` without explicit "ship it".
- **Testing boundary (hard rule):** Never start, launch, or connect to a Resonite process. Skip `Tests/ModelUnits`, `Tests/Textures`, `--serialized-skin`, `--engine-api`, `--dump-type`, `scripts/RunStationDemo.py`, `scripts/Install-Mod.ps1`, and all in-game checks.
- **Commands:**
  - C# tests: `dotnet run --project Tests/Importer.RegressionTests.csproj -c Release`
  - Python tests: `python -B -m unittest discover -s Tests -p "test_*.py"`
  - Docs-site tests: `python -B -m unittest discover -s docs-site/tests`
  - Release build: `dotnet build UnityPackageImporter/UnityPackageImporter.csproj -c Release --no-incremental`
  - UI bundle audit: `dotnet run --project Tests/Importer.RegressionTests.csproj -c Release -- --ui-bundle UnityPackageImporter/bin/Release/UnityPackageImporter.dll UnityPackageImporter/UI/Templates`
