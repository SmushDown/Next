using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace NextDesktop {
  public static class Json {
    public static JavaScriptSerializer Serializer() { return new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024, RecursionLimit = 128 }; }
    public static string Encode(object value) { return Serializer().Serialize(value); }
    public static object Decode(string text) { return Serializer().DeserializeObject(text); }
    public static Dictionary<string, object> Object(string text) { return Decode(text) as Dictionary<string, object>; }
  }

  public sealed class Store {
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool MoveFileEx(string existing, string destination, uint flags);
    public readonly string Root;
    bool backedUp;
    public Store(string root) { Root = Path.GetFullPath(root); Directory.CreateDirectory(Root); }
    public string FilePath(string name) { return Path.Combine(Root, name); }
    public static bool ValidData(object value) {
      var data = value as Dictionary<string, object>;
      return data != null && data.ContainsKey("categories") && data.ContainsKey("tasks") &&
        data["categories"] is IList && data["tasks"] is IList;
    }
    public object Load() {
      var candidates = new[] { FilePath("tasknest.json"), FilePath("tasknest.json.tmp"), FilePath("tasknest.bak.json") };
      if (!candidates.Any(File.Exists)) return new { status = "empty" };
      foreach (var candidate in candidates) {
        if (!File.Exists(candidate)) continue;
        try {
          if (new FileInfo(candidate).Length > 16 * 1024 * 1024) continue;
          string text = File.ReadAllText(candidate, Encoding.UTF8);
          object data = Json.Decode(text);
          if (!ValidData(data)) continue;
          BackupOnce(text);
          return new { status = "ok", data = data };
        } catch { }
      }
      return new { status = "error" };
    }
    void BackupOnce(string text) {
      if (backedUp) return;
      backedUp = true;
      try {
        WriteSafe(FilePath("tasknest.bak.json"), text);
        string dir = FilePath("backups"); Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "tasknest-" + DateTime.UtcNow.ToString("yyyy-MM-dd") + ".json"), text, new UTF8Encoding(false));
        var old = Directory.GetFiles(dir, "tasknest-*.json").OrderByDescending(p => p, StringComparer.Ordinal).Skip(7);
        foreach (var file in old) File.Delete(file);
      } catch { }
    }
    public bool Save(object data) {
      if (!ValidData(data)) throw new InvalidDataException("Invalid task data; existing file was preserved.");
      WriteSafe(FilePath("tasknest.json"), Json.Encode(data));
      return true;
    }
    public Dictionary<string, object> ReadPrefs() {
      try { return Json.Object(File.ReadAllText(FilePath("window.json"), Encoding.UTF8)) ?? new Dictionary<string, object>(); }
      catch { return new Dictionary<string, object>(); }
    }
    public void SavePrefs(Dictionary<string, object> prefs) { WriteSafe(FilePath("window.json"), Json.Encode(prefs)); }
    public static void WriteSafe(string file, string text) {
      Exception error = null;
      for (int i = 0; i < 5; i++) {
        try {
          File.WriteAllText(file + ".tmp", text, new UTF8Encoding(false));
          // Same-volume rename replaces the destination atomically and flushes the move.
          if (!MoveFileEx(file + ".tmp", file, 0x1 | 0x8))
            throw new IOException("Atomic file replacement failed.", new Win32Exception(Marshal.GetLastWin32Error()));
          return;
        } catch (IOException ex) { error = ex; Thread.Sleep(40 * (i + 1)); }
      }
      throw new IOException("Could not save " + Path.GetFileName(file), error);
    }
    public static string DataDirectory(string exeDirectory, string explicitDirectory) {
      if (!String.IsNullOrEmpty(explicitDirectory)) return Path.GetFullPath(explicitDirectory);
      return File.Exists(Path.Combine(exeDirectory, "installed.flag"))
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Next")
        : Path.Combine(exeDirectory, "data");
    }
  }
}
