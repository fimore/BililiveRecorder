# BililiveRecorder.WinUI

Unofficial native Windows desktop interface refactor built with WinUI 3 and Windows App SDK 2.2.

## Upstream and license

- Upstream project: [BililiveRecorder/BililiveRecorder](https://github.com/BililiveRecorder/BililiveRecorder) (mikufans 录播姬)
- Upstream baseline: `dev@3e388e628f870b2105ef898f7fa1740983fa7e00`
- Original copyright: Copyright © 2018–2025 Genteure and contributors
- Initial WinUI 3 refactor: 2026-07-18
- Desktop, configuration and media tool fixes: 2026-12-21 ([release notes](https://github.com/fimore/BililiveRecorder/releases/tag/winui3-v2.18.1.2))
- License: [GNU GPL v3.0](../LICENSE)

This fork is a third-party modified version and is not an official upstream release. The recorder,
FLV repair, and media-processing core continue to use `BililiveRecorder.Core`,
`BililiveRecorder.Flv`, and `BililiveRecorder.ToolBox`.

## Supported systems

- Windows 10 version 1809 (build 17763) or later
- Windows 11
- x64 processors

The setup and portable packages are self-contained for both .NET 8 and Windows App SDK. No separate
.NET Desktop Runtime installation is required.

## Architecture

- `Microsoft.UI.Xaml` owns the window, navigation, pages, dialogs, and theme.
- `RecorderSession` creates and disposes a recorder-scoped dependency-injection container after a work directory is selected.
- The application remains unpackaged, allowing a conventional setup executable and portable distribution.
- Existing BililiveRecorder `config.json` files and recording work directories remain compatible.

## Build a release installer

Install [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and
[Inno Setup 6](https://jrsoftware.org/isinfo.php), then run from the repository root:

```powershell
.\installer\Build-WinUI3Installer.ps1 -Version 2.18.1.2
```

Generated files are written to `artifacts/installer/`:

- `BililiveRecorder-WinUI3-2.18.1.2-win-x64-setup.exe`
- `BililiveRecorder-WinUI3-2.18.1.2-win-x64-portable.zip`
- `SHA256SUMS.txt`

Serial project evaluation is intentional because the legacy multi-target solution and GitVersion
targets are not reliable under parallel CLI builds on all machines.

## Signing

Public packages are currently unsigned because no trusted Authenticode certificate is available.
Verify downloads against `SHA256SUMS.txt`. Do not sign releases with an unrelated or self-signed
test certificate.
