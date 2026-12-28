using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace Audriva;

/// <summary>
/// Minimal, zero-polling, zero-network local named-pipe client for Audriva Eclipse.
/// Queries live headset battery and ANC mode only
/// when the user opens Audriva's tray menu or clicks an ANC quick-toggle.
/// </summary>
internal static class TuneBridgeClient
{
    // Not const: unit tests point this at a private test pipe. Production code never changes it.
    internal static string PipeName = "Audriva.Eclipse.Ipc";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public sealed record HeadsetStatus(
        bool Ok,
        bool Connected,
        string DeviceName,
        int? BatteryPercent,
        bool Charging,
        string AncMode,
        string AncLevel,
        int? EqPresetId,
        string? Error = null);

    public static HeadsetStatus? TryGetStatus(int timeoutMs = 150) =>
        SendJson("{\"cmd\":\"status\"}", timeoutMs);

    public static HeadsetStatus? TrySetAnc(string mode, string level = "None", int timeoutMs = 1500) =>
        SendJson($"{{\"cmd\":\"set_anc\",\"mode\":\"{mode}\",\"level\":\"{level}\"}}", timeoutMs);

    public static bool TryShowWindow(int timeoutMs = 200) =>
        SendJson("{\"cmd\":\"show\"}", timeoutMs)?.Ok == true;

    private static HeadsetStatus? SendJson(string jsonLine, int timeoutMs)
    {
        try
        {
            // One deadline covers connect, write and read so a stalled Eclipse pipe
            // can never freeze the tray menu or the UI thread.
            using var deadline = new CancellationTokenSource(Math.Max(1, timeoutMs));
            var token = deadline.Token;
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            pipe.ConnectAsync(token).GetAwaiter().GetResult();

            var tx = Encoding.UTF8.GetBytes(jsonLine + "\n");
            pipe.WriteAsync(tx.AsMemory(), token).AsTask().GetAwaiter().GetResult();
            pipe.FlushAsync(token).GetAwaiter().GetResult();

            var rx = new byte[1024];
            int total = 0;
            while (total < rx.Length)
            {
                int n = pipe.ReadAsync(rx.AsMemory(total, rx.Length - total), token).AsTask().GetAwaiter().GetResult();
                if (n <= 0) break;
                int nl = Array.IndexOf(rx, (byte)'\n', total, n);
                total += n;
                if (nl >= 0)
                {
                    total = nl;
                    break;
                }
            }
            if (total <= 0) return null;

            var text = Encoding.UTF8.GetString(rx, 0, total).Trim();
            return JsonSerializer.Deserialize<HeadsetStatus>(text, JsonOptions);
        }
        catch
        {
            // Audriva Eclipse not running, busy or slow; stay completely silent and non-blocking.
            return null;
        }
    }
}
