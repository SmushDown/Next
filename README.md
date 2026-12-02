# Next

一个支持分类、主题配色和透明度调节的 Windows 桌面待办应用。

> **来源说明：Next 基于 [GovinduSasanka/task-nest](https://github.com/GovinduSasanka/task-nest) 二次开发。原项目 Task Nest 由 Govindu Sasanka 创建，使用 MIT 许可证。Next 保留原作者版权和许可证，详细说明见 [NOTICE.md](NOTICE.md) 和 [LICENSE](LICENSE)。**

## 下载和安装

从 [Releases](https://github.com/SmushDown/Next/releases) 下载 `Next-Setup-1.2.0-x64.exe`，运行安装向导；或者解压 `Next-1.2.0-win-x64.zip` 后运行 `Next.exe`。

支持 Windows 10/11 x64，需要 .NET Framework 4.8 和 Microsoft Edge WebView2 Runtime。1.2.0 使用 WPF 原生窗口承载原有前端，复用系统 WebView2，无需随应用分发 Electron 或独立浏览器。缺少 WebView2 时安装器会询问是否从微软下载。共享运行时和运行后生成的缓存不计入应用安装文件体积。安装程序尚未进行代码签名。

## 功能

- **全部视图**：汇总所有分类，在每条任务下显示所属分类；新增时可以选择分类。
- **分类管理**：默认工作、科研、生活；支持新增、重命名、删除与拖动排序。
- **任务详情**：完成状态、优先级、日期时间、标签、描述、子任务和备注。
- **主题和透明度**：从右上角“…”选择浅色、深色、森绿、海蓝、雾紫、暖粉、暖沙；背景透明度可调 0–80%，设置自动保存。
- **桌面交互**：拖动标题移动窗口、置顶、迷你模式、托盘显示和隐藏；快捷键 `Alt + Shift + T`。
- **本地存储**：JSON 文件、自动备份，无需登录。安装运行时之外，待办内容无需上传服务器。

关闭按钮隐藏窗口；退出请使用右上角菜单或托盘菜单。

## 相对上游的主要改动

1. 应用改名为 Next，增加中文默认分类与界面文字。
2. 以汇总各分类的“全部”替换原有“今天”列表，并提供新任务分类选择。
3. 增加七种主题和背景透明度设置，调整界面布局，修复菜单定位。
4. 增加旧数据迁移、数据校验、原子写入与备份恢复。
5. 1.2.0 新增 .NET Framework/WPF + WebView2 外壳，减少应用分发体积，保留原前端和待办功能。
6. 增加 Windows 安装、卸载、构建与发布脚本。

原任务、标签、子任务等前端逻辑来自 Task Nest。Next 作为独立衍生项目维护。

## 数据位置与迁移

| 运行方式 | 数据位置 |
|---|---|
| 安装版 | `%APPDATA%\Next` |
| 免安装版 | `Next.exe` 同目录下的 `data` |

从早期 Electron 免安装版迁移时，先退出应用，将原 `data/tasknest.json` 复制到新数据目录；需要保留窗口位置和置顶设置时，也可复制 `window.json`。不要同时运行两个版本修改同一份数据。首次打开自动转换视图：非空的旧“今天”列表转入“未分类”，空列表移除。卸载安装版会保留 AppData 中的个人数据。WebView2 浏览器缓存放在数据目录的 `webview2` 子目录。

发行包不包含维护者的个人任务、设置、日志或备份。

## 构建原生 Windows 版本

需要 Windows、Node.js、PowerShell、7-Zip，以及 .NET Framework 4.x 的 `csc.exe`。Windows 10/11 通常自带相应框架；应用运行要求 4.8。不需要执行 npm install。

```powershell
node tests/next-core.test.cjs
powershell -NoProfile -ExecutionPolicy Bypass -File packaging/build-native.ps1
```

脚本下载并校验固定版本的 WebView2 SDK 与 NSIS，编译原生外壳和存储测试，输出安装器、便携 ZIP 和 SHA-256 校验文件到 `release`。WebView2 SDK 仅分发托管桥接库和加载器，不包含浏览器运行时。可以通过脚本参数指定本地 SDK、NSIS 和 7-Zip 路径。

检查安装和卸载，不访问真实用户配置或创建快捷方式：

```powershell
./packaging/smoke-test.ps1 -Installer ./release/Next-Setup-1.2.0-x64.exe -Manifest ./release/payload-manifest.json
```

原生界面自动验收使用屏幕外的独立测试窗口和临时数据，不访问现有用户配置：

```powershell
$build = Get-ChildItem release -Directory -Filter 'native-*' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
./packaging/native-runtime-smoke.ps1 -Executable "$($build.FullName)/payload/Next.exe"
```

检查包括“…”菜单布局、全部视图与分类、新增科研任务、七种主题、0%/33%/80% 背景透明度，以及从菜单退出后由新进程恢复任务和外观设置。测试报告和截图保存在脚本输出的测试目录，GitHub Actions 也会保存这些结果。

保留 Electron 外壳供兼容开发：

```powershell
npm ci
npm test
npm start
npm run dist:electron
```

## 致谢与许可证

- [Task Nest](https://github.com/GovinduSasanka/task-nest)：Govindu Sasanka，MIT。
- Microsoft WebView2 SDK：随包附带其 LICENSE 和 NOTICE；系统运行时按微软的条款独立安装。
- 可选 Electron 构建：附带 Electron 和 Chromium 的许可证说明。
- Next 修改部分：SmushDown，MIT。

完整许可证见 [LICENSE](LICENSE)，来源和修改说明见 [NOTICE.md](NOTICE.md)。
