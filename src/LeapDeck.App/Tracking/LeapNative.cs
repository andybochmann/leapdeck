using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using LeapDeck.Core.Hands;

namespace LeapDeck.App.Tracking;

/// <summary>Hand-written binding to the parts of LeapC.h that LeapDeck reads. Structs are pack(1), x64.</summary>
internal static class LeapNative
{
    private const string Library = "LeapC";

    public const uint Success = 0;
    public const uint TimedOut = 0xE2010004;
    public const int ConnectionEvent = 1;
    public const int ConnectionLostEvent = 2;
    public const int DeviceEvent = 3;
    public const int TrackingEvent = 0x100;
    public const int DeviceLostEvent = 0x104;
    public const ulong BackgroundFramesPolicy = 1;

    private const int TrackingHandCount = 32;
    private const int TrackingHands = 36;
    private const int HandSize = 1084;
    private const int HandType = 8;
    private const int HandPinch = 32;
    private const int HandGrab = 36;
    private const int Palm = 40;
    private const int PalmVelocity = Palm + 24;
    private const int PalmNormal = Palm + 36;

    private static string? _dllPath;

    static LeapNative() => NativeLibrary.SetDllImportResolver(typeof(LeapNative).Assembly, Resolve);

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public readonly struct ConnectionMessage
    {
        public readonly uint Size;
        public readonly int Type;
        public readonly nint Event;
        public readonly uint DeviceId;
    }

    public static string DllPath(string? sdkFolder) =>
        Path.Combine(sdkFolder ?? DefaultFolder(), "LeapC.dll");

    /// <summary>Points the P/Invoke binding at this DLL. Only the first successful load counts for the process.</summary>
    public static void UseDll(string dllPath) => _dllPath = dllPath;

    [DllImport(Library)] public static extern uint LeapCreateConnection(nint config, out nint connection);
    [DllImport(Library)] public static extern uint LeapOpenConnection(nint connection);
    [DllImport(Library)] public static extern uint LeapPollConnection(nint connection, uint timeoutMs, out ConnectionMessage message);
    [DllImport(Library)] public static extern uint LeapSetPolicyFlags(nint connection, ulong set, ulong clear);
    [DllImport(Library)] public static extern void LeapCloseConnection(nint connection);
    [DllImport(Library)] public static extern void LeapDestroyConnection(nint connection);

    /// <summary>Copies the hands out of a tracking event. The event is only valid until the next poll.</summary>
    public static IReadOnlyList<HandFrame> ReadHands(nint trackingEvent)
    {
        var count = Marshal.ReadInt32(trackingEvent, TrackingHandCount);
        var hands = Marshal.ReadIntPtr(trackingEvent, TrackingHands);
        return [.. Enumerable.Range(0, count).Select(i => ReadHand(hands + i * HandSize))];
    }

    private static HandFrame ReadHand(nint hand)
    {
        var velocity = ReadVector(hand, PalmVelocity);
        var speed = MathF.Sqrt(velocity.X * velocity.X + velocity.Y * velocity.Y + velocity.Z * velocity.Z);
        return new HandFrame(ReadVector(hand, Palm), speed, ReadVector(hand, PalmNormal).Y,
                             ReadFloat(hand, HandGrab), ReadFloat(hand, HandPinch),
                             Marshal.ReadInt32(hand, HandType) == 0 ? Handedness.Left : Handedness.Right);
    }

    private static Vec3 ReadVector(nint p, int offset) =>
        new(ReadFloat(p, offset), ReadFloat(p, offset + 4), ReadFloat(p, offset + 8));

    private static float ReadFloat(nint p, int offset) => BitConverter.Int32BitsToSingle(Marshal.ReadInt32(p, offset));

    private static string DefaultFolder() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Ultraleap", "LeapSDK", "lib", "x64");

    private static nint Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath) =>
        name == Library && _dllPath is { } path && NativeLibrary.TryLoad(path, out var handle) ? handle : 0;
}
