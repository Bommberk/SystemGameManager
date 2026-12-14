# System & Game Manager – Changelog

### 🔧 Infrastructure & Automation
- **Dependency Updates:** Initialized `.github/dependabot.yml` to automate weekly version updates for NuGet packages and GitHub Actions, reducing manual maintenance overhead.

### 📦 Release Asset Management
- **Asset Reordering:** Adjusted the loading order of release assets (Installer > Portable > Delta > Full) in `assets.win.json`.
- **Delta Update Rotation:** Corrected the SHA1/SHA256 checksums and sizes for beta package `0.12.2-beta.1` within `releases/releases.win.json`, ensuring integrity checks align with the latest build artifacts.