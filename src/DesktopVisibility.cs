using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Jugendhaus {
    // Explorer raises its desktop surface on Win+D. Reorder the widget after that
    // transition without activation, then return it to the normal window band.
    internal sealed class DesktopVisibility : IDisposable {
        private readonly Form widget;
        private readonly WinEvent callback;
        private readonly IntPtr hook;
        private readonly Timer settle = new Timer { Interval = 100 };
        private bool raised;

        internal DesktopVisibility(Form widget) {
            this.widget = widget;
            callback = ForegroundChanged;
            settle.Tick += (_, __) => {
                settle.Stop();
                if (!widget.IsHandleCreated || !widget.Visible) return;
                var foreground = GetForegroundWindow();
                if (!IsDesktop(foreground)) {
                    if (raised && foreground != IntPtr.Zero) {
                        // Keep an explicitly activated widget interactive (tray, drag, context menu).
                        Position(foreground == widget.Handle ? new IntPtr(-2) : new IntPtr(1));
                        raised = false;
                    }
                    return;
                }
                // A plain click on the desktop leaves Explorer behind normal windows.
                // Only raise the widget if the desktop has actually moved above it.
                if (raised || !IsBehind(widget.Handle, foreground)) return;
                if (IsIconic(widget.Handle)) ShowWindow(widget.Handle, 4); // SW_SHOWNOACTIVATE
                raised = Position(new IntPtr(-1)); // HWND_TOPMOST while Explorer shows the desktop
            };
            const uint foreground = 3;
            hook = SetWinEventHook(foreground, foreground, IntPtr.Zero, callback, 0, 0, 0);
            settle.Start();
        }

        private bool Position(IntPtr after) {
            const uint keepBoundsAndFocus = 0x0001 | 0x0002 | 0x0010;
            return SetWindowPos(widget.Handle, after, 0, 0, 0, 0, keepBoundsAndFocus);
        }

        private static bool IsBehind(IntPtr widget, IntPtr desktop) {
            bool seenDesktop = false;
            EnumWindows((window, _) => {
                if (window == desktop) seenDesktop = true;
                return window != widget;
            }, IntPtr.Zero);
            return seenDesktop;
        }

        private static bool IsDesktop(IntPtr window) {
            if (window == IntPtr.Zero) return false;
            if (window == GetShellWindow()) return true;
            var name = new StringBuilder(32);
            GetClassName(window, name, name.Capacity);
            return name.ToString() == "WorkerW" &&
                FindWindowEx(window, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero;
        }

        private void ForegroundChanged(IntPtr hookHandle, uint id, IntPtr window, int obj, int child, uint thread, uint time) {
            settle.Stop();
            if (raised || IsDesktop(window)) settle.Start();
        }

        public void Dispose() {
            if (hook != IntPtr.Zero) UnhookWinEvent(hook);
            settle.Dispose();
        }

        private delegate void WinEvent(IntPtr hook, uint id, IntPtr window, int obj, int child, uint thread, uint time);
        private delegate bool EnumWindow(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindow callback, IntPtr data);
        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEvent callback, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    }
}
