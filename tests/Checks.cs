using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;
using System.Diagnostics;
using System.Threading;

class Checks
{
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    static extern bool PlaySound(byte[] data, IntPtr module, int flags);

    static void Require(bool ok, string message)
    {
        if (!ok)
            throw new Exception(message);
        Console.WriteLine("PASS  " + message);
    }

    // Five seconds of silent 16-bit mono PCM. Never use a default system sound.
    static byte[] Silence()
    {
        using (var stream = new MemoryStream()) using (var w = new BinaryWriter(stream))
        {
            w.Write(0x46464952);
            w.Write(160036);
            w.Write(0x45564157);
            w.Write(0x20746d66);
            w.Write(16);
            w.Write(65537);
            w.Write(16000);
            w.Write(32000);
            w.Write(1048578);
            w.Write(0x61746164);
            w.Write(160000);
            w.Write(new byte[160000]);
            return stream.ToArray();
        }
    }
    static int Main()
    {
        try
        {
            Run();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
    static void Run()
    {
        Require(Audio.Match("UNITY.exe", new[] { Audio.Editor }), "Unity editor");
        Require(Audio.Match("Godot_v4.4-stable_win64.exe", new[] { Audio.Godot }), "Godot version");
        Require(!Audio.Match("UnityHub.exe", new[] { Audio.Editor }), "No Unity Hub");
        Require(!Audio.Match("Game2.exe", new[] { "game.exe" }), "Exact file name");
        Require(Audio.Match("Game.exe", new[] { "GAME.EXE" }), "Case insensitive");
        const string name = "HiljainenChecks.exe";
        int pid = Process.GetCurrentProcess().Id;
        Require(!Audio.IsUnityGame(pid), "Test runner is not a Unity build");
        string row = "";
        int count = 0;
        var owner = new Audio();
        owner.report = (status, lines) => row =
            lines.FirstOrDefault(x => x.StartsWith(name + "   ·   " + pid + "   ·")) ?? "";
        owner.log = delegate {};
        owner.muted = (exe, id) =>
        {
            if (id == pid)
                count++;
        };
        var other = new Audio { report = owner.report, log = owner.log };
        var pin = GCHandle.Alloc(Silence(), GCHandleType.Pinned);
        try
        {
            owner.Scan();
            Require(PlaySound((byte[])pin.Target, IntPtr.Zero, 7), "Silent playback started");
            owner.signal.changed.WaitOne(1200);
            owner.Scan();
            Require(row.EndsWith("Ei mykistetty"), "Test process starts unmuted");
            owner.rules = new[] { name };
            owner.Scan();
            owner.Scan();
            Require(row.EndsWith("·   Mykistetty") && count == 1, "One confirmed mute and one notification");
            other.rules = new[] { name };
            other.Scan();
            other.stop = true;
            other.Run();
            Require(row.EndsWith("Jo mykistetty"), "Second observer leaves pre-muted audio alone");
            owner.stop = true;
            owner.Run();
            Require(row.EndsWith("Ei mykistetty"), "Owner restores its session on exit");
        }
        finally
        {
            if (!owner.stop)
            {
                owner.stop = true;
                owner.Run();
            }
            PlaySound(null, IntPtr.Zero, 0);
            pin.Free();
        }
    }
}
