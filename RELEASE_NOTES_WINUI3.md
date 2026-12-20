# BililiveRecorder WinUI 3 2.18.1.2

这是 [fimore/BililiveRecorder](https://github.com/fimore/BililiveRecorder) 的 **Windows x64 正式版**。相较于 2.18.1.1，修复了 10 个问题，重点是保护已有录制文件、避免配置丢失，以及减少日志中的敏感信息。

本项目基于 [BililiveRecorder/BililiveRecorder（mikufans 录播姬）](https://github.com/BililiveRecorder/BililiveRecorder) 的 [dev@3e388e6](https://github.com/BililiveRecorder/BililiveRecorder/commit/3e388e628f870b2105ef898f7fa1740983fa7e00) 开发，使用原生 WinUI 3 和 Windows App SDK 2.2 重构桌面界面。录制与媒体处理沿用上游 Core、Flv 和 ToolBox 模块，本次修复也涉及 Core 和 ToolBox。上游基线为 2.18.1-alpha；**这是本分支的正式版，不是上游官方发行版。**

## 下载与升级

- **推荐安装版**：`BililiveRecorder-WinUI3-2.18.1.2-win-x64-setup.exe`。请先结束录制并退出旧版，再运行安装程序覆盖升级。
- **便携版**：`BililiveRecorder-WinUI3-2.18.1.2-win-x64-portable.zip`。解压至新目录，运行 `BililiveRecorder.WinUI.exe`，选择原来的录制工作目录。
- **校验文件**：`SHA256SUMS.txt`，包含上述两个文件的 SHA-256。安装包未进行 Authenticode 签名，Windows 可能显示 SmartScreen 提示。

支持 Windows 10 1809 及以上版本、Windows 11，限 x64。已包含 .NET 8 和 Windows App SDK 运行库。建议升级前备份录制工作目录中的 `config.json`。

## 本次修复

1. **日志隐私**：不再将完整配置写入调试日志，Webhook 日志不再记录目标地址、请求正文或响应正文。
2. **FLV 转 MP4**：覆盖已有 MP4 前先确认。转封装先写入临时文件，成功后才替换目标；取消或失败时保留原文件。
3. **录播修复**：保留 `part.001`、`part.002` 等文件名中的分段编号，避免输出重名或覆盖已有修复结果。
4. **工作目录**：重复选择当前目录时沿用原录制会话，避免中断录制或回滚设置。
5. **高级设置**：校验检查间隔、超时和重试等数值，加载时为旧配置中的无效时间参数恢复默认值。
6. **配置保存**：文件被占用或无法写入时明确提示保存失败，单房设置保留编辑内容，解锁后可重试。
7. **单房继承**：只覆盖实际修改的选项，未修改的选项继续跟随全局设置，并支持恢复继承。
8. **自动分段**：拒绝空值和零阈值，避免反复切分产生大量碎片文件。
9. **开播通知**：接入 Windows 系统通知，开启后在房间开播时发送通知；横幅显示受系统通知设置影响。
10. **弹幕合并**：显示无效 XML 文件名和失败原因，混合导入时只添加有效文件，全部无效时不再误报成功。

> 新版不会改写历史日志。分享旧版日志前，请检查并移除其中的 Cookie、Webhook 地址等敏感信息。

## 验证与源码

Windows x64 Release 回归测试：Core 146 项、FLV 50 项、新增专项测试 28 项，共 224 项通过、0 项失败，另有 1 项原有手动测试跳过。

[本版完整源码](https://github.com/fimore/BililiveRecorder/tree/winui3-v2.18.1.2) · [与 2.18.1.1 对比](https://github.com/fimore/BililiveRecorder/compare/winui3-v2.18.1.1...winui3-v2.18.1.2) · [GNU GPL v3](https://github.com/fimore/BililiveRecorder/blob/winui3-v2.18.1.2/LICENSE)

原项目版权归 Genteure 及贡献者所有。
