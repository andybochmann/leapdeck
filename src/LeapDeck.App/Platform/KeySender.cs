using System.Runtime.InteropServices;
using LeapDeck.Core.Settings;

namespace LeapDeck.App.Platform;

public static class KeySender
{
    private const int InputMouse = 0;
    private const int InputKeyboard = 1;
    private const uint KeyUp = 0x0002;
    private const uint ExtendedKey = 0x0001;
    private const uint MouseWheel = 0x0800;

    private static readonly HashSet<ushort> ExtendedKeys =
        [0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E, 0x5B, 0x5C];

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int Dx, Dy;
        public int MouseData;
        public uint Flags, Time;
        public nint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey, ScanCode;
        public uint Flags, Time;
        public nint ExtraInfo;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MouseInput Mouse;
        [FieldOffset(0)] public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public int Type;
        public InputUnion Data;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    /// <summary>Presses the keys in order, then releases them in reverse order.</summary>
    public static void Send(KeyChord chord)
    {
        var down = chord.VirtualKeys.Select(vk => Key(vk, up: false));
        var up = chord.VirtualKeys.Reverse().Select(vk => Key(vk, up: true));
        Dispatch([.. down, .. up]);
    }

    /// <summary>Positive values turn the wheel away from the user. 120 is one notch.</summary>
    public static void Scroll(int wheelUnits) =>
        Dispatch([new Input { Type = InputMouse, Data = new() { Mouse = new() { MouseData = wheelUnits, Flags = MouseWheel } } }]);

    /// <summary>An input event with no effect. It makes this process the one that received the last input,
    /// which Windows requires before it lets a background process set the foreground window.</summary>
    internal static void SendEmptyInput() => Dispatch([new Input { Type = InputMouse }]);

    private static Input Key(ushort vk, bool up)
    {
        var flags = (up ? KeyUp : 0) | (ExtendedKeys.Contains(vk) ? ExtendedKey : 0);
        return new Input { Type = InputKeyboard, Data = new() { Keyboard = new() { VirtualKey = vk, Flags = flags } } };
    }

    private static void Dispatch(Input[] inputs) => SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
}
