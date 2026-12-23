using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace IPSwitcher
{
    internal static class Program
    {
        private const string MutexName = "Local\\IPSwitcher_SingleInstance_v1";
        private const int WmRestore = 0x0400 + 100;
        private static Mutex instanceMutex;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            instanceMutex = new Mutex(true, MutexName, out createdNew);
            if (!createdNew)
            {
                IntPtr existing = FindWindow(null, "IP 切换器");
                if (existing != IntPtr.Zero)
                {
                    ShowWindow(existing, 9);
                    PostMessage(existing, WmRestore, IntPtr.Zero, IntPtr.Zero);
                    SetForegroundWindow(existing);
                }
                return;
            }

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
            finally
            {
                instanceMutex.ReleaseMutex();
                GC.KeepAlive(instanceMutex);
            }
        }
    }
}
