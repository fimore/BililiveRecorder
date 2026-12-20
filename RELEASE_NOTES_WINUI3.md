# BililiveRecorder WinUI 3 2.20.0.1

这是 [fimore/BililiveRecorder](https://github.com/fimore/BililiveRecorder) 的 **Windows x64 正式版**，基于 [BililiveRecorder/BililiveRecorder（mikufans 录播姬）v2.20.0](https://github.com/BililiveRecorder/BililiveRecorder/releases/tag/v2.20.0)（[a27640a](https://github.com/BililiveRecorder/BililiveRecorder/commit/a27640a33bcc35e09c76111c14e1d3627805e483)），使用原生 WinUI 3 和 Windows App SDK 2.2 重构桌面界面。**这是第三方修改版，并非上游官方发行版。**

## 相比 2.18.1.2 的更新

- **网卡与本地 IP 绑定**：在「高级设置 → 弹幕与网络」选择可用网卡，或填写本机 IPv4 / IPv6 地址。保存后用于直播 API、录制流和弹幕的新连接。留空恢复系统自动选择。
- **绑定校验**：网卡不存在、地址不属于本机或与所选 IP 类型冲突时提示原因，不保存无效值。指定网卡离线时不会自动改用其他网卡，请重新连接或清空绑定。
- **礼物弹幕**：支持记录新版 `SEND_GIFT_V2` 礼物消息。
- **Webhook v2**：`SessionStarted` 和 `FileOpening` 事件新增 `Qn` 和 `QnDescription`，可获取录制画质编号和说明。
- **FLV 处理**：修复读取 FLV 标签时可能发生的死锁。
- **桌面版兼容性**：保留[上一版的 10 项修复](https://github.com/fimore/BililiveRecorder/releases/tag/winui3-v2.18.1.2)，包括配置保存、单房继承、日志隐私、文件保护和媒体工具修复。「关于」页显示当前客户端版本和上游基线。

## 下载与升级

1. 先停止录制并退出旧版，建议备份工作目录中的 `config.json`。已使用旧版 WinUI 3 的用户可以继续选择原工作目录。
2. **安装版**：运行 `BililiveRecorder-WinUI3-2.20.0.1-win-x64-setup.exe` 覆盖升级。**便携版**：将 `BililiveRecorder-WinUI3-2.20.0.1-win-x64-portable.zip` 解压至新目录，运行 `BililiveRecorder.WinUI.exe`。
3. **校验文件**：`SHA256SUMS.txt` 包含上述两个文件的 SHA-256。安装包未进行 Authenticode 签名，Windows 可能显示 SmartScreen 提示。

支持 Windows 10 1809 及以上版本、Windows 11，限 x64。已包含 .NET 8 和 Windows App SDK 运行库。

## 验证与源码

Windows x64 Release 回归测试：Core 在 .NET 8 和 .NET Framework 4.8 下各通过 158 项，FLV 51 项、Web 7 项、桌面专项 37 项通过，0 项失败。原有手动弹幕测试在两个框架下各跳过一次。网络测试使用本机回环连接，不代表真实直播间的端到端录制测试。

[本版完整源码](https://github.com/fimore/BililiveRecorder/tree/winui3-v2.20.0.1) · [与 2.18.1.2 对比](https://github.com/fimore/BililiveRecorder/compare/winui3-v2.18.1.2...winui3-v2.20.0.1) · [GNU GPL v3](https://github.com/fimore/BililiveRecorder/blob/winui3-v2.20.0.1/LICENSE)

原项目版权归 Genteure 及贡献者所有。
