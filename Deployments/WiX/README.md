# MediaScout MSI installer (alternative to Velopack)

An optional, per-user Windows Installer package built from the same self-contained publish that the Velopack installer uses. It is
**not** part of `MediaScout.slnx`, CI or the release workflow; nothing builds it unless you run the command below.

```powershell
dotnet build Deployments/WiX/MediaScout.Deployment.Wix.wixproj -c Release
# -> Deployments/WiX/bin/x64/Release/MediaScout.msi
```

* It publishes the app (`win-x64`, self-contained) into `Deployments/WiX/publish/` first. Pass `-p:SkipPublish=true` to reuse an
  existing publish.
* The version comes from `ProductVersion` in the `.wixproj` (three parts, keep it equal to `<Version>` in
  `MediaScout/MediaScout.csproj` and to Velopack's `PackVersion`); override it with `-p:ProductVersion=x.y.z`.
* It installs per user to `%LocalAppData%\Programs\MediaScout` with a Start menu shortcut, and upgrades in place (`MajorUpgrade`).
  Settings, logs and presets live under `%AppData%` and are never touched by an install, upgrade or uninstall.
* A copy installed from the MSI is not a Velopack install, so **Help > Check for Updates** reports that checking is unavailable;
  updating means installing a newer MSI.
