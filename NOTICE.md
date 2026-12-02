# Attribution

Next is a derivative of **Task Nest** by **Govindu Sasanka**.

- Upstream project: https://github.com/GovinduSasanka/task-nest
- Upstream license: MIT; the original copyright and license text are preserved in `LICENSE`.
- Original frontend application code, artwork and icon originate from Task Nest.
- Next modifications: Copyright (c) 2026 SmushDown, released under the MIT license.

Next adds an aggregate All view, Chinese defaults, a translucent layout, seven
themes, adjustable background transparency, menu and screen-edge fixes, data
migration and validation, and Windows release packaging. Version 1.2.0 adds a
.NET Framework / WPF host with Microsoft Edge WebView2, reusing the Task Nest
frontend instead of bundling Electron. Next is an independently maintained
derivative project and is not an official Task Nest release.

The default Windows distribution includes Microsoft WebView2 SDK bridge
libraries and the x64 loader. Their notices are included as
`WebView2-LICENSE.txt` and `WebView2-NOTICE.txt`. The browser runtime is a
separately installed, shared Microsoft component and is not bundled here.

The optional Electron distribution includes Electron and Chromium components.
Their notices are included as `LICENSE` and `LICENSES.chromium.html` in that
application directory; the Task Nest / Next MIT license is separately included
at `resources/app/LICENSE`.
