using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;

namespace MousePals
{
    struct MouseEvent { public int Kind; public int Data; }   // Kind: 0 nhấn, 1 nhả, 2 cuộn

    // Nghe chuột toàn máy ở luồng riêng để không làm chuột bị trễ.
    sealed class MouseHook : IDisposable
    {
        public readonly ConcurrentQueue<MouseEvent> Events = new ConcurrentQueue<MouseEvent>();
        public readonly AutoResetEvent Signal = new AutoResetEvent(false);
        public long Moves;
        public bool Ok { get; private set; }
        readonly Native.HookProc proc; readonly Thread thread; readonly ManualResetEvent ready = new ManualResetEvent(false);
        IntPtr hook; uint tid;

        public MouseHook()
        {
            proc = OnMouse;
            thread = new Thread(Run); thread.IsBackground = true; thread.Priority = ThreadPriority.Highest; thread.Name = "MousePals chuột";
            thread.Start(); ready.WaitOne(3000);
        }

        void Run()
        {
            tid = Native.GetCurrentThreadId();
            hook = Native.SetWindowsHookEx(14, proc, Native.GetModuleHandle(null), 0);
            Ok = hook != IntPtr.Zero;
            ready.Set();
            Native.MSG m;
            while (Native.GetMessage(out m, IntPtr.Zero, 0, 0) > 0) Native.DispatchMessage(ref m);
            if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
        }

        IntPtr OnMouse(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int msg = w.ToInt32(), kind = -1, data = 0;
                switch (msg)
                {
                    case 0x200: Interlocked.Increment(ref Moves); Signal.Set(); break;
                    case 0x201: kind = 0; data = 0; break;
                    case 0x202: kind = 1; data = 0; break;
                    case 0x204: kind = 0; data = 1; break;
                    case 0x205: kind = 1; data = 1; break;
                    case 0x207: kind = 0; data = 2; break;
                    case 0x208: kind = 1; data = 2; break;
                    case 0x20A: kind = 2; data = (short)(Marshal.ReadInt32(l, 8) >> 16); break;
                }
                if (kind >= 0) { Events.Enqueue(new MouseEvent { Kind = kind, Data = data }); Signal.Set(); }
            }
            return Native.CallNextHookEx(hook, code, w, l);
        }

        public void Dispose()
        {
            if (tid != 0) Native.PostThreadMessage(tid, 0x12, IntPtr.Zero, IntPtr.Zero);
            thread.Join(1000);
        }
    }

    // Âm lượng loa mặc định qua Core Audio.
    static class Volume
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator { int EnumAudioEndpoints(int flow, int mask, out IntPtr devices); int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr n);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr n);
            [PreserveSig] int GetChannelCount(out uint n);
            [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid ctx);
            [PreserveSig] int SetMasterVolumeLevelScalar(float v, ref Guid ctx);
            [PreserveSig] int GetMasterVolumeLevel(out float db);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
            [PreserveSig] int SetChannelVolumeLevel(uint c, float db, ref Guid ctx);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint c, float v, ref Guid ctx);
            [PreserveSig] int GetChannelVolumeLevel(uint c, out float db);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint c, out float v);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid ctx);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
        }

        public static volatile float Level = -1;      // -1: chưa đọc được (máy không có loa)
        public static event Action<float> Changed;
        static readonly BlockingCollection<float> wanted = new BlockingCollection<float>();
        static Thread thread;

        static IAudioEndpointVolume Open()
        {
            object en = new DeviceEnumerator(), o; IMMDevice dev;
            try
            {
                ((IMMDeviceEnumerator)en).GetDefaultAudioEndpoint(0, 1, out dev);
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                int hr = dev.Activate(ref iid, 23, IntPtr.Zero, out o);
                Marshal.ReleaseComObject(dev);
                return hr == 0 ? (IAudioEndpointVolume)o : null;
            }
            catch (COMException) { return null; }
            finally { Marshal.ReleaseComObject(en); }
        }

        public static void Start()
        {
            if (thread != null) return;
            thread = new Thread(Loop); thread.IsBackground = true; thread.Name = "MousePals âm lượng"; thread.SetApartmentState(ApartmentState.MTA); thread.Start();
        }

        public static void Set(float v) { wanted.Add(M.Clamp01(v)); }

        static void Loop()
        {
            IAudioEndpointVolume ep = null; int age = 0; bool lastMute = false; float last = -1;
            Guid ctx = Guid.Empty;
            while (true)
            {
                float want;
                bool has = wanted.TryTake(out want, 80);
                while (has) { float more; if (!wanted.TryTake(out more)) break; want = more; }
                if (ep == null || ++age > 40)   // mở lại định kỳ để bám theo loa vừa đổi
                {
                    if (ep != null) Marshal.ReleaseComObject(ep);
                    ep = Open(); age = 0;
                    if (ep == null) { Level = -1; last = -1; Thread.Sleep(1500); continue; }
                }
                if (has) ep.SetMasterVolumeLevelScalar(want, ref ctx);
                float v; bool mute;
                if (ep.GetMasterVolumeLevelScalar(out v) != 0 || ep.GetMute(out mute) != 0) { Marshal.ReleaseComObject(ep); ep = null; continue; }
                Level = v;
                if (last >= 0 && (Math.Abs(v - last) > 0.004f || mute != lastMute)) { Action<float> h = Changed; if (h != null) h(mute ? 0 : v); }
                last = v; lastMute = mute;
            }
        }
    }
}
