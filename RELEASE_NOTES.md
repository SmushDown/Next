# Next 1.2.0

Next 基于 **GovinduSasanka/task-nest** 二次开发，原作者为 **Govindu Sasanka**，原项目采用 **MIT** 许可证。原项目：https://github.com/GovinduSasanka/task-nest 。原版权与许可证均予以保留。

本版改动：

- 从源码新增 WPF + WebView2 外壳，复用系统浏览器运行时，移除默认发行包中的 Electron。
- 保留“全部”汇总、分类管理、任务详情、七种主题和 0–80% 背景透明度。
- 保留本地 JSON 格式；新增原生外壳的原子写入、备份恢复和持久化测试。
- 安装器检查 .NET Framework 4.8；缺少 WebView2 时可从微软下载安装。
- 保留可选 Electron 构建与上游来源说明。
- 补齐隔离的原生界面自动验收：菜单布局、全部视图、新增任务、七种主题、透明度边界，以及退出重启后的任务和外观恢复。

文件：

- `Next-Setup-1.2.0-x64.exe`：Windows x64 安装版。
- `Next-1.2.0-win-x64.zip`：Windows x64 免安装版。
- `SHA256SUMS.txt`：文件校验。

安装前请退出正在运行的 Next。安装版数据位于 `%APPDATA%\Next`，免安装版位于程序同目录的 `data`。旧免安装版可在退出后复制 tasknest.json 和 window.json 迁移。共享 WebView2/.NET 运行时及运行缓存不包含在应用文件体积内。
