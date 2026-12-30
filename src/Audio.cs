using System;

using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;

class Audio
{
    public readonly Signal signal = new Signal();
    public volatile string[] rules = new string[0];
    public volatile bool stop;
    public Action<string, string[]> report;
    public Action<string> log;
    public Action<string, int> muted = delegate {};
    Dictionary<string, Manager> managers = new Dictionary<string, Manager>();
    // Only restore session instances for which we confirmed a mute change.
    readonly HashSet<string> owned = new HashSet<string>();
    readonly HashSet<string> seen = new HashSet<string>();
    Devices dev;
    static void Free(object o)
    {
        if (o != null)
            Marshal.ReleaseComObject(o);
    }
    void Drop(string id)
    {
        Manager m = managers[id];
        try
        {
            m.Unregister(signal);
        }
        catch (COMException)
        {
        }
        Free(m);
        managers.Remove(id);
    }
    void Refresh()
    {
        if (dev == null)
            dev = (Devices)Activator.CreateInstance(
                Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
        Collection list;
        dev.Enum(0, 1, out list);
        try
        {
            int n;
            list.Count(out n);
            var ids = new HashSet<string>();
            for (int i = 0; i < n; i++)
            {
                Device d;
                list.Item(i, out d);
                try
                {
                    string id;
                    d.Id(out id);
                    ids.Add(id);
                    if (!managers.ContainsKey(id))
                    {
                        Manager m;
                        Guid g = typeof(Manager).GUID;
                        d.Activate(ref g, 23, IntPtr.Zero, out m);
                        try
                        {
                            m.Register(signal);
                        }
                        catch (COMException)
                        {
                            log(Theme.T("Ilmoitus ei onnistunut, käytössä määräaikaistarkistus.",
                                        "Session notifications unavailable. Polling enabled."));
                        }
                        managers.Add(id, m);
                    }
                }
                catch (COMException)
                {
                    errors++;
                }
                finally
                {
                    Free(d);
                }
            }
            foreach (string id in managers.Keys.Except(ids).ToArray())
                Drop(id);
        }
        finally
        {
            Free(list);
        }
    }
    static Audio()
    {
    }
    public static readonly string Editor = Theme.T("Unity-editorit", "Unity editors"),
                                  Games = Theme.T("Erilliset Unity-pelit", "Standalone Unity games"),
                                  Godot = "Godot";
    // Query only the image path. No PROCESS_VM_READ or write permissions.
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern Microsoft.Win32.SafeHandles.SafeProcessHandle OpenProcess(uint rights, bool inherit,
                                                                            int pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool QueryFullProcessImageName(Microsoft.Win32.SafeHandles.SafeProcessHandle handle,
                                                 uint flags, System.Text.StringBuilder path, ref int length);

    internal static bool IsUnityGame(int pid)
    {
        const uint QueryLimitedInformation = 0x1000;
        using (var handle = OpenProcess(QueryLimitedInformation, false, pid))
        {
            if (handle.IsInvalid)
                return false;
            int length = 32768;
            var buffer = new System.Text.StringBuilder(length);
            if (!QueryFullProcessImageName(handle, 0, buffer, ref length))
                return false;
            string path = buffer.ToString();
            if (path.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(path)).DriveType != DriveType.Fixed)
                return false;
            string dir = Path.GetDirectoryName(path);
            return File.Exists(Path.Combine(dir, "UnityPlayer.dll")) &&
                   Directory.Exists(Path.Combine(dir, Path.GetFileNameWithoutExtension(path) + "_Data"));
        }
    }
    readonly Dictionary<string, bool> gameCache = new Dictionary<string, bool>();
    bool ShouldMute(string name, string key, int pid, string[] checks)
    {
        if (Match(name, checks))
            return true;
        if (!checks.Contains(Games))
            return false;
        bool game;
        if (!gameCache.TryGetValue(key, out game))
            gameCache[key] = game = IsUnityGame(pid);
        return game;
    }
    internal static bool Match(string name, string[] checks)
    {
        if (checks.Contains(name, StringComparer.OrdinalIgnoreCase))
            return true;
        string lower = name.ToLowerInvariant();
        if (lower == "unity.exe" && checks.Contains(Editor))
            return true;
        if ((lower == "godot.exe" || lower.StartsWith("godot_v") || lower == "godot_console.exe" ||
             lower == "godot4.exe" || lower == "godot3.exe") &&
            checks.Contains(Godot))
            return true;
        return false;
    }
    int errors;
    List<string> rows = new List<string>();
    void Inspect(object o, string[] checks)
    {
        var c = (Control2)o;
        int pid, state;
        c.State(out state);
        if (state == 2)
            return;
        if (c.Pid(out pid) != 0 || pid <= 0)
            return;
        string key;
        c.Instance(out key);
        seen.Add(key);
        string name;
        using (var p = Process.GetProcessById(pid)) name = p.ProcessName + ".exe";
        bool target = ShouldMute(name, key, pid, checks);
        var v = (Volume)o;
        int mute;
        v.Get(out mute);
        if (target && mute == 0)
        {
            v.Set(1, IntPtr.Zero);
            v.Get(out mute);
            if (mute != 0)
            {
                owned.Add(key);
                log(Theme.T("Mykistetty   ", "Muted   ") + name + "   PID " + pid);
                muted(name, pid);
            }
            else
                errors++;
        }
        if (!target && owned.Contains(key))
        {
            if (mute != 0)
            {
                v.Set(0, IntPtr.Zero);
                v.Get(out mute);
                if (mute == 0)
                    log(Theme.T("Mykistys poistettu   ", "Restored   ") + name + "   PID " + pid);
            }
            if (mute == 0)
                owned.Remove(key);
            else
                errors++;
        }
        rows.Add(name + "   ·   " + pid + "   ·   " +
                 (mute != 0 ? (owned.Contains(key) ? Theme.T("Mykistetty", "Muted")
                                                   : Theme.T("Jo mykistetty", "Already muted"))
                            : (target ? Theme.T("Mykistys kesken", "Pending")
                                      : Theme.T("Ei mykistetty", "Unmuted"))));
    }
    public void Scan()
    {
        rows.Clear();
        seen.Clear();
        errors = 0;
        string[] checks = stop ? new string[0] : rules;
        try
        {
            Refresh();
        }
        catch (COMException)
        {
            errors++;
            Free(dev);
            dev = null;
        }
        foreach (string id in managers.Keys.ToArray())
        {
            Sessions s = null;
            try
            {
                managers[id].List(out s);
                int n;
                s.Count(out n);
                for (int i = 0; i < n; i++)
                {
                    object o = null;
                    try
                    {
                        s.Item(i, out o);
                        Inspect(o, checks);
                    }
                    catch (ArgumentException)
                    {
                    }
                    catch (InvalidOperationException)
                    {
                    }
                    catch (COMException)
                    {
                        errors++;
                    }
                    catch (System.ComponentModel.Win32Exception)
                    {
                        errors++;
                    }
                    catch (IOException)
                    {
                        errors++;
                    }
                    catch (UnauthorizedAccessException)
                    {
                        errors++;
                    }
                    catch (InvalidCastException)
                    {
                        errors++;
                    }
                    finally
                    {
                        Free(o);
                    }
                }
            }
            catch (COMException)
            {
                errors++;
                Drop(id);
            }
            finally
            {
                Free(s);
            }
        }
        if (errors == 0)
            owned.IntersectWith(seen);
        foreach (var key in gameCache.Keys.Where(k => !seen.Contains(k)).ToArray())
            gameCache.Remove(key);
        rows.Sort();
        string status = Theme.T("Säännöt ", "Rules ") + checks.Length + "     /     " +
                        Theme.T("Mykistetty ", "Muted ") +
                        rows.Count(x => x.EndsWith("·   " + Theme.T("Mykistetty", "Muted"))) + "     /     " +
                        Theme.T("Laitteet ", "Devices ") + managers.Count;
        if (errors > 0)
            status += Theme.T("     /     Virheet ", "     /     Errors ") + errors;
        report(status, rows.ToArray());
    }
    public void Run()
    {
        while (!stop)
        {
            Scan();
            signal.changed.WaitOne(900);
        }
        Scan();
        foreach (string id in managers.Keys.ToArray())
            Drop(id);
        Free(dev);
    }
}
