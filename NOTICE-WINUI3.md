# BililiveRecorder WinUI 3 modification notice

This distribution is a third-party modified version of
[BililiveRecorder/BililiveRecorder](https://github.com/BililiveRecorder/BililiveRecorder), also
known as mikufans 录播姬.

- Upstream baseline: `v2.20.0 (a27640a33bcc35e09c76111c14e1d3627805e483)`
- Original project copyright: Copyright © 2018–2026 Genteure and contributors
- Initial WinUI 3 refactor: 2026-07-18
- WinUI 3, recording configuration, network binding, logging and media tool changes: 2026-12-21
- Stream retry, system proxy and danmaku merge fixes: 2026-12-22
- WinUI 3 fork: <https://github.com/fimore/BililiveRecorder>
- License: GNU General Public License v3.0

The Windows desktop interface was rewritten with Microsoft WinUI 3 and Windows App SDK 2.2. The
recording, FLV repair, and media-processing implementation continues to use
`BililiveRecorder.Core`, `BililiveRecorder.Flv`, and `BililiveRecorder.ToolBox` from the upstream
project. This modified distribution is not an official upstream release.

The complete corresponding source code for each published binary is available from the Git tag
linked by its GitHub Release. Third-party libraries retain their own copyright and license terms.
