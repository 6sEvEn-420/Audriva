using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Audriva;

/// <summary>
/// Detects when the Windows default playback device is a Bluetooth headset
/// whose Hands-Free microphone is held open by another application. Windows
/// then keeps the headset in Hands-Free (call) mode: 16 kHz mono for all
/// playback, including the phone audio Audriva relays.
///
/// Read-only: enumerates the default render endpoint, active capture
/// endpoints and their sessions. It never changes endpoints, volumes, mute
/// state or other applications.
/// </summary>
internal static class HeadsetCallQualityMonitor
{
    private const uint DeviceStateActive = 0x1;
    private const string RenderEndpointsKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render";
    private const string CaptureEndpointsKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Capture";
    private const string DeviceTypeValue = "{a45c254e-df1c-4efd-8020-67d146a850e0},2";
    private const string DeviceNameValue = "{b3f8fa53-0004-438e-9003-51a46e139bfc},6";
    private const int DisplayNameCacheLimit = 64;

    // Version-info reads touch the executable on disk, so cache display names by
    // path. The cache stays tiny and is cleared if it ever fills up.
    private static readonly Dictionary<string, string> DisplayNameCache = new(StringComparer.OrdinalIgnoreCase);

    private static readonly string[] HeadsetSuffixes =
    [
        " Hands-Free AG Audio",
        " Hands-Free HF Audio",
        " Hands-Free",
        " Hands Free",
        " Stereo",
        " Headset"
    ];

    internal readonly record struct Snapshot(bool Active, string? AppName, bool Multiple = false)
    {
        public static Snapshot None => new(false, null, false);
    }

    /// <summary>
    /// Returns Active when the default output is a Bluetooth headset and its
    /// paired Hands-Free capture endpoint has a non-system session. AppName is
    /// the friendly display name of the app holding the microphone (for
    /// example "Hex"), or a natural-language list if several apps hold it, or
    /// null if no name could be resolved. It is always read from the PC and
    /// the current audio sessions, never hard-coded.
    /// </summary>
    public static Snapshot Detect()
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? outputDevice = null;
        IMMDeviceCollection? captures = null;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            if (enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out outputDevice) < 0 ||
                outputDevice is null)
            {
                return Snapshot.None;
            }

            if (!TryGetEndpointId(outputDevice, out var outputId))
                return Snapshot.None;
            var outputName = ReadFriendlyName(RenderEndpointsKey, outputId);
            if (string.IsNullOrWhiteSpace(outputName))
                return Snapshot.None;

            if (enumerator.EnumAudioEndpoints(DataFlow.Capture, DeviceStateActive, out captures) < 0 ||
                captures is null ||
                captures.GetCount(out var captureCount) < 0)
            {
                return Snapshot.None;
            }

            var holdingApps = new List<string>();
            var foundHolder = false;
            for (var index = 0; index < captureCount; index++)
            {
                IMMDevice? capture = null;
                IAudioSessionManager2? manager = null;
                object? managerObject = null;
                IAudioSessionEnumerator? sessions = null;
                try
                {
                    if (captures.Item(index, out capture) < 0 || capture is null)
                        continue;
                    if (!TryGetEndpointId(capture, out var captureId))
                        continue;

                    var captureName = ReadFriendlyName(CaptureEndpointsKey, captureId);
                    if (!NamesReferToSameHeadset(outputName, captureName))
                        continue;

                    var managerId = typeof(IAudioSessionManager2).GUID;
                    if (capture.Activate(ref managerId, ClassContext.All, IntPtr.Zero, out managerObject) < 0 ||
                        managerObject is not IAudioSessionManager2 sessionManager)
                    {
                        continue;
                    }
                    manager = sessionManager;
                    if (manager.GetSessionEnumerator(out sessions) < 0 || sessions is null ||
                        sessions.GetCount(out var sessionCount) < 0)
                    {
                        continue;
                    }

                    for (var sessionIndex = 0; sessionIndex < sessionCount; sessionIndex++)
                    {
                        IAudioSessionControl? session = null;
                        try
                        {
                            if (sessions.GetSession(sessionIndex, out session) < 0 || session is null)
                                continue;
                            var session2 = session as IAudioSessionControl2;
                            if (session2 is null)
                                continue;
                            if (session2.GetState(out var state) < 0 || state == AudioSessionState.Expired)
                                continue;
                            if (session2.IsSystemSoundsSession() == 0)
                                continue;
                            if (session2.GetProcessId(out var processId) < 0)
                                continue;
                            if (processId == 0 || processId == (uint)Environment.ProcessId)
                                continue;

                            foundHolder = true;
                            var name = TryGetProcessDisplayName(processId);
                            if (!string.IsNullOrWhiteSpace(name) &&
                                !holdingApps.Contains(name, StringComparer.OrdinalIgnoreCase))
                            {
                                holdingApps.Add(name);
                            }
                        }
                        catch (Exception ex) when (ex is COMException or InvalidCastException or InvalidComObjectException or UnauthorizedAccessException)
                        {
                            // A session can expire while the capture endpoint is being read.
                        }
                        finally
                        {
                            ReleaseComObject(session);
                        }
                    }
                }
                catch (Exception ex) when (ex is COMException or InvalidCastException or InvalidComObjectException or UnauthorizedAccessException)
                {
                    // One capture endpoint disappearing must not hide another matching endpoint.
                }
                finally
                {
                    ReleaseComObject(sessions);
                    if (manager is not null)
                        ReleaseComObject(manager);
                    else
                        ReleaseComObject(managerObject);
                    ReleaseComObject(capture);
                }
            }

            if (!foundHolder)
                return Snapshot.None;
            return new Snapshot(
                true,
                holdingApps.Count == 0 ? null : FormatAppList(holdingApps),
                holdingApps.Count > 1);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or InvalidComObjectException or
            UnauthorizedAccessException or System.Security.SecurityException or IOException or ObjectDisposedException)
        {
            // Detection is a best-effort UI hint; it must never disturb audio or crash the timer.
            return Snapshot.None;
        }
        finally
        {
            ReleaseComObject(captures);
            ReleaseComObject(outputDevice);
            ReleaseComObject(enumerator);
        }
    }

    /// <summary>
    /// True when the capture endpoint is the paired Hands-Free microphone of the
    /// same headset as the default output endpoint. Compares the device names
    /// inside parentheses after removing Windows' form-factor and profile suffixes.
    /// </summary>
    internal static bool NamesReferToSameHeadset(string? outputFriendlyName, string? captureFriendlyName)
    {
        if (!IsHandsFreeEndpointName(captureFriendlyName))
            return false;

        var output = NormalizeHeadsetName(outputFriendlyName);
        var capture = NormalizeHeadsetName(captureFriendlyName);
        return output.Length > 0 && string.Equals(output, capture, StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsHandsFreeEndpointName(string? friendlyName)
    {
        if (string.IsNullOrWhiteSpace(friendlyName))
            return false;
        var name = ExtractDeviceName(friendlyName);
        return name.Contains("Hands-Free", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Hands Free", StringComparison.OrdinalIgnoreCase);
    }

    internal static string NormalizeHeadsetName(string? friendlyName)
    {
        var name = ExtractDeviceName(friendlyName);
        if (name.Length == 0)
            return string.Empty;

        var collapsed = CollapseWhitespace(name);
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var suffix in HeadsetSuffixes)
            {
                if (collapsed.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    collapsed = collapsed[..^suffix.Length].TrimEnd();
                    changed = true;
                }
            }
        }
        return collapsed;
    }

    private static string ExtractDeviceName(string? friendlyName)
    {
        if (string.IsNullOrWhiteSpace(friendlyName))
            return string.Empty;
        var trimmed = friendlyName.Trim();
        var open = trimmed.IndexOf('(');
        var close = trimmed.LastIndexOf(')');
        if (open >= 0 && close > open + 1)
            return trimmed.Substring(open + 1, close - open - 1).Trim();
        return trimmed;
    }

    private static string CollapseWhitespace(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        var chars = new char[value.Length];
        var length = 0;
        var pendingSpace = false;
        foreach (var ch in value)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (length > 0)
                    pendingSpace = true;
                continue;
            }
            if (pendingSpace)
            {
                chars[length++] = ' ';
                pendingSpace = false;
            }
            chars[length++] = ch;
        }
        return new string(chars, 0, length);
    }

    private static string? ReadFriendlyName(string endpointsKey, string endpointId)
    {
        try
        {
            var open = endpointId.LastIndexOf('{');
            if (open < 0)
                return null;
            var guid = endpointId[open..].TrimEnd('}') + "}";
            using var key = Registry.LocalMachine.OpenSubKey(
                $@"{endpointsKey}\{guid}\Properties", writable: false);
            if (key is null)
                return null;
            var type = key.GetValue(DeviceTypeValue) as string;
            var name = key.GetValue(DeviceNameValue) as string;
            if (string.IsNullOrWhiteSpace(name))
                return null;
            return string.IsNullOrWhiteSpace(type) ? name.Trim() : $"{type.Trim()} ({name.Trim()})";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException or ObjectDisposedException)
        {
            return null;
        }
    }

    private static bool TryGetEndpointId(IMMDevice device, out string endpointId)
    {
        endpointId = string.Empty;
        try
        {
            if (device.GetId(out var idPtr) < 0 || idPtr == IntPtr.Zero)
                return false;
            try
            {
                endpointId = Marshal.PtrToStringUni(idPtr) ?? string.Empty;
            }
            finally
            {
                Marshal.FreeCoTaskMem(idPtr);
            }
            return endpointId.Length > 0;
        }
        catch (Exception ex) when (ex is COMException or InvalidComObjectException)
        {
            return false;
        }
    }

    /// <summary>
    /// Joins display names as "A", "A and B" or "A, B and C". Names are
    /// trimmed, blanks skipped and duplicates ignored without regard to case.
    /// </summary>
    internal static string FormatAppList(IReadOnlyList<string> names)
    {
        var clean = new List<string>(names.Count);
        foreach (var name in names)
        {
            var trimmed = name?.Trim();
            if (!string.IsNullOrEmpty(trimmed) &&
                !clean.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
            {
                clean.Add(trimmed);
            }
        }
        return clean.Count switch
        {
            0 => string.Empty,
            1 => clean[0],
            2 => $"{clean[0]} and {clean[1]}",
            _ => string.Join(", ", clean.Take(clean.Count - 1)) + " and " + clean[^1]
        };
    }

    private static string? TryGetProcessDisplayName(uint processId)
    {
        try
        {
            using var process = Process.GetProcessById((int)processId);
            string? path = null;
            try
            {
                path = process.MainModule?.FileName;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or
                NotSupportedException or IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                // Fall back to the process name when the executable path is unavailable.
            }

            if (!string.IsNullOrWhiteSpace(path))
            {
                if (TryGetCachedDisplayName(path) is string cached)
                    return cached;

                string? display = null;
                try
                {
                    var info = FileVersionInfo.GetVersionInfo(path);
                    display = !string.IsNullOrWhiteSpace(info.FileDescription)
                        ? info.FileDescription.Trim()
                        : info.ProductName?.Trim();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                    System.Security.SecurityException or ArgumentException or NotSupportedException)
                {
                    // Fall back to the file name below.
                }

                if (string.IsNullOrWhiteSpace(display))
                    display = Path.GetFileNameWithoutExtension(path);
                if (!string.IsNullOrWhiteSpace(display))
                {
                    RememberDisplayName(path, display);
                    return display;
                }
            }

            var name = process.ProcessName;
            return string.IsNullOrWhiteSpace(name) ? null : name;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            return null;
        }
    }

    private static string? TryGetCachedDisplayName(string path)
    {
        lock (DisplayNameCache)
            return DisplayNameCache.TryGetValue(path, out var name) ? name : null;
    }

    private static void RememberDisplayName(string path, string name)
    {
        lock (DisplayNameCache)
        {
            if (DisplayNameCache.Count >= DisplayNameCacheLimit)
                DisplayNameCache.Clear();
            DisplayNameCache[path] = name;
        }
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
        [PreserveSig] int EnumAudioEndpoints(DataFlow dataFlow, uint stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(DataFlow dataFlow, Role role, out IMMDevice endpoint);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport]
    [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice device);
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

    // Flat IUnknown vtables in native order; see AudioSessionVolumeController.cs.
    [ComImport]
    [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(ref Guid sessionGuid, uint streamFlags, out IntPtr sessionControl);
        [PreserveSig] int GetSimpleAudioVolume(ref Guid sessionGuid, uint streamFlags, out IntPtr audioVolume);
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
        [PreserveSig] int GetState(out AudioSessionState state);
        [PreserveSig] int GetDisplayName(out IntPtr displayName);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string displayName, ref Guid eventContext);
        [PreserveSig] int GetIconPath(out IntPtr iconPath);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string iconPath, ref Guid eventContext);
        [PreserveSig] int GetGroupingParam(out Guid groupingId);
        [PreserveSig] int SetGroupingParam(ref Guid groupingId, ref Guid eventContext);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr notification);
        [PreserveSig] int GetSessionIdentifier(out IntPtr sessionIdentifier);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr sessionInstanceIdentifier);
        [PreserveSig] int GetProcessId(out uint processId);
        [PreserveSig] int IsSystemSoundsSession();
        [PreserveSig] int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
    }
}
