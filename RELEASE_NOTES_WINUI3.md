# BililiveRecorder WinUI 3 2.20.0.2

这是 [fimore/BililiveRecorder](https://github.com/fimore/BililiveRecorder) 的 **Windows x64 正式版**，基于 [BililiveRecorder/BililiveRecorder（mikufans 录播姬）v2.20.0](https://github.com/BililiveRecorder/BililiveRecorder/releases/tag/v2.20.0)（[a27640a](https://github.com/BililiveRecorder/BililiveRecorder/commit/a27640a33bcc35e09c76111c14e1d3627805e483)），使用原生 WinUI 3 和 Windows App SDK 2.2 重构桌面界面。**这是第三方修改版，并非上游官方发行版。**

## 相比 2.20.0.1 的修复

- **录制重连（N1）**：标准模式遇到空流、截断的 FLV 文件头或只有元数据的响应时，按「流重连间隔」等待，不再反复立即请求。手动停止、房间下播或关闭自动监控时会取消等待中的重试。正常写出媒体后断流仍会立即尝试续录。成功打开首个录制文件后才通知会话开始，减少空会话和重复的 Webhook 通知。
- **系统代理（N2）**：直播 API 现在与录制流一样遵循「高级设置 → 弹幕与网络 → 使用系统代理」。开关变化后，新 API 请求使用更新后的设置，无需重启。使用本机代理时，网卡绑定作用于应用到代理的连接，代理的对外出口由代理软件决定。
- **弹幕合并（E1）**：导入时校验普通弹幕、礼物、醒目留言和上船记录的时间戳，遇到错误会提示源文件及位置。合并时先写入同目录临时文件，完整写入成功后再替换目标，避免因数据损坏、取消或写入失败而截断已有文件。禁止将输入文件选作输出。

## 下载与升级

1. 先停止录制并退出旧版，建议备份工作目录中的 `config.json`。已使用旧版 WinUI 3 的用户可以继续选择原工作目录。
2. **安装版**：运行 `BililiveRecorder-WinUI3-2.20.0.2-win-x64-setup.exe` 覆盖升级。**便携版**：将 `BililiveRecorder-WinUI3-2.20.0.2-win-x64-portable.zip` 解压至新目录，运行 `BililiveRecorder.WinUI.exe`。
3. **校验文件**：`SHA256SUMS.txt` 包含上述两个文件的 SHA-256。安装包未进行 Authenticode 签名，Windows 可能显示 SmartScreen 提示。

支持 Windows 10 1809 及以上版本、Windows 11，限 x64。已包含 .NET 8 和 Windows App SDK 运行库。

## 验证与源码

Windows x64 Release 回归测试：**436 项通过，0 项失败**。其中 Core 在 .NET 8 和 .NET Framework 4.8 下各通过 158 项，FLV 51 项、Web 7 项、桌面专项 62 项通过。原有手动弹幕测试在两个框架下各跳过一次。网络测试使用本机回环连接，未连接真实直播间。

[本版完整源码](https://github.com/fimore/BililiveRecorder/tree/winui3-v2.20.0.2) · [与 2.20.0.1 对比](https://github.com/fimore/BililiveRecorder/compare/winui3-v2.20.0.1...winui3-v2.20.0.2) · [GNU GPL v3](https://github.com/fimore/BililiveRecorder/blob/winui3-v2.20.0.2/LICENSE)

原项目版权归 Genteure 及贡献者所有。
