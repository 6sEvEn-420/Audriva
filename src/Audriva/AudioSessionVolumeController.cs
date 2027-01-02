using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using static Audriva.AudioCom;

namespace Audriva;

/// <summary>
/// Controls the input level of the connected phone's audio on Windows.
/// Windows creates a hidden "A2DP SNK" capture endpoint for the phone (the
/// same device Windows lists as a microphone) and a render session named
/// after it. Input gain uses the capture endpoint's own level, reset to 100%
/// when a connection starts. If that endpoint is unavailable, the phone's
/// Core Audio render session volume is adjusted instead.
///
/// Only a capture endpoint or session whose display name strictly identifies
/// the connected phone and an A2DP stream is touched. Output endpoint master
/// volume and other apps are never changed.
/// </summary>
internal sealed class AudioSessionVolumeController : IDisposable
{
    private const int AudclntSNoSingleProcess = 0x0889000D;
    private const uint DeviceStateActive = 0x1;
    private const float InputLevelEpsilon = 0.0001f;
    // 100% on the Input gain slider maps to 90% of the Windows capture level.
    private const float CaptureInputGainCeiling = 0.9f;
    private const string CaptureEndpointsKey =
        @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Capture";
    private const string CaptureEndpointIdPrefix = "{0.0.1.00000000}";
    private const string CaptureDeviceTypeValue = "{a45c254e-df1c-4efd-8020-67d146a850e0},2";
    private const string CaptureDeviceNameValue = "{b3f8fa53-0004-438e-9003-51a46e139bfc},6";

    private readonly List<IAudioSessionControl2> _sessions = new();
    private IAudioCaptureVolume? _captureVolume;
    private string? _captureEndpointId;
    private bool _captureInitialized;
    private string? _phoneName;
    private bool _disposed;

    public AudioSessionSnapshot Refresh(string? phoneName)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!string.Equals(_phoneName, phoneName, StringComparison.Ordinal))
            ReleaseCaptureVolume();
        _phoneName = phoneName;
        return Scan();
    }

    /// <summary>
    /// True when this Core Audio session is the music stream Windows creates
    /// for <paramref name="phoneName"/>. The phone name must sit inside the
    /// endpoint parentheses, followed by the A2DP marker. Merely containing the
    /// name would let "Pixel" match "Pixel 8" or "Alice's Pixel".
    /// </summary>
    internal static bool IsPhoneMusicSession(string? sessionDisplayName, string? phoneName)
    {
        if (string.IsNullOrWhiteSpace(sessionDisplayName) || string.IsNullOrWhiteSpace(phoneName))
            return false;

        var name = phoneName.Trim();
        for (var at = sessionDisplayName.IndexOf(name, StringComparison.OrdinalIgnoreCase);
             at >= 0;
             at = sessionDisplayName.IndexOf(name, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var before = sessionDisplayName.AsSpan(0, at).TrimEnd();
            var after = sessionDisplayName.AsSpan(at + name.Length);
            var opensHere = before.IsEmpty || before[^1] is '(' or '（';
            if (opensHere && after.Length > 0 && char.IsWhiteSpace(after[0]) &&
                after.TrimStart().StartsWith("A2DP", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Windows capture level (0-1) to Input gain (0-1): the ceiling and any level above it read as 100%.</summary>
    internal static float CaptureLevelToGain(float level) =>
        Math.Clamp(level / CaptureInputGainCeiling, 0f, 1f);

    /// <summary>Input gain (0-1) to Windows capture level: 100% is the ceiling, never more.</summary>
    internal static float GainToCaptureLevel(float gain) =>
        Math.Clamp(gain, 0f, 1f) * CaptureInputGainCeiling;

    private void EnsureCaptureVolume(string phoneName)
    {
        if (_captureVolume is not null)
            return;

        _captureEndpointId ??= FindCaptureEndpointId(phoneName);
        if (_captureEndpointId is null)
            return;

        _captureVolume = TryOpenCaptureVolume(_captureEndpointId);
        if (_captureVolume is null)
            _captureEndpointId = null;
    }

    private bool PrepareCaptureVolume(out float level, out bool muted)
    {
        level = 1f;
        muted = false;
        if (_captureVolume is null)
            return false;

        if (!_captureInitialized)
        {
            var eventContext = Guid.NewGuid();
            if (_captureVolume.SetMute(false, ref eventContext) < 0 ||
                _captureVolume.SetMasterVolumeLevelScalar(CaptureInputGainCeiling, ref eventContext) < 0)
            {
                ReleaseCaptureVolume();
                return false;
            }
            _captureInitialized = true;
        }

        if (_captureVolume is null ||
            _captureVolume.GetMasterVolumeLevelScalar(out level) < 0 ||
            _captureVolume.GetMute(out muted) < 0)
        {
            ReleaseCaptureVolume();
            return false;
        }

        level = CaptureLevelToGain(level);
        return true;
    }

    private static string? FindCaptureEndpointId(string phoneName)
    {
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(CaptureEndpointsKey, writable: false);
            if (root is null)
                return null;

            string? fallbackEndpointId = null;
            foreach (var keyName in root.GetSubKeyNames())
            {
                using var key = root.OpenSubKey(keyName, writable: false);
                if (key is null)
                    continue;

                using var properties = key.OpenSubKey("Properties", writable: false);
                if (properties is null ||
                    properties.GetValue(CaptureDeviceNameValue) is not string deviceName ||
                    string.IsNullOrWhiteSpace(deviceName))
                {
                    continue;
                }

                var endpointType = properties.GetValue(CaptureDeviceTypeValue) as string;
                var displayName = string.IsNullOrWhiteSpace(endpointType)
                    ? deviceName
                    : $"{endpointType} ({deviceName})";
                if (!IsPhoneMusicSession(displayName, phoneName))
                    continue;

                var guid = keyName.Trim('{', '}').ToUpperInvariant();
                var endpointId = $"{CaptureEndpointIdPrefix}.{{{guid}}}";
                if (key.GetValue("DeviceState") is int state && state == (int)DeviceStateActive)
                    return endpointId;
                fallbackEndpointId ??= endpointId;
            }

            return fallbackEndpointId;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException or ObjectDisposedException)
        {
            // Registry access is best-effort; the session fallback still works.
        }

        return null;
    }

    private static IAudioCaptureVolume? TryOpenCaptureVolume(string endpointId)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        object? activated = null;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            Check(enumerator.GetDevice(endpointId, out device));
            var iid = typeof(IAudioCaptureVolume).GUID;
            Check(device.Activate(ref iid, ClassContext.All, IntPtr.Zero, out activated));
            return activated as IAudioCaptureVolume
                ?? throw new InvalidCastException("The capture device did not expose its volume interface.");
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            return null;
        }
        finally
        {
            if (activated is not IAudioCaptureVolume)
                ReleaseComObject(activated);
            ReleaseComObject(device);
            ReleaseComObject(enumerator);
        }
    }

    private AudioSessionSnapshot Scan()
    {
        ReleaseSessions();
        var phoneName = _phoneName;
        if (string.IsNullOrWhiteSpace(phoneName))
        {
            ReleaseCaptureVolume();
            return AudioSessionSnapshot.Unavailable;
        }

        EnsureCaptureVolume(phoneName);
        var captureReady = PrepareCaptureVolume(out var captureLevel, out var captureMuted);

        IMMDeviceEnumerator? deviceEnumerator = null;
        IMMDeviceCollection? devices = null;
        string? sessionReadError = null;

        try
        {
            deviceEnumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            Check(deviceEnumerator.EnumAudioEndpoints(DataFlow.Render, DeviceStateActive, out var enumeratedDevices));
            devices = enumeratedDevices;
            Check(devices.GetCount(out var deviceCount));

            var candidates = new List<SessionCandidate>();

            for (var deviceIndex = 0; deviceIndex < deviceCount; deviceIndex++)
            {
                IMMDevice? device = null;
                IAudioSessionManager2? manager = null;
                object? managerObject = null;
                IAudioSessionEnumerator? sessionEnumerator = null;
                try
                {
                    Check(devices.Item(deviceIndex, out device));
                    var managerId = typeof(IAudioSessionManager2).GUID;
                    Check(device.Activate(ref managerId, ClassContext.All, IntPtr.Zero, out managerObject));
                    manager = managerObject as IAudioSessionManager2
                        ?? throw new InvalidCastException("The activated device did not expose IAudioSessionManager2.");

                    Check(manager.GetSessionEnumerator(out sessionEnumerator));
                    Check(sessionEnumerator.GetCount(out var sessionCount));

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
                            Check(session2.GetState(out var state));
                            if (state == AudioSessionState.Expired)
                                continue;

                            var processIdResult = session2.GetProcessId(out _);
                            // Windows returns this success code when a session spans multiple
                            // processes; the reported PID is only the initial creator. Do not
                            // control that session because it may include another application's audio.
                            if (processIdResult == AudclntSNoSingleProcess)
                                continue;
                            Check(processIdResult);

                            if (!TryGetDisplayName(session2, out var displayName) ||
                                !IsPhoneMusicSession(displayName, phoneName))
                                continue;

                            var simpleVolume = (ISimpleAudioVolume)session2;
                            Check(simpleVolume.GetMasterVolume(out var currentVolume));
                            Check(simpleVolume.GetMute(out var currentMute));
                            if (captureReady && Math.Abs(currentVolume - 1f) >= InputLevelEpsilon)
                            {
                                var eventContext = Guid.Empty;
                                Check(simpleVolume.SetMasterVolume(1f, ref eventContext));
                                currentVolume = 1f;
                            }

                            _sessions.Add(session2);
                            retained = true;
                            candidates.Add(new SessionCandidate(currentVolume, currentMute, state == AudioSessionState.Active));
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
                }
                catch (Exception ex) when (ex is COMException or InvalidCastException or InvalidComObjectException)
                {
                    // One output can disappear while another still carries the phone stream.
                    sessionReadError ??= FormatError(ex);
                }
                finally
                {
                    ReleaseComObject(sessionEnumerator);
                    if (manager is not null)
                        ReleaseComObject(manager);
                    else
                        ReleaseComObject(managerObject);
                    ReleaseComObject(device);
                }
            }

            if (!captureReady && candidates.Count == 0)
                return sessionReadError is null
                    ? AudioSessionSnapshot.Unavailable
                    : AudioSessionSnapshot.Failed(sessionReadError);

            // A previous link's stream can linger briefly beside the new one. Show the
            // loudest unmuted stream, or the first muted one if everything is muted.
            var primary = default(SessionCandidate);
            if (candidates.Count > 0)
            {
                primary = candidates[0];
                for (var i = 1; i < candidates.Count; i++)
                {
                    if (IsBetterPrimary(candidates[i], primary))
                        primary = candidates[i];
                }
            }

            return new AudioSessionSnapshot(
                Available: true,
                Volume: Math.Clamp(captureReady ? captureLevel : primary.Volume, 0f, 1f),
                Muted: (captureReady && captureMuted) || (candidates.Count > 0 && primary.Muted),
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
            ReleaseComObject(devices);
            ReleaseComObject(deviceEnumerator);
        }
    }

    private static bool IsBetterPrimary(SessionCandidate candidate, SessionCandidate current)
    {
        if (candidate.Muted != current.Muted)
            return !candidate.Muted;
        if (Math.Abs(candidate.Volume - current.Volume) > 0.0001f)
            return candidate.Volume > current.Volume;
        return candidate.Active && !current.Active;
    }

    private static bool TryGetDisplayName(IAudioSessionControl2 session, out string displayName)
    {
        displayName = string.Empty;
        if (session.GetDisplayName(out var namePtr) < 0)
            return false;

        try
        {
            if (namePtr == IntPtr.Zero)
                return false;
            displayName = Marshal.PtrToStringUni(namePtr) ?? string.Empty;
            return displayName.Length > 0;
        }
        finally
        {
            if (namePtr != IntPtr.Zero)
                Marshal.FreeCoTaskMem(namePtr);
        }
    }

    public bool SetVolume(float volume)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var clamped = Math.Clamp(volume, 0f, 1f);
        if (SetCaptureLevel(clamped))
            return true;

        void ApplyVolume(IAudioSessionControl2 session)
        {
            var simpleVolume = (ISimpleAudioVolume)session;
            var eventContext = Guid.Empty;
            Check(simpleVolume.SetMasterVolume(clamped, ref eventContext));
        }

        if (ApplyToSessions(ApplyVolume))
            return true;
        if (string.IsNullOrWhiteSpace(_phoneName))
            return false;

        // The capture endpoint or phone stream can be recreated after a pause or reconnect.
        Scan();
        return SetCaptureLevel(clamped) || ApplyToSessions(ApplyVolume);
    }

    public bool SetMuted(bool muted)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        void ApplyMute(IAudioSessionControl2 session)
        {
            var simpleVolume = (ISimpleAudioVolume)session;
            var eventContext = Guid.Empty;
            Check(simpleVolume.SetMute(muted, ref eventContext));
        }

        // Keep render sessions and the capture endpoint in sync so a mute set while
        // only one exists is cleared once the other appears.
        var applied = ApplyToSessions(ApplyMute);
        var captureApplied = SetCaptureMuted(muted);
        if (applied || captureApplied)
            return true;
        if (string.IsNullOrWhiteSpace(_phoneName))
            return false;

        Scan();
        applied = ApplyToSessions(ApplyMute);
        captureApplied = SetCaptureMuted(muted);
        return applied || captureApplied;
    }

    private bool SetCaptureLevel(float gain)
    {
        if (_captureVolume is null)
            return false;

        var eventContext = Guid.NewGuid();
        var level = GainToCaptureLevel(gain);
        if (_captureVolume.SetMasterVolumeLevelScalar(level, ref eventContext) >= 0)
            return true;

        ReleaseCaptureVolume();
        return false;
    }

    private bool SetCaptureMuted(bool muted)
    {
        if (_captureVolume is null)
            return false;

        var eventContext = Guid.NewGuid();
        if (_captureVolume.SetMute(muted, ref eventContext) >= 0)
            return true;

        ReleaseCaptureVolume();
        return false;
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
        _phoneName = null;
        ReleaseCaptureVolume();
        ReleaseSessions();
    }

    private void ReleaseCaptureVolume()
    {
        ReleaseComObject(_captureVolume);
        _captureVolume = null;
        _captureEndpointId = null;
        _captureInitialized = false;
    }

    private void ReleaseSessions()
    {
        foreach (var session in _sessions)
            ReleaseComObject(session);
        _sessions.Clear();
    }

    internal static void Check(int result)
    {
        if (result < 0)
            throw new COMException($"Core Audio HRESULT 0x{result:X8}", result);
    }

    private static string FormatError(Exception exception)
    {
        var message = string.IsNullOrWhiteSpace(exception.Message)
            ? exception.GetType().Name
            : exception.Message.Replace('\r', ' ').Replace('\n', ' ');
        return $"{exception.GetType().Name}: {message} (0x{exception.HResult:X8})";
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        ReleaseCaptureVolume();
        ReleaseSessions();
    }

    private readonly record struct SessionCandidate(float Volume, bool Muted, bool Active);

    internal readonly record struct AudioSessionSnapshot(
        bool Available,
        float Volume,
        bool Muted,
        string? Error)
    {
        public static AudioSessionSnapshot Unavailable => new(false, 1f, false, null);
        public static AudioSessionSnapshot Failed(string error) => new(false, 1f, false, error);
    }
}
