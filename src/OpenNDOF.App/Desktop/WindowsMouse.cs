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
