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
                            log("Ilmoitus ei onnistunut, käytössä määräaikaistarkistus.");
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
    public const string Editor = "Unity-editorit", Games = "Erilliset Unity-pelit",
                        Godot = "Godot ja Godot-versiot";
    internal static bool Match(string name, int pid, string[] checks)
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
        if (!checks.Contains(Games))
            return false;
        using (var p = Process.GetProcessById(pid))
        {
            string path = p.MainModule.FileName;
            if (path.StartsWith(@"\\") ||
                new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network)
                return false;
            string dir = Path.GetDirectoryName(path);
            return File.Exists(Path.Combine(dir, "UnityPlayer.dll")) &&
                   Directory.Exists(Path.Combine(dir, Path.GetFileNameWithoutExtension(path) + "_Data"));
        }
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
        bool target = Match(name, pid, checks);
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
                log("Mykistetty   " + name + "   PID " + pid);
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
                    log("Mykistys poistettu   " + name + "   PID " + pid);
            }
            if (mute == 0)
                owned.Remove(key);
            else
                errors++;
        }
        rows.Add(name + "   ·   " + pid + "   ·   " +
                 (mute != 0 ? (owned.Contains(key) ? "Mykistetty" : "Jo mykistetty")
                            : (target ? "Mykistys kesken" : "Ei mykistetty")));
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
        rows.Sort();
        report(checks.Length + " sääntöä päällä    /    " + rows.Count(x => x.EndsWith("·   Mykistetty")) +
                   " mykistetty    /    " + managers.Count + " toistolaitetta" +
                   (errors > 0 ? "    /    Virheitä " + errors : ""),
               rows.ToArray());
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
