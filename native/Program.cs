using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace NextDesktop {
  public static class Program {
    static string Option(string[] args, string name) {
      foreach (var value in args) if (value.StartsWith(name + "=", StringComparison.Ordinal)) return value.Substring(name.Length + 1);
      return null;
    }
    public static bool HasRuntime() {
      try { return !String.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString(null)); }
      catch { return false; }
    }
    static int InstallRuntime() {
      try {
        if (HasRuntime()) return 0;
        string dir = Path.Combine(Path.GetTempPath(), "NextRuntime-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "MicrosoftEdgeWebview2Setup.exe");
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        using (var web = new WebClient()) web.DownloadFile("https://go.microsoft.com/fwlink/p/?LinkId=2124703", file);
        string check = "$s=Get-AuthenticodeSignature -LiteralPath '" + file.Replace("'", "''") + "'; if($s.Status -ne 'Valid' -or $s.SignerCertificate.Subject -notmatch 'Microsoft Corporation'){exit 1}";
        var verify = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(check))) { UseShellExecute = false, CreateNoWindow = true });
        verify.WaitForExit(); if (verify.ExitCode != 0) return 3;
        var install = Process.Start(new ProcessStartInfo(file, "/silent /install") { UseShellExecute = false, CreateNoWindow = true });
        install.WaitForExit(); return HasRuntime() ? 0 : 2;
      } catch { return 2; }
    }
    [STAThread]
    public static int Main(string[] args) {
      string exeDirectory = AppDomain.CurrentDomain.BaseDirectory;
      if (Array.IndexOf(args, "--check-runtime") >= 0) return HasRuntime() ? 0 : 1;
      if (Array.IndexOf(args, "--install-runtime") >= 0) return InstallRuntime();
      bool smoke = Array.IndexOf(args, "--smoke-webview") >= 0;
      bool resume = smoke && Array.IndexOf(args, "--smoke-resume") >= 0;
      string report = Option(args, "--report");
      string root = Store.DataDirectory(exeDirectory, Option(args, "--data-dir"));
      try {
        if (!HasRuntime()) throw new InvalidOperationException("需要 Microsoft Edge WebView2 运行时，请重新运行安装程序。");
        if (smoke) {
          if (String.IsNullOrWhiteSpace(Option(args, "--data-dir"))) throw new InvalidOperationException("Smoke test needs an explicit data directory.");
          if (resume) {
            if (!File.Exists(Path.Combine(root, "smoke-test.flag")) || !File.Exists(Path.Combine(root, "tasknest.json"))) throw new InvalidOperationException("Smoke restart needs its existing isolated profile.");
          } else if (Directory.Exists(root)) throw new InvalidOperationException("Smoke test needs a fresh data directory.");
        }
        var store = new Store(root);
        if (smoke && !resume) {
          store.Save(Json.Decode("{\"version\":1,\"activeCat\":\"work\",\"showDone\":true,\"categories\":[{\"id\":\"today\",\"name\":\"今天\",\"icon\":\"\"},{\"id\":\"work\",\"name\":\"工作\",\"icon\":\"\"},{\"id\":\"research\",\"name\":\"科研\",\"icon\":\"\"},{\"id\":\"personal\",\"name\":\"生活\",\"icon\":\"\"}],\"tasks\":[{\"id\":\"sample-one\",\"catId\":\"work\",\"title\":\"整理项目记录\",\"done\":false,\"date\":\"\",\"time\":\"\",\"desc\":\"\",\"notes\":\"\",\"priority\":\"none\",\"tags\":[],\"subtasks\":[],\"createdAt\":1},{\"id\":\"sample-two\",\"catId\":\"research\",\"title\":\"完成研究笔记\",\"done\":true,\"date\":\"\",\"time\":\"\",\"desc\":\"\",\"notes\":\"\",\"priority\":\"none\",\"tags\":[],\"subtasks\":[],\"createdAt\":1}]}"));
          File.WriteAllText(store.FilePath("smoke-test.flag"), "Next isolated native UI test");
        }
        string identity;
        using (var hash = SHA256.Create()) identity = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(root.ToLowerInvariant()))).Replace("-", "").Substring(0, 24);
        bool created = true;
        using (var mutex = smoke ? null : new Mutex(true, "Local\\SmushDown.Next." + identity, out created)) {
          if (!smoke && !created) { Win32.PostMessage(new IntPtr(0xffff), Win32.RegisterWindowMessage("SmushDown.Next.Show." + identity), IntPtr.Zero, IntPtr.Zero); return 0; }
          var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
          var window = new MainWindow(store, exeDirectory, identity, smoke, report, resume);
          application.DispatcherUnhandledException += (sender, error) => { window.Fail(error.Exception); error.Handled = true; };
          application.Run(window);
          return window.ExitCode;
        }
      } catch (Exception error) {
        if (smoke && !String.IsNullOrEmpty(report)) File.WriteAllText(report, Json.Encode(new { ok = false, error = error.ToString() }));
        else MessageBox.Show(error.Message, "Next", MessageBoxButton.OK, MessageBoxImage.Error);
        return 1;
      }
    }
  }
}
