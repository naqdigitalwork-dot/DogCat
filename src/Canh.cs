using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

// Chương trình canh: đợi MousePals thoát (kể cả bị tắt ngang) rồi trả lại con trỏ Windows.
static class Canh
{
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint p, IntPtr v, uint winini);

    [STAThread]
    static void Main(string[] args)
    {
        int pid;
        if (args.Length > 0 && int.TryParse(args[0], out pid))
        {
            try { using (Process p = Process.GetProcessById(pid)) p.WaitForExit(); }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
        }
        SystemParametersInfo(0x57, 0, IntPtr.Zero, 0);
    }
}
