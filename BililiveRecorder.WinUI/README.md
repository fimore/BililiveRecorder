# BililiveRecorder.WinUI

Unofficial native Windows desktop interface refactor built with WinUI 3 and Windows App SDK 2.2.

## Upstream and license

- Upstream project: [BililiveRecorder/BililiveRecorder](https://github.com/BililiveRecorder/BililiveRecorder) (mikufans 录播姬)
- Upstream baseline: `v2.20.0 (a27640a33bcc35e09c76111c14e1d3627805e483)`
- Original copyright: Copyright © 2018–2026 Genteure and contributors
- Initial WinUI 3 refactor: 2026-07-18
- v2.20.0 integration and network binding: 2026-12-21 ([release notes](https://github.com/fimore/BililiveRecorder/releases/tag/winui3-v2.20.0.1))
- Stream retry, system proxy and danmaku merge fixes: 2026-12-22 ([release notes](https://github.com/fimore/BililiveRecorder/releases/tag/winui3-v2.20.0.2))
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

## Network binding

Under **高级设置 → 弹幕与网络 → 绑定网卡或本地 IP**, choose an active interface or enter a
local IP address and save. Leave the field blank to let Windows select an interface. The
binding applies to new live API, stream and danmaku connections, not to webhooks. The address
must match the selected IP family. If the adapter goes offline, the application does not
silently switch to another one. Reconnect it or clear the binding.

## Build a release installer

Install [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and
[Inno Setup 6](https://jrsoftware.org/isinfo.php), then run from the repository root:

```powershell
.\installer\Build-WinUI3Installer.ps1 -Version 2.20.0.2
```

Generated files are written to `artifacts/installer/`:

- `BililiveRecorder-WinUI3-2.20.0.2-win-x64-setup.exe`
- `BililiveRecorder-WinUI3-2.20.0.2-win-x64-portable.zip`
- `SHA256SUMS.txt`

Serial project evaluation is intentional because the legacy multi-target solution and GitVersion
targets are not reliable under parallel CLI builds on all machines.

## Signing

Public packages are currently unsigned because no trusted Authenticode certificate is available.
Verify downloads against `SHA256SUMS.txt`. Do not sign releases with an unrelated or self-signed
test certificate.
