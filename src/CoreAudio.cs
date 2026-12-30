using System;
using System.Runtime.InteropServices;
using System.Threading;

// Windows SDK interfaces in vtable order. Unused slots are placeholders only.
// See mmdeviceapi.h, audiopolicy.h and audioclient.h.
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices
{
    void Enum(int flow, int state, out Collection items);
}
[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Collection
{
    void Count(out int n);
    void Item(int i, out Device d);
}
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device
{
    void Activate(ref Guid id, int ctx, IntPtr p, out Manager m);
    void Store();
    void Id([MarshalAs(UnmanagedType.LPWStr)] out string id);
}
[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Manager
{
    void UnusedGetAudioSessionControl();
    void UnusedGetSimpleAudioVolume();
    void List(out Sessions s);
    void Register(Listener l);
    void Unregister(Listener l);
}
[ComVisible(true), Guid("641DD20B-4D41-49CC-ABA3-174B9477BB08"),
 InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface Listener
{
    [PreserveSig]
    int Created(IntPtr s);
}
[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public class Signal : Listener
{
    public AutoResetEvent changed = new AutoResetEvent(false);
    public int Created(IntPtr s)
    {
        changed.Set();
        return 0;
    }
}
[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Sessions
{
    void Count(out int n);
    void Item(int i, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}
[ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Control2
{
    void State(out int state);
    void UnusedGetDisplayName();
    void UnusedSetDisplayName();
    void UnusedGetIconPath();
    void UnusedSetIconPath();
    void UnusedGetGroupingParam();
    void UnusedSetGroupingParam();
    void UnusedRegisterAudioSessionNotification();
    void UnusedUnregisterAudioSessionNotification();
    void Id([MarshalAs(UnmanagedType.LPWStr)] out string id);
    void Instance([MarshalAs(UnmanagedType.LPWStr)] out string id);
    [PreserveSig]
    int Pid(out int pid);
}
[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Volume
{
    void UnusedSetMasterVolume();
    void UnusedGetMasterVolume();
    void Set(int mute, IntPtr ctx);
    void Get(out int mute);
}
