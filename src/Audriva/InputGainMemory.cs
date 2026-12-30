using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace Audriva;

/// <summary>
/// Optional per-phone Input gain memory. Off by default: every new connection
/// starts from the standard 100% slider position (90% of the Windows capture
/// level). When the user turns on "Remember input gain per phone" in the tray
/// menu, one DWORD percentage (0-100) is stored per device under
/// HKCU\Software\Audriva\InputGainLevels. Value names are SHA-256 hashes of the
/// normalised device id, so the registry does not hold another copy of the raw
/// Bluetooth device id. Turning the option off deletes the saved levels.
/// Registry problems are ignored so audio bridging never depends on them.
/// </summary>
internal sealed class InputGainMemory
{
    internal const string DefaultSettingsPath = @"Software\Audriva";
    internal const string RememberValueName = "RememberInputGain";
    internal const string LevelsSubKeyName = "InputGainLevels";

    private readonly string _settingsPath;
    private readonly string _levelsPath;

    public InputGainMemory(string settingsPath = DefaultSettingsPath)
    {
        _settingsPath = settingsPath;
        _levelsPath = $@"{settingsPath}\{LevelsSubKeyName}";
    }

    public bool Enabled
    {
        get
        {
            try
            {
                return Registry.GetValue($@"HKEY_CURRENT_USER\{_settingsPath}", RememberValueName, 0) is int value && value == 1;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    public void SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(_settingsPath, writable: true);
            key?.SetValue(RememberValueName, enabled ? 1 : 0, RegistryValueKind.DWord);
        }
        catch (Exception)
        {
            // Optional preference: a registry issue must not affect audio bridging.
        }

        if (!enabled)
            ClearSavedLevels();
    }

    public int? GetSavedPercent(string? deviceId)
    {
        var valueName = DeviceValueName(deviceId);
        if (valueName is null)
            return null;

        try
        {
            var value = Registry.GetValue($@"HKEY_CURRENT_USER\{_levelsPath}", valueName, null);
            return value is int percent && percent >= 0 && percent <= 100 ? percent : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public bool SavePercent(string? deviceId, int percent)
    {
        if (percent < 0 || percent > 100 || !Enabled)
            return false;
        var valueName = DeviceValueName(deviceId);
        if (valueName is null)
            return false;

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(_levelsPath, writable: true);
            if (key is null)
                return false;
            key.SetValue(valueName, percent, RegistryValueKind.DWord);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public void ClearSavedLevels()
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(_levelsPath, throwOnMissingSubKey: false);
        }
        catch (Exception)
        {
            // Optional state: ignoring a failed cleanup cannot affect audio bridging.
        }
    }

    internal static string? DeviceValueName(string? deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            return null;

        // Device ids are case-insensitive in Windows; trim and fold case so one
        // phone always maps to the same value name.
        var normalized = deviceId.Trim().ToUpperInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hash);
    }
}
