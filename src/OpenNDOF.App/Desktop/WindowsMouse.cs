using System.Runtime.InteropServices;

namespace OpenNDOF.App.Desktop;

internal sealed class WindowsMouse : IMouseOutput
{
    // MOUSEINPUT is the largest member of the native INPUT union.
    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputData Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputData
    {
        [FieldOffset(0)] public MouseInput Mouse;
        [FieldOffset(0)] public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey, Scan;
        public uint Flags, Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X, Y, Data;
        public uint Flags, Time;
        public nuint ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, ref Input input, int size);

    [DllImport("user32.dll", EntryPoint = "SendInput")]
    private static extern uint SendBatch(uint count, [In] Input[] inputs, int size);

    // ResonantFlux/Radial uses SC029 & r. Send the physical prefix, independent of layout.
    internal static bool SendRadialShortcut()
    {
        static Input Stroke(ushort key, ushort scan, uint flags) => new()
        {
            Type = 1, Data = new() { Keyboard = new() { VirtualKey = key, Scan = scan, Flags = flags } }
        };
        Input[] keys = [Stroke(0, 0x29, 8), Stroke(0x52, 0x13, 0),
                        Stroke(0x52, 0x13, 2), Stroke(0, 0x29, 10)];
        int size = Marshal.SizeOf<Input>();
        uint sent = SendBatch(4, keys, size);
        if (sent == 2) SendInput(1, ref keys[2], size);
        if (sent is > 0 and < 4) SendInput(1, ref keys[3], size);
        return sent == 4;
    }

    private static bool Send(uint flags, int x = 0, int y = 0, int data = 0)
    {
        var input = new Input();
        input.Data.Mouse = new() { X = x, Y = y, Flags = flags, Data = data };
        return SendInput(1, ref input, Marshal.SizeOf<Input>()) == 1;
    }

    public bool Key(int virtualKey, bool down)
    {
        bool extended = virtualKey is >= 33 and <= 40 or 45 or 46 or 91;
        var input = new Input { Type = 1 };
        input.Data.Keyboard = new()
        {
            VirtualKey = (ushort)virtualKey,
            Flags = (extended ? 1u : 0u) | (down ? 0u : 2u)
        };
        return SendInput(1, ref input, Marshal.SizeOf<Input>()) == 1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }
    private Point _origin;
    private nint _window;
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out int pid);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);

    public bool BeginGesture(bool photoshop)
    {
        if (GetAsyncKeyState(1) < 0 || GetAsyncKeyState(17) < 0 || GetAsyncKeyState(32) < 0) return false;
        _window = GetForegroundWindow();
        if (!photoshop) return _window != 0;
        if (_window == 0 || !GetCursorPos(out _origin) ||
            GetAncestor(WindowFromPoint(_origin), 2) != _window) return false;
        GetWindowThreadProcessId(_window, out int pid);
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(pid);
            return Photoshop.Matches(process.ProcessName);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    public bool GestureFocused => _window == GetForegroundWindow();

    public void RestorePointer()
    {
        if (_window == GetForegroundWindow()) SetCursorPos(_origin.X, _origin.Y);
    }

    public void WheelDelta(int delta) => Send(0x0800u, data: delta);
    public void Move(int x, int y) => Send(0x0001, x, y);
    public void Scroll(int ticks, bool horizontal) => Send(horizontal ? 0x1000u : 0x0800u, data: ticks * 120);
    public bool Button(ButtonTarget target, bool down) => target switch
    {
        ButtonTarget.Left => Send(down ? 0x02u : 0x04u),
        ButtonTarget.Right => Send(down ? 0x08u : 0x10u),
        ButtonTarget.Middle => Send(down ? 0x20u : 0x40u),
        _ => false
    };
}
