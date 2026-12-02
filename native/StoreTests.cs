using System;
using System.Collections.Generic;
using System.IO;
using NextDesktop;
public static class StoreTests {
  static void Check(bool value, string message) { if (!value) throw new Exception(message); }
  public static int Main(string[] args) {
    try {
      string root = args[0]; if (Directory.Exists(root)) throw new Exception("Test directory already exists.");
      var store = new Store(root);
      Check(Json.Object(Json.Encode(store.Load()))["status"].ToString() == "empty", "fresh profile");
      object first = Json.Decode("{\"categories\":[{\"id\":\"work\",\"name\":\"工作\"}],\"tasks\":[{\"id\":\"one\",\"title\":\"保留任务\",\"notes\":\"测试备注\"}]}");
      store.Save(first);
      var loaded = Json.Object(Json.Encode(store.Load())); Check(loaded["status"].ToString() == "ok", "load saved profile");
      Check(File.Exists(store.FilePath("tasknest.bak.json")), "rolling backup");
      store.Save(first); Check(!File.Exists(store.FilePath("tasknest.json.tmp")), "atomic replacement finished");
      string before = File.ReadAllText(store.FilePath("tasknest.json"));
      try { store.Save(new Dictionary<string, object>()); throw new Exception("invalid data accepted"); } catch (InvalidDataException) { }
      Check(File.ReadAllText(store.FilePath("tasknest.json")) == before, "invalid save preserves data");
      File.WriteAllText(store.FilePath("tasknest.json"), "broken");
      Check(Json.Object(Json.Encode(store.Load()))["status"].ToString() == "ok", "backup recovery");
      store.SavePrefs(new Dictionary<string, object> { { "pinned", true }, { "autoStart", false } });
      Check((bool)store.ReadPrefs()["pinned"], "preference persistence");
      Check(Store.DataDirectory(root, null) == Path.Combine(root, "data"), "portable data compatibility");
      File.WriteAllText(Path.Combine(root, "installed.flag"), "test");
      Check(Store.DataDirectory(root, null) == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Next"), "installed profile location");
      Console.WriteLine("PASS: native atomic save, validation, recovery, preferences and data paths"); return 0;
    } catch (Exception error) { Console.Error.WriteLine(error); return 1; }
  }
}
