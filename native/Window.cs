using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Forms = System.Windows.Forms;

namespace NextDesktop {
  public static class Win32 {
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
  }

  public sealed class MainWindow : Window {
    readonly Store store;
    readonly string exeDirectory, reportPath;
    readonly bool smoke, resume;
    readonly Dictionary<string, object> prefs;
    readonly WebView2CompositionControl view;
    Forms.NotifyIcon tray;
    IntPtr handle;
    uint showMessage;
    bool quitting, expanded, mini, updatingBounds, initialized, failed;
    string expandSide = "right";
    double expandOffset, fullHeight = 640;
    string startupStage = "window";
    public int ExitCode { get; private set; }

    public MainWindow(Store dataStore, string directory, string identity, bool isSmoke, string report, bool isResume) {
      store = dataStore; exeDirectory = directory; smoke = isSmoke; resume = isResume; reportPath = report; prefs = store.ReadPrefs();
      Title = "Next"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
      AllowsTransparency = true; Background = System.Windows.Media.Brushes.Transparent; ShowInTaskbar = false;
      Width = 400; Height = 640; ShowActivated = !smoke; Topmost = !smoke && BoolPref("pinned");
      var area = SystemParameters.WorkArea;
      Left = smoke ? -10000 : area.Right - 406; Top = smoke ? -10000 : area.Top + 16;
      object boundsValue;
      if (!smoke && prefs.TryGetValue("bounds", out boundsValue)) {
        var b = boundsValue as Dictionary<string, object>;
        if (b != null && b.ContainsKey("x") && b.ContainsKey("y")) { Left = Convert.ToDouble(b["x"]); Top = Convert.ToDouble(b["y"]); }
      }
      view = new WebView2CompositionControl { DefaultBackgroundColor = System.Drawing.Color.Transparent, AllowExternalDrop = false };
      Content = view;
      SourceInitialized += (s, e) => {
        handle = new WindowInteropHelper(this).Handle;
        showMessage = Win32.RegisterWindowMessage("SmushDown.Next.Show." + identity);
        HwndSource.FromHwnd(handle).AddHook(WindowMessage);
        if (!smoke) {
          Win32.RegisterHotKey(handle, 1, 1 | 4, 0x54);
          var work = WorkArea(); fullHeight = Math.Min(640, work.Height - 32);
          ApplyBounds(FitX(Left, 400, work), Math.Max(work.Top, Math.Min(Top, work.Bottom - fullHeight)), 400, fullHeight);
          CreateTray();
        }
      };
      Loaded += async (s, e) => {
        if (initialized) return;
        initialized = true;
        if (smoke) {
          var watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) };
          watchdog.Tick += (sender, args) => { watchdog.Stop(); Fail(new TimeoutException("WebView2 smoke test timed out.")); };
          watchdog.Start();
        }
        await InitializeAsync();
      };
      LocationChanged += (s, e) => { if (IsLoaded && !updatingBounds && !smoke) SavePosition(); };
      Closing += (s, e) => { if (!quitting) { e.Cancel = true; Hide(); } };
      Closed += (s, e) => { if (tray != null) tray.Dispose(); if (!smoke) Win32.UnregisterHotKey(handle, 1); view.Dispose(); };
    }

    bool BoolPref(string name) { object value; return prefs.TryGetValue(name, out value) && value is bool && (bool)value; }
    Rect WorkArea() {
      if (handle == IntPtr.Zero) return SystemParameters.WorkArea;
      var pixels = Forms.Screen.FromHandle(handle).WorkingArea;
      var source = PresentationSource.FromVisual(this);
      var matrix = source == null ? Matrix.Identity : source.CompositionTarget.TransformFromDevice;
      var start = matrix.Transform(new System.Windows.Point(pixels.Left, pixels.Top));
      var end = matrix.Transform(new System.Windows.Point(pixels.Right, pixels.Bottom));
      return new Rect(start, end);
    }
    static double FitX(double x, double width, Rect area) { return Math.Max(area.Left, Math.Min(x, area.Left + Math.Max(0, area.Width - width))); }
    string ExpansionSide() {
      if (smoke) return "right";
      var area = WorkArea(); double right = area.Right - Left, left = Left + Width - area.Left;
      if (right >= 780) return "right"; if (left >= 780) return "left";
      return right >= left ? "right" : "left";
    }
    void ApplyBounds(double x, double y, double width, double height) {
      updatingBounds = true;
      Left = smoke ? -10000 : x; Top = smoke ? -10000 : y; Width = width; Height = height;
      updatingBounds = false; if (!smoke && IsLoaded) SavePosition();
    }
    void SavePosition() {
      prefs["bounds"] = new Dictionary<string, object> { { "x", expanded ? Left + expandOffset : Left }, { "y", Top } };
      try { store.SavePrefs(prefs); } catch { }
    }
    string SetExpanded(bool on) {
      var area = WorkArea();
      if (on && !expanded) {
        expandSide = ExpansionSide(); double proposed = expandSide == "left" ? Left - 380 : Left;
        double x = FitX(proposed, 780, area); expandOffset = Left - x; expanded = true;
        ApplyBounds(x, Top, 780, Height);
      } else if (!on && expanded) {
        double x = FitX(Left + expandOffset, 400, area); expanded = false; expandOffset = 0;
        ApplyBounds(x, Top, 400, Height);
      }
      return expandSide;
    }
    bool SetMini(bool on) {
      mini = on; var area = WorkArea();
      double y = on ? Top : Math.Max(area.Top, Math.Min(Top, area.Bottom - fullHeight));
      ApplyBounds(Left, y, Width, on ? 78 : fullHeight); return mini;
    }
    void ToggleVisible() { if (IsVisible && IsActive) Hide(); else { Show(); Activate(); } }
    IntPtr WindowMessage(IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled) {
      if (!smoke && (uint)message == showMessage) { Show(); Activate(); handled = true; }
      else if (!smoke && message == 0x0312) { ToggleVisible(); handled = true; }
      return IntPtr.Zero;
    }
    bool AutoStart() {
      if (smoke) return false;
      using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) return key != null && key.GetValue("Next") != null;
    }
    bool SetAutoStart(bool on) {
      if (smoke) return on;
      using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) {
        if (on) key.SetValue("Next", "\"" + Path.Combine(exeDirectory, "Next.exe") + "\""); else key.DeleteValue("Next", false);
      }
      prefs["autoStart"] = on; store.SavePrefs(prefs); return AutoStart();
    }
    bool SetPinned(bool on) {
      prefs["pinned"] = on; if (!smoke) Topmost = on;
      store.SavePrefs(prefs);
      if (view.CoreWebView2 != null) view.CoreWebView2.PostWebMessageAsJson(Json.Encode(new { @event = "pinChanged", value = on }));
      return on;
    }
    void CreateTray() {
      tray = new Forms.NotifyIcon { Text = "Next", Icon = System.Drawing.Icon.ExtractAssociatedIcon(Path.Combine(exeDirectory, "Next.exe")), Visible = true };
      var menu = new Forms.ContextMenuStrip();
      menu.Items.Add("显示 Next", null, (s, e) => { Show(); Activate(); });
      menu.Items.Add("隐藏", null, (s, e) => Hide());
      menu.Items.Add(new Forms.ToolStripSeparator());
      var startup = new Forms.ToolStripMenuItem("开机启动");
      startup.Click += (s, e) => { try { SetAutoStart(!AutoStart()); } catch (Exception ex) { Fail(ex); } };
      menu.Items.Add(startup);
      var pin = new Forms.ToolStripMenuItem("窗口置顶");
      pin.Click += (s, e) => SetPinned(!BoolPref("pinned")); menu.Items.Add(pin);
      menu.Items.Add("重置位置", null, (s, e) => { var area = WorkArea(); ApplyBounds(FitX(area.Right - Width - 6, Width, area), area.Top + 16, Width, Height); Show(); });
      menu.Items.Add(new Forms.ToolStripSeparator());
      menu.Items.Add("退出 Next", null, async (s, e) => await QuitAsync());
      menu.Opening += (s, e) => { startup.Checked = AutoStart(); pin.Checked = BoolPref("pinned"); };
      tray.ContextMenuStrip = menu; tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) ToggleVisible(); };
    }

    async Task InitializeAsync() {
      try {
        startupStage = "environment";
        var options = new CoreWebView2EnvironmentOptions();
        if (smoke) options.AdditionalBrowserArguments = "--enable-logging --log-file=\"" + store.FilePath("webview.log") + "\"";
        var environmentTask = CoreWebView2Environment.CreateAsync(null, store.FilePath("webview2"), options);
        if (await Task.WhenAny(environmentTask, Task.Delay(30000)) != environmentTask) throw new TimeoutException("WebView2 environment initialization timed out.");
        var environment = await environmentTask;
        startupStage = "controller";
        var controllerTask = view.EnsureCoreWebView2Async(environment, null);
        if (await Task.WhenAny(controllerTask, Task.Delay(30000)) != controllerTask) throw new TimeoutException("WebView2 window initialization timed out.");
        await controllerTask;
        startupStage = "navigation";
        var core = view.CoreWebView2;
        core.Settings.IsStatusBarEnabled = false; core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = smoke; core.Settings.IsZoomControlEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.SetVirtualHostNameToFolderMapping("next.local", Path.Combine(exeDirectory, "src"), CoreWebView2HostResourceAccessKind.DenyCors);
        core.NavigationStarting += (s, e) => { Uri uri; if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out uri) || uri.Scheme != "https" || uri.Host != "next.local") e.Cancel = true; };
        core.NewWindowRequested += (s, e) => e.Handled = true;
        core.PermissionRequested += (s, e) => e.State = CoreWebView2PermissionState.Deny;
        core.WebMessageReceived += Receive;
        core.Navigate("https://next.local/index.html");
        if (smoke) { startupStage = "renderer"; await SmokeAsync(); }
      } catch (Exception error) { Fail(error); }
    }
    void Receive(object sender, CoreWebView2WebMessageReceivedEventArgs args) {
      Uri uri; if (!Uri.TryCreate(args.Source, UriKind.Absolute, out uri) || uri.Host != "next.local" || uri.Scheme != "https") return;
      int id = 0;
      try {
        var request = Json.Object(args.WebMessageAsJson); id = Convert.ToInt32(request["id"]);
        string method = Convert.ToString(request["method"]); object payload = request["payload"], result = null;
        switch (method) {
          case "load": result = store.Load(); break;
          case "save": result = store.Save(payload); break;
          case "expandSide": result = ExpansionSide(); break;
          case "setExpanded": result = SetExpanded(Convert.ToBoolean(payload)); break;
          case "setMini": result = SetMini(Convert.ToBoolean(payload)); break;
          case "getPin": result = BoolPref("pinned"); break;
          case "togglePin": result = SetPinned(!BoolPref("pinned")); break;
          case "getAutoStart": result = AutoStart(); break;
          case "setAutoStart": result = SetAutoStart(Convert.ToBoolean(payload)); break;
          case "hide": if (!smoke) Hide(); result = true; break;
          case "openData": if (!smoke) Process.Start("explorer.exe", "\"" + store.Root + "\""); result = true; break;
          case "drag": if (!smoke && Mouse.LeftButton == MouseButtonState.Pressed) { try { DragMove(); } catch { } } break;
          case "quit": result = true; Dispatcher.BeginInvoke(new Action(async () => await QuitAsync())); break;
          default: throw new InvalidOperationException("Unknown host operation.");
        }
        if (id != 0) view.CoreWebView2.PostWebMessageAsJson(Json.Encode(new { id = id, result = result }));
      } catch (Exception error) {
        if (id != 0) view.CoreWebView2.PostWebMessageAsJson(Json.Encode(new { id = id, error = error.Message }));
      }
    }
    async Task QuitAsync() {
      if (quitting) return;
      try {
        if (view.CoreWebView2 != null) {
          string snapshot = await view.CoreWebView2.ExecuteScriptAsync("window.__nextSnapshot ? window.__nextSnapshot() : null");
          object data = Json.Decode(snapshot); if (data != null) store.Save(data);
        }
        quitting = true; Close(); Application.Current.Shutdown(ExitCode);
      } catch (Exception error) { Fail(error); }
    }
    public void Fail(Exception error) {
      if (smoke && failed) return;
      if (smoke) failed = true;
      try { File.WriteAllText(store.FilePath("native-error.log"), error.ToString()); } catch { }
      if (smoke) {
        if (!String.IsNullOrEmpty(reportPath)) File.WriteAllText(reportPath, Json.Encode(new { ok = false, stage = startupStage, error = error.ToString() }));
        ExitCode = 1; quitting = true; Close(); Application.Current.Shutdown(1);
      } else MessageBox.Show(error.Message, "Next", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    // ===== Isolated renderer acceptance: real controls, native saves and a second process =====
    async Task CheckUi(string name, string script) {
      startupStage = "smoke-" + name;
      string result = await view.CoreWebView2.ExecuteScriptAsync(@"(() => { try {
        const $ = (selector) => document.querySelector(selector);
        const check = (value, message) => { if (!value) throw new Error(message); };
        const visible = (element) => {
          if (!element) return false;
          const r = element.getBoundingClientRect(), s = getComputedStyle(element);
          return r.width > 0 && r.height > 0 && s.display !== 'none' && s.visibility !== 'hidden'
            && Number(s.opacity) > 0 && r.left >= -1 && r.top >= -1 && r.right <= innerWidth + 1 && r.bottom <= innerHeight + 1;
        };
        " + script + @"
        return { ok: true };
      } catch (error) { return { ok: false, error: error.message }; } })()");
      var outcome = Json.Object(result);
      if (outcome == null || !outcome.ContainsKey("ok") || !Convert.ToBoolean(outcome["ok"])) throw new Exception(name + ": " + (outcome == null ? "No renderer result." : Convert.ToString(outcome["error"])));
    }

    async Task SmokeAsync() {
      bool ready = false;
      for (int i = 0; i < 150; i++) {
        string value = await view.CoreWebView2.ExecuteScriptAsync("!!(window.__nextSnapshot && window.__nextSnapshot())");
        if (value == "true") { ready = true; break; } await Task.Delay(100);
      }
      if (!ready) throw new Exception("Native renderer did not load.");
      var checks = new List<string>();
      await CheckUi("all-view", @"
        check(visible($('#btnMenu')) && visible($('#allTab')) && visible($('#addInput')), 'Main controls are clipped or hidden.');
        check($('#allTab .name').textContent === '全部' && $('#allTab').classList.contains('active'), 'All view is not active.');
        check(![...document.querySelectorAll('#tabs .name')].some((el) => el.textContent === '今天'), 'Legacy Today tab remains.');
        check($('#tasks [data-id=sample-one] .t-category').textContent === '工作', 'Work task category is missing.');
        check($('#tasks [data-id=sample-two] .t-category').textContent === '科研', 'Research task category is missing.');
        check(document.querySelectorAll('#tasks .task').length === " + (resume ? "3" : "2") + @", 'All view task count is incorrect.');
        $('[data-id=work][data-cat]').click();
        check(document.querySelectorAll('#tasks .task').length === 1 && $('#tasks [data-id=sample-one]'), 'Work view did not filter tasks.');
        $('#allTab').click();
        check($('#tasks [data-id=sample-one]') && $('#tasks [data-id=sample-two]'), 'All view did not restore cross-category tasks.');
      ");
      checks.Add("all-view-and-category-labels");
      if (resume) {
        await CheckUi("restart", @"
          const data = window.__nextSnapshot(), task = data.tasks.find((item) => item.title === 'Native bridge test');
          check(task && task.catId === 'research', 'Saved research task did not survive restart.');
          check(data.appearance.theme === 'dark' && data.appearance.transparency === 33, 'Appearance did not survive restart.');
          check(document.documentElement.dataset.theme === 'dark' && getComputedStyle(document.documentElement).colorScheme === 'dark', 'Saved dark theme is not rendered.');
          check(Math.abs(Number(getComputedStyle(document.documentElement).getPropertyValue('--surface-alpha')) - .67) < .001, 'Saved transparency is not rendered.');
          const row = $('#tasks [data-id=' + CSS.escape(task.id) + ']');
          check(row && row.querySelector('.t-title').textContent === task.title && row.querySelector('.t-category').textContent === '科研', 'Saved task is not rendered in All view.');
        ");
        checks.Add("restart-task-and-appearance");
      } else {
        await CheckUi("add-task", @"
          check(visible($('#addCategory')), 'All view category selector is hidden.');
          $('#addCategory').value = 'research';
          $('#addCategory').dispatchEvent(new Event('change', { bubbles: true }));
          $('#addInput').value = 'Native bridge test';
          $('#addForm').dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
          const data = window.__nextSnapshot(), task = data.tasks.find((item) => item.title === 'Native bridge test');
          check(data.tasks.length === 3 && task && task.catId === 'research', 'New task title or research category is incorrect.');
          const row = $('#tasks [data-id=' + CSS.escape(task.id) + ']');
          check(row && row.querySelector('.t-title').textContent === task.title && row.querySelector('.t-category').textContent === '科研', 'New task is not rendered in All view.');
          check($('#addInput').value === '', 'Task entry was not cleared.');
        ");
        checks.Add("add-task-title-and-research-category");
      }
      string folder = Path.GetDirectoryName(reportPath);
      string tasksPicture = Path.Combine(folder, resume ? "native-restart-tasks.png" : "native-tasks.png");
      await Task.Delay(400);
      using (var stream = File.Create(tasksPicture)) await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
      await view.CoreWebView2.ExecuteScriptAsync("document.getElementById('btnMenu').click()");
      for (int i = 0; i < 50; i++) {
        if (await view.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('.theme-option').length") == "7") break;
        await Task.Delay(100);
      }
      await Task.Delay(250);
      await CheckUi("menu", @"
        const menu = $('.settings-menu');
        check(visible(menu) && menu.scrollHeight <= menu.clientHeight + 1, 'Settings menu is clipped.');
        check(document.querySelectorAll('.theme-option').length === 7, 'Theme menu did not open.');
        const box = menu.getBoundingClientRect();
        for (const element of menu.querySelectorAll('.theme-option, #transparencyRange, #transparencyValue, .menu-item')) {
          const r = element.getBoundingClientRect();
          check(visible(element) && r.left >= box.left && r.right <= box.right + 1 && r.top >= box.top && r.bottom <= box.bottom + 1, 'A settings control is clipped.');
        }
        check($('#transparencyRange').min === '0' && $('#transparencyRange').max === '80', 'Transparency range is incorrect.');
      ");
      checks.Add("menu-and-controls-visible");
      if (resume) {
        await CheckUi("restart-controls", @"
          check($('[data-theme-id=dark]').getAttribute('aria-pressed') === 'true', 'Saved dark theme is not selected.');
          check($('#transparencyRange').value === '33' && $('#transparencyValue').textContent === '33%', 'Saved transparency control is incorrect.');
        ");
      } else {
        await CheckUi("seven-themes", @"
          const styles = [];
          for (const id of ['light', 'dark', 'forest', 'ocean', 'lavender', 'rose', 'sand']) {
            const button = $('[data-theme-id=' + id + ']');
            check(visible(button), 'Theme control is missing: ' + id);
            button.click();
            check(document.documentElement.dataset.theme === id && button.getAttribute('aria-pressed') === 'true', 'Theme did not select: ' + id);
            const style = getComputedStyle($('#card')), colors = style.backgroundColor + '|' + style.color;
            check(style.backgroundColor !== 'rgba(0, 0, 0, 0)' && !styles.includes(colors), 'Theme colors did not change: ' + id);
            check(getComputedStyle(document.documentElement).colorScheme === (id === 'dark' ? 'dark' : 'light'), 'Theme color scheme is incorrect: ' + id);
            styles.push(colors);
          }
          $('[data-theme-id=dark]').click();
        ");
        checks.Add("seven-rendered-themes");
        await CheckUi("transparency", @"
          const range = $('#transparencyRange');
          for (const value of [0, 33, 80, 33]) {
            range.value = value;
            range.dispatchEvent(new Event('input', { bubbles: true }));
            check($('#transparencyValue').textContent === value + '%', 'Transparency label did not update.');
            const expected = 1 - value / 100;
            check(Math.abs(Number(getComputedStyle(document.documentElement).getPropertyValue('--surface-alpha')) - expected) < .001, 'Transparency style did not update.');
            const parts = getComputedStyle($('#card')).backgroundColor.match(/[\d.]+/g);
            check(parts && Math.abs((parts.length === 4 ? Number(parts[3]) : 1) - expected) < .001, 'Rendered background alpha is incorrect.');
          }
        ");
        checks.Add("transparency-0-33-80");
      }
      await Task.Delay(500);
      var saved = Json.Object(File.ReadAllText(store.FilePath("tasknest.json")));
      var appearance = (Dictionary<string, object>)saved["appearance"];
      if (Convert.ToString(appearance["theme"]) != "dark" || Convert.ToInt32(appearance["transparency"]) != 33) throw new Exception("Appearance did not persist.");
      if (((System.Collections.IList)saved["tasks"]).Count != 3) throw new Exception("Native save did not persist new task.");
      checks.Add("native-file-persistence");
      string picture = Path.Combine(folder, resume ? "native-restart-preview.png" : "native-preview.png");
      using (var stream = File.Create(picture)) await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
      await CheckUi("menu-exit", @"
        const exit = [...document.querySelectorAll('.menu-item')].find((button) => button.textContent.includes('退出 Next'));
        check(visible(exit), 'Exit menu item is missing or clipped.');
      ");
      File.WriteAllText(reportPath, Json.Encode(new { ok = true, phase = resume ? "restart" : "initial", runtime = CoreWebView2Environment.GetAvailableBrowserVersionString(null), tasks = ((System.Collections.IList)saved["tasks"]).Count, themes = 7, transparency = Convert.ToInt32(appearance["transparency"]), checks = checks, screenshot = picture, tasksScreenshot = tasksPicture, quitRequested = true }));
      await view.CoreWebView2.ExecuteScriptAsync("[...document.querySelectorAll('.menu-item')].find((button) => button.textContent.includes('退出 Next')).click()");
    }
  }
}
