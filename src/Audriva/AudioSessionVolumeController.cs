using System.Runtime.InteropServices;

namespace Audriva;

/// <summary>
/// Controls only audio sessions owned by Audriva. It deliberately refuses to
/// change the output endpoint volume or sessions owned by other processes.
/// AudioPlaybackConnection does not expose a per-connection volume property;
/// this uses Core Audio's per-session volume when Windows exposes a distinct
/// Audriva session for the incoming stream.
/// </summary>
internal sealed class AudioSessionVolumeController : IDisposable
{
    private const int AudclntSNoSingleProcess = 0x0889000D;

    private readonly List<IAudioSessionControl2> _sessions = new();
    private bool _disposed;

    public AudioSessionSnapshot Refresh()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ReleaseSessions();

        IMMDeviceEnumerator? deviceEnumerator = null;
        IMMDevice? device = null;
        IAudioSessionManager2? manager = null;
        object? managerObject = null;
        IAudioSessionEnumerator? sessionEnumerator = null;
        string? sessionReadError = null;

        try
        {
            deviceEnumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            Check(deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out device));

            var managerId = typeof(IAudioSessionManager2).GUID;
            Check(device.Activate(ref managerId, ClassContext.All, IntPtr.Zero, out managerObject));
            manager = managerObject as IAudioSessionManager2
                ?? throw new InvalidCastException("The activated device did not expose IAudioSessionManager2.");

            Check(manager.GetSessionEnumerator(out sessionEnumerator));
            Check(sessionEnumerator.GetCount(out var sessionCount));

            var activeCount = 0;
            var volumeTotal = 0f;
            var volumeCount = 0;
            var isMuted = false;

            for (var index = 0; index < sessionCount; index++)
            {
                IAudioSessionControl? session = null;
                var retained = false;
                try
                {
                    Check(sessionEnumerator.GetSession(index, out session));
                    if (session is null)
                        continue;

                    var session2 = (IAudioSessionControl2)session;
                    var processIdResult = session2.GetProcessId(out var processId);
                    // Windows returns this success code when a session spans multiple
                    // processes; the reported PID is only the initial creator. Do not
                    // control that session because it may include another application's audio.
                    if (processIdResult == AudclntSNoSingleProcess)
                        continue;
                    Check(processIdResult);
                    if (processId != (uint)Environment.ProcessId)
                        continue;

                    Check(session2.GetState(out var state));
                    var simpleVolume = (ISimpleAudioVolume)session2;
                    Check(simpleVolume.GetMasterVolume(out var currentVolume));
                    Check(simpleVolume.GetMute(out var currentMute));

                    _sessions.Add(session2);
                    retained = true;
                    if (state == AudioSessionState.Active)
                        activeCount++;
                    volumeTotal += currentVolume;
                    volumeCount++;
                    isMuted |= currentMute;
                }
                catch (COMException ex)
                {
                    // A session can disappear while Windows is enumerating it. Keep a
                    // useful error only when no controllable session survives the scan.
                    sessionReadError ??= FormatError(ex);
                }
                catch (InvalidCastException ex)
                {
                    // A session may not expose the optional volume interface.
                    sessionReadError ??= FormatError(ex);
                }
                catch (InvalidComObjectException ex)
                {
                    // Windows can expire a session while the enumerator is being read.
                    sessionReadError ??= FormatError(ex);
                }
                finally
                {
                    if (!retained && session is not null)
                        ReleaseComObject(session);
                }
            }

            if (volumeCount == 0)
                return sessionReadError is null
                    ? AudioSessionSnapshot.Unavailable
                    : AudioSessionSnapshot.Failed(sessionReadError);

            return new AudioSessionSnapshot(
                Available: true,
                StreamActive: activeCount > 0,
                Volume: Math.Clamp(volumeTotal / volumeCount, 0f, 1f),
                Muted: isMuted,
                SessionCount: volumeCount,
                Error: null);
        }
        catch (Exception ex)
        {
            // Keep a timer tick failure visible in the UI tooltip without allowing
            // Core Audio enumeration to terminate the WinForms message loop.
            return AudioSessionSnapshot.Failed(FormatError(ex));
        }
        finally
        {
            ReleaseComObject(sessionEnumerator);
            if (manager is not null)
                ReleaseComObject(manager);
            else
                ReleaseComObject(managerObject);
            ReleaseComObject(device);
            ReleaseComObject(deviceEnumerator);
        }
    }

    public bool SetVolume(float volume)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var clamped = Math.Clamp(volume, 0f, 1f);
        return ApplyToSessions(session =>
        {
            var simpleVolume = (ISimpleAudioVolume)session;
            var eventContext = Guid.Empty;
            Check(simpleVolume.SetMasterVolume(clamped, ref eventContext));
        });
    }

    public bool SetMuted(bool muted)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return ApplyToSessions(session =>
        {
            var simpleVolume = (ISimpleAudioVolume)session;
            var eventContext = Guid.Empty;
            Check(simpleVolume.SetMute(muted, ref eventContext));
        });
    }

    private bool ApplyToSessions(Action<IAudioSessionControl2> action)
    {
        if (_sessions.Count == 0)
            return false;

        var applied = 0;
        for (var index = _sessions.Count - 1; index >= 0; index--)
        {
            try
            {
                action(_sessions[index]);
                applied++;
            }
            catch (Exception ex) when (ex is COMException or InvalidCastException or InvalidComObjectException)
            {
                // The output device or audio session may have been replaced.
                ReleaseComObject(_sessions[index]);
                _sessions.RemoveAt(index);
            }
        }
        return applied > 0;
    }

    public void Reset()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ReleaseSessions();
    }

    private void ReleaseSessions()
    {
        foreach (var session in _sessions)
            ReleaseComObject(session);
        _sessions.Clear();
    }

    private static void Check(int result)
    {
        if (result < 0)
            Marshal.ThrowExceptionForHR(result);
    }

    private static string FormatError(Exception exception)
    {
        var message = string.IsNullOrWhiteSpace(exception.Message)
            ? exception.GetType().Name
            : exception.Message.Replace('\r', ' ').Replace('\n', ' ');
        return $"{exception.GetType().Name}: {message} (0x{exception.HResult:X8})";
    }

    private static void ReleaseComObject(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
        {
            try { Marshal.ReleaseComObject(value); }
            catch (InvalidComObjectException) { }
            catch (COMException) { }
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        ReleaseSessions();
    }

    internal readonly record struct AudioSessionSnapshot(
        bool Available,
        bool StreamActive,
        float Volume,
        bool Muted,
        int SessionCount,
        string? Error)
    {
        public static AudioSessionSnapshot Unavailable => new(false, false, 1f, false, 0, null);
        public static AudioSessionSnapshot Failed(string error) => new(false, false, 1f, false, 0, error);
    }

    private enum DataFlow { Render, Capture, All }
    private enum Role { Console, Multimedia, Communications }
    private enum AudioSessionState { Active, Inactive, Expired }

    [Flags]
    private enum ClassContext : uint
    {
        InProcessServer = 0x1,
        InProcessHandler = 0x2,
        LocalServer = 0x4,
        RemoteServer = 0x10,
        All = InProcessServer | InProcessHandler | LocalServer | RemoteServer
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(DataFlow dataFlow, uint stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(DataFlow dataFlow, Role role, out IMMDevice endpoint);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid interfaceId, ClassContext classContext, IntPtr activationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object activatedInterface);
        [PreserveSig] int OpenPropertyStore(uint accessMode, out IntPtr properties);
        [PreserveSig] int GetId(out IntPtr id);
        [PreserveSig] int GetState(out uint state);
    }

    // IMPORTANT: Do not model these COM interfaces with managed interface
    // inheritance. The .NET COM importer does not reliably lay inherited
    // members into a derived IUnknown vtable. Redeclare every base member in
    // native order before the version-2 additions.
    [ComImport]
    [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        // IAudioSessionManager (base) vtable slots 3-4.
        [PreserveSig] int GetAudioSessionControl(ref Guid sessionGuid, uint streamFlags, out IntPtr sessionControl);
        [PreserveSig] int GetSimpleAudioVolume(ref Guid sessionGuid, uint streamFlags, out IntPtr audioVolume);

        // IAudioSessionManager2 vtable slots 5-9.
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessionEnumerator);
        [PreserveSig] int RegisterSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterSessionNotification(IntPtr notification);
        [PreserveSig] int RegisterDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string sessionId, IntPtr notification);
        [PreserveSig] int UnregisterDuckNotification(IntPtr notification);
    }

    [ComImport]
    [Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int sessionCount);
        [PreserveSig] int GetSession(int index, out IAudioSessionControl session);
    }

    [ComImport]
    [Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl
    {
        [PreserveSig] int GetState(out AudioSessionState state);
        [PreserveSig] int GetDisplayName(out IntPtr displayName);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string displayName, ref Guid eventContext);
        [PreserveSig] int GetIconPath(out IntPtr iconPath);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string iconPath, ref Guid eventContext);
        [PreserveSig] int GetGroupingParam(out Guid groupingId);
        [PreserveSig] int SetGroupingParam(ref Guid groupingId, ref Guid eventContext);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr notification);
    }

    [ComImport]
    [Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        // IAudioSessionControl (base) vtable slots 3-11.
        [PreserveSig] int GetState(out AudioSessionState state);
        [PreserveSig] int GetDisplayName(out IntPtr displayName);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string displayName, ref Guid eventContext);
        [PreserveSig] int GetIconPath(out IntPtr iconPath);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string iconPath, ref Guid eventContext);
        [PreserveSig] int GetGroupingParam(out Guid groupingId);
        [PreserveSig] int SetGroupingParam(ref Guid groupingId, ref Guid eventContext);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr notification);

        // IAudioSessionControl2 vtable slots 12-16.
        [PreserveSig] int GetSessionIdentifier(out IntPtr sessionIdentifier);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr sessionInstanceIdentifier);
        [PreserveSig] int GetProcessId(out uint processId);
        [PreserveSig] int IsSystemSoundsSession();
        [PreserveSig] int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
    }

    [ComImport]
    [Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid eventContext);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid eventContext);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
}
