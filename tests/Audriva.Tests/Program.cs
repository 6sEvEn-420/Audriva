using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace Audriva.Tests;

/// <summary>
/// IPC message tests for the Audriva Eclipse bridge client.
/// A fake Eclipse server listens on a private test pipe, checks the request JSON,
/// and sends the reply JSON back.
/// </summary>
internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static async Task<int> Main()
    {
        Console.WriteLine("Audriva IPC Message Tests");
        Console.WriteLine("=========================");

        await RunAsync("status request parses the reply into headset status", TestStatusAsync);
        await RunAsync("set_anc request sends mode and level and parses the reply", TestSetAncAsync);
        await RunAsync("show request returns true only when Eclipse replies ok", TestShowAsync);
        await RunAsync("status request returns null when Eclipse is not running", TestNoServerAsync);

        Console.WriteLine();
        Console.WriteLine($"Results: {_passed} passed, {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static async Task RunAsync(string name, Func<Task> test)
    {
        try
        {
            await test();
            _passed++;
            Console.WriteLine($"  [PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"  [FAIL] {name}: {ex.Message}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void AssertEq<T>(T expected, T actual, string label = "")
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{label} expected '{expected}', got '{actual}'");
    }

    private static string NewTestPipe() =>
        "Audriva.Eclipse.Ipc.Test." + Guid.NewGuid().ToString("N");

    /// <summary>
    /// Binds a fake server pipe, runs the client call, checks the request JSON,
    /// and writes the given reply JSON line.
    /// </summary>
    private static async Task RunFakeEclipseAsync(string replyJson, Action<JsonElement> checkRequest, Action call)
    {
        using var server = new NamedPipeServerStream(
            TuneBridgeClient.PipeName,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var cts = new CancellationTokenSource(5000);

        var serve = Task.Run(async () =>
        {
            await server.WaitForConnectionAsync(cts.Token).ConfigureAwait(false);
            var request = await ReadLineAsync(server).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(request);
            checkRequest(doc.RootElement);

            var tx = Encoding.UTF8.GetBytes(replyJson + "\n");
            await server.WriteAsync(tx).ConfigureAwait(false);
            await server.FlushAsync().ConfigureAwait(false);
        });

        call();
        await serve;
    }

    private static async Task<string> ReadLineAsync(Stream stream)
    {
        var buf = new byte[1024];
        using var ms = new MemoryStream();
        while (ms.Length < 4096)
        {
            int n = await stream.ReadAsync(buf).ConfigureAwait(false);
            if (n <= 0) break;
            int nl = Array.IndexOf(buf, (byte)'\n', 0, n);
            if (nl >= 0) { ms.Write(buf, 0, nl); break; }
            ms.Write(buf, 0, n);
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static async Task TestStatusAsync()
    {
        TuneBridgeClient.PipeName = NewTestPipe();
        string? cmd = null;
        TuneBridgeClient.HeadsetStatus? status = null;

        await RunFakeEclipseAsync(
            "{\"ok\":true,\"connected\":true,\"deviceName\":\"realme Buds Wireless 5 ANC\",\"batteryPercent\":85,\"charging\":false,\"ancMode\":\"NoiseCancellation\",\"ancLevel\":\"Deep\",\"eqPresetId\":2,\"error\":null}",
            req => cmd = req.GetProperty("cmd").GetString(),
            () => status = TuneBridgeClient.TryGetStatus());

        AssertEq("status", cmd, "request cmd");
        Assert(status is not null, "status reply should parse");
        AssertEq(true, status!.Ok, "ok");
        AssertEq(true, status.Connected, "connected");
        AssertEq("realme Buds Wireless 5 ANC", status.DeviceName, "deviceName");
        AssertEq(85, status.BatteryPercent ?? -1, "batteryPercent");
        AssertEq(false, status.Charging, "charging");
        AssertEq("NoiseCancellation", status.AncMode, "ancMode");
        AssertEq("Deep", status.AncLevel, "ancLevel");
        AssertEq(2, status.EqPresetId ?? -1, "eqPresetId");
        AssertEq<string?>(null, status.Error, "error");
    }

    private static async Task TestSetAncAsync()
    {
        TuneBridgeClient.PipeName = NewTestPipe();
        string? cmd = null, mode = null, level = null;
        TuneBridgeClient.HeadsetStatus? status = null;

        await RunFakeEclipseAsync(
            "{\"ok\":true,\"connected\":true,\"deviceName\":\"realme Buds Wireless 5 ANC\",\"batteryPercent\":85,\"charging\":false,\"ancMode\":\"Transparency\",\"ancLevel\":\"Light\",\"eqPresetId\":2,\"error\":null}",
            req =>
            {
                cmd = req.GetProperty("cmd").GetString();
                mode = req.GetProperty("mode").GetString();
                level = req.GetProperty("level").GetString();
            },
            () => status = TuneBridgeClient.TrySetAnc("Transparency", "Light"));

        AssertEq("set_anc", cmd, "request cmd");
        AssertEq("Transparency", mode, "request mode");
        AssertEq("Light", level, "request level");
        Assert(status is not null, "set_anc reply should parse");
        AssertEq(true, status!.Ok, "ok");
        AssertEq("Transparency", status.AncMode, "reply ancMode");
        AssertEq("Light", status.AncLevel, "reply ancLevel");
    }

    private static async Task TestShowAsync()
    {
        bool shown = false;
        string? cmd = null;

        TuneBridgeClient.PipeName = NewTestPipe();
        await RunFakeEclipseAsync(
            "{\"ok\":true,\"connected\":false,\"deviceName\":\"\",\"batteryPercent\":null,\"charging\":false,\"ancMode\":\"Unknown\",\"ancLevel\":\"None\",\"eqPresetId\":null,\"error\":null}",
            req => cmd = req.GetProperty("cmd").GetString(),
            () => shown = TuneBridgeClient.TryShowWindow());
        AssertEq("show", cmd, "request cmd");
        AssertEq(true, shown, "ok=true reply");

        TuneBridgeClient.PipeName = NewTestPipe();
        await RunFakeEclipseAsync(
            "{\"ok\":false,\"connected\":false,\"deviceName\":\"\",\"batteryPercent\":null,\"charging\":false,\"ancMode\":\"Unknown\",\"ancLevel\":\"None\",\"eqPresetId\":null,\"error\":\"Unknown command: show\"}",
            _ => { },
            () => shown = TuneBridgeClient.TryShowWindow());
        AssertEq(false, shown, "ok=false reply");
    }

    private static Task TestNoServerAsync()
    {
        TuneBridgeClient.PipeName = NewTestPipe();
        var status = TuneBridgeClient.TryGetStatus();
        Assert(status is null, "no server should return null");
        return Task.CompletedTask;
    }
}
