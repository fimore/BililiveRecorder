# BililiveRecorder WinUI 3 2.18.1.1

这是基于 [BililiveRecorder/BililiveRecorder](https://github.com/BililiveRecorder/BililiveRecorder)
（mikufans 录播姬，GNU GPL v3）`dev@3e388e6` 制作的**非官方原生 WinUI 3 重构首个公开发行版**。
由于上游基线仍处于 `2.18.1-alpha` 开发阶段，本次 GitHub Release 会透明标记为 Pre-release。

录制、FLV 修复和媒体处理核心继续沿用 `BililiveRecorder.Core`、
`BililiveRecorder.Flv` 与 `BililiveRecorder.ToolBox`；Windows 桌面界面已迁移到
Microsoft WinUI 3 和 Windows App SDK 2.2。

修改版完整源码：[fimore/BililiveRecorder](https://github.com/fimore/BililiveRecorder)。

## 下载

- `BililiveRecorder-WinUI3-2.18.1.1-win-x64-setup.exe`：推荐，支持安装、覆盖升级和卸载。
- `BililiveRecorder-WinUI3-2.18.1.1-win-x64-portable.zip`：免安装自包含版本。
- `SHA256SUMS.txt`：下载文件校验值。

支持 Windows 10 1809 及以上版本、Windows 11，仅提供 x64 架构。安装包已自包含
.NET 8 和 Windows App SDK，不需要额外安装运行库。

## 重要说明

- 本版本不是 BililiveRecorder 上游官方发行版。
- 当前安装包没有可信 Authenticode 代码签名，首次运行时 Windows 可能显示 SmartScreen 提示；请核对 SHA-256。
- 安装、升级和卸载不会删除用户选择的录制工作目录、`config.json` 或录制文件。
- 原项目版权归 Genteure 及其贡献者；本修改版继续依据 GNU GPL v3 发布。

## 主要内容

- 原生 WinUI 3 导航、窗口、对话框、主题和 Mica 视觉体验。
- 房间监控、自动录制、单房设置和录制状态管理。
- 录制设置、高级设置、Webhook、文件名模板预览与日志级别筛选。
- FLV 修复、FLV 转 MP4 和弹幕合并工具。
- 自包含 setup.exe 与 portable ZIP 发布方式。
