using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace LayoutSwitch
{
    internal static class WindowsInput
    {
        internal const int HotkeyMessage = 0x0312;
        internal const uint NoRepeat = 0x4000;

        internal static bool IsDown(Keys key)
        {
            return GetAsyncKeyState((int)key) < 0;
        }

        internal static bool ModifiersDown()
        {
            return IsDown(Keys.ControlKey) || IsDown(Keys.ShiftKey) || IsDown(Keys.Menu)
                || IsDown(Keys.LWin) || IsDown(Keys.RWin);
        }

        internal static bool SendControl(Keys key)
        {
            var events = new[]
            {
                CreateKey(Keys.ControlKey, false),
                CreateKey(key, false),
                CreateKey(key, true),
                CreateKey(Keys.ControlKey, true)
            };
            uint sent = SendInput((uint)events.Length, events, Marshal.SizeOf(typeof(Input)));
            if (sent > 0 && sent < events.Length)
            {
                var releases = new[] { CreateKey(key, true), CreateKey(Keys.ControlKey, true) };
                SendInput((uint)releases.Length, releases, Marshal.SizeOf(typeof(Input)));
            }
            return sent == events.Length;
        }

        internal static IntPtr FocusedControl(IntPtr window)
        {
            if (window == IntPtr.Zero)
                return IntPtr.Zero;

            uint process;
            uint thread = GetWindowThreadProcessId(window, out process);
            var info = new GuiThreadInfo { Size = Marshal.SizeOf(typeof(GuiThreadInfo)) };
            return thread != 0 && GetGUIThreadInfo(thread, ref info) ? info.Focus : IntPtr.Zero;
        }

        internal static bool IsTerminal(IntPtr window)
        {
            var name = new StringBuilder(256);
            GetClassName(window, name, name.Capacity);
            switch (name.ToString())
            {
                case "ConsoleWindowClass":
                case "CASCADIA_HOSTING_WINDOW_CLASS":
                case "VirtualConsoleClass":
                case "mintty":
                    return true;
                default:
                    return false;
            }
        }

        private static Input CreateKey(Keys key, bool release)
        {
            return new Input
            {
                Type = 1,
                Value = new InputValue
                {
                    Keyboard = new KeyboardInput { Key = (ushort)key, Flags = release ? 2u : 0u }
                }
            };
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GuiThreadInfo
        {
            internal int Size;
            internal uint Flags;
            internal IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
            internal int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Input
        {
            internal uint Type;
            internal InputValue Value;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputValue
        {
            [FieldOffset(0)] internal KeyboardInput Keyboard;
            [FieldOffset(0)] internal MouseInput Mouse;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KeyboardInput
        {
            internal ushort Key, Scan;
            internal uint Flags, Time;
            internal UIntPtr ExtraInfo;
        }

        // INPUT has the size of its largest union member on each architecture.
        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput
        {
            internal int X, Y;
            internal uint Data, Flags, Time;
            internal UIntPtr ExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool UnregisterHotKey(IntPtr window, int id);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll")]
        private static extern uint SendInput(uint count, Input[] inputs, int inputSize);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        [DllImport("user32.dll")]
        private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
    }
}
