using System.Runtime.InteropServices;

namespace LeapDeck.App.Platform;

/// <summary>Master volume of the current default playback device, through IAudioEndpointVolume.
/// The device is looked up on every call, so a headset plugged in later is the one controlled.</summary>
public sealed class MasterVolume : IDisposable
{
    private const int RenderFlow = 0;
    private const int ConsoleRole = 0;
    private const int ClsCtxAll = 0x17;
    private static readonly Guid EndpointVolumeId = typeof(IAudioEndpointVolume).GUID;

    private readonly IMMDeviceEnumerator _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();

    /// <summary>0..1, or 0 when there is no playback device.</summary>
    public double Get()
    {
        var endpoint = DefaultEndpoint();
        if (endpoint is null)
            return 0;
        try
        {
            Check(endpoint.GetMasterVolumeLevelScalar(out var level));
            return level;
        }
        finally
        {
            Marshal.ReleaseComObject(endpoint);
        }
    }

    /// <summary>Does nothing when there is no playback device.</summary>
    public void Set(double level)
    {
        var endpoint = DefaultEndpoint();
        if (endpoint is null)
            return;
        try
        {
            var context = Guid.Empty;
            Check(endpoint.SetMasterVolumeLevelScalar((float)Math.Clamp(level, 0, 1), ref context));
        }
        finally
        {
            Marshal.ReleaseComObject(endpoint);
        }
    }

    public void Dispose() => Marshal.ReleaseComObject(_enumerator);

    /// <summary>Null when no playback device is available. The caller releases the result.</summary>
    private IAudioEndpointVolume? DefaultEndpoint()
    {
        if (_enumerator.GetDefaultAudioEndpoint(RenderFlow, ConsoleRole, out var device) < 0)
            return null;
        try
        {
            var iid = EndpointVolumeId;
            return device.Activate(ref iid, ClsCtxAll, 0, out var endpoint) < 0 ? null : endpoint;
        }
        finally
        {
            Marshal.ReleaseComObject(device);
        }
    }

    private static void Check(int hresult) => Marshal.ThrowExceptionForHR(hresult);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out nint devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, nint activationParams, out IAudioEndpointVolume endpoint);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(nint notify);
        [PreserveSig] int UnregisterControlChangeNotify(nint notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid eventContext);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid eventContext);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
    }
}
