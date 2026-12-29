using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace Audriva.Tests;

/// <summary>
/// Unit tests for the Audriva Eclipse bridge client, the phone audio session
/// matcher and timed operations. A fake Eclipse server listens on a private
/// test pipe, checks the request JSON, and sends the reply JSON back.
/// </summary>
internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static async Task<int> Main()
    {
        Console.WriteLine("Audriva Unit Tests");
        Console.WriteLine("==================");

        await RunAsync("status request parses the reply into headset status", TestStatusAsync);
        await RunAsync("set_anc request sends mode and level and parses the reply", TestSetAncAsync);
        await RunAsync("show request returns true only when Eclipse replies ok", TestShowAsync);
        await RunAsync("status request returns null when Eclipse is not running", TestNoServerAsync);
        await RunAsync("phone A2DP sink session matches the connected phone", TestMusicSessionMatches);
        await RunAsync("similar phone names do not match another phone's session", TestMusicSessionRejectsSimilarNames);
        await RunAsync("non-A2DP sessions are never treated as phone music", TestMusicSessionRejectsOtherStreams);
        await RunAsync("empty names and surrounding whitespace are handled safely", TestMusicSessionInputHandling);
        await RunAsync("timed operation returns the result when it finishes in time", TestTimedOperationResult);
        await RunAsync("timed operation times out when the task never finishes", TestTimedOperationTimeout);
        await RunAsync("timed operation stops waiting when cancelled", TestTimedOperationCancellation);
        await RunAsync("timed operation does not start for an already cancelled token", TestTimedOperationAlreadyCancelled);
        await RunAsync("timed operation passes through an exception from the task", TestTimedOperationFault);
        await RunAsync("timed operation returns a null result when the task finishes in time", TestTimedOperationNullResult);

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

    private static Task TestMusicSessionMatches()
    {
        Assert(AudioSessionVolumeController.IsPhoneMusicSession(
            "Microphone (Nothing Phone (4a) Pro A2DP SNK)", "Nothing Phone (4a) Pro"),
            "exact phone in A2DP sink session should match");
        Assert(AudioSessionVolumeController.IsPhoneMusicSession(
            "Mikrofon (nothing phone (4A) pro a2dp sink)", "Nothing Phone (4a) Pro"),
            "match should ignore case");
        Assert(AudioSessionVolumeController.IsPhoneMusicSession(
            "Mikrofon （Nothing Phone (4a) Pro A2DP SNK）", "Nothing Phone (4a) Pro"),
            "full-width parentheses around the phone name should match");
        Assert(AudioSessionVolumeController.IsPhoneMusicSession(
            "Pixel 8 A2DP SNK", "Pixel 8"),
            "session name beginning with the phone name should match");
        return Task.CompletedTask;
    }

    private static Task TestMusicSessionRejectsSimilarNames()
    {
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession(
            "Microphone (Pixel 8 A2DP SNK)", "Pixel"),
            "shorter name must not claim a longer phone's session");
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession(
            "Microphone (Alice's Pixel A2DP SNK)", "Pixel"),
            "name inside another word must not match");
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession(
            "Microphone (Pixel 8 Pro A2DP SNK)", "Pixel 8"),
            "phone name must fill the space before the A2DP marker");
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession(
            "Microphone (Pixel 8 A2DP SNK)", "Pixel 8 Pro"),
            "longer name must not match a shorter phone");
        return Task.CompletedTask;
    }

    private static Task TestMusicSessionRejectsOtherStreams()
    {
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession(
            "Microphone (Pixel 8 Hands-Free HF Audio)", "Pixel 8"),
            "hands-free call stream is not the music stream");
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession(
            "Microphone (Pixel 8)", "Pixel 8"),
            "session without the A2DP marker is not the music stream");
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession(
            "Speakers (Realtek(R) Audio)", "Realtek"),
            "ordinary output sessions are ignored");
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession(
            "Microphone (Pixel 8 A2DP SNK)", "Realtek"),
            "unrelated phone name is ignored");
        return Task.CompletedTask;
    }

    private static Task TestMusicSessionInputHandling()
    {
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession(null, "Pixel 8"), "null session name");
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession("", "Pixel 8"), "empty session name");
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession("Microphone (Pixel 8 A2DP SNK)", null), "null phone name");
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession("Microphone (Pixel 8 A2DP SNK)", "   "), "blank phone name");
        Assert(!AudioSessionVolumeController.IsPhoneMusicSession("Microphone ( A2DP SNK)", "   "), "blank phone name inside match");
        Assert(AudioSessionVolumeController.IsPhoneMusicSession(
            "Microphone (Pixel 8 A2DP SNK)", "  Pixel 8  "), "surrounding whitespace in phone name");
        return Task.CompletedTask;
    }

    private static async Task TestTimedOperationResult()
    {
        var result = await TimedOperation.RunAsync(
            _ => Task.FromResult("opened"),
            TimeSpan.FromSeconds(1),
            CancellationToken.None);
        AssertEq("opened", result, "timed result");
    }

    private static async Task TestTimedOperationTimeout()
    {
        var never = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = DateTime.UtcNow;
        var timedOut = false;

        try
        {
            await TimedOperation.RunAsync(_ => never.Task, TimeSpan.FromMilliseconds(40), CancellationToken.None);
        }
        catch (TimeoutException)
        {
            timedOut = true;
        }

        Assert(timedOut, "a task that never finishes should raise TimeoutException");
        Assert(DateTime.UtcNow - started < TimeSpan.FromSeconds(2), "timeout should not wait for the stuck task");

        // Let the abandoned task fault after the timeout to confirm it is observed and does not crash.
        never.SetException(new InvalidOperationException("late failure"));
        await Task.Delay(20);
    }

    private static async Task TestTimedOperationCancellation()
    {
        var never = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(40));
        var cancelled = false;

        try
        {
            await TimedOperation.RunAsync(_ => never.Task, TimeSpan.FromSeconds(5), cts.Token);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        Assert(cancelled, "caller cancellation should stop the wait");
    }

    private static async Task TestTimedOperationAlreadyCancelled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var started = false;
        var cancelled = false;

        try
        {
            await TimedOperation.RunAsync(
                _ =>
                {
                    started = true;
                    return Task.FromResult(1);
                },
                TimeSpan.FromSeconds(1),
                cts.Token);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        Assert(cancelled, "pre-cancelled token should throw before running the operation");
        Assert(!started, "operation should not start for a pre-cancelled token");
    }

    private static async Task TestTimedOperationFault()
    {
        var started = DateTime.UtcNow;
        InvalidOperationException? caught = null;

        try
        {
            await TimedOperation.RunAsync<string>(
                _ => Task.FromException<string>(new InvalidOperationException("operation failed")),
                TimeSpan.FromSeconds(5),
                CancellationToken.None);
        }
        catch (InvalidOperationException ex)
        {
            caught = ex;
        }

        Assert(caught is not null, "an exception from the task should pass through");
        AssertEq("operation failed", caught!.Message, "exception message");
        Assert(DateTime.UtcNow - started < TimeSpan.FromSeconds(2), "a faulted task should stop the wait at once");
    }

    private static async Task TestTimedOperationNullResult()
    {
        var result = await TimedOperation.RunAsync<string?>(
            _ => Task.FromResult<string?>(null),
            TimeSpan.FromSeconds(1),
            CancellationToken.None);
        AssertEq<string?>(null, result, "null result");

        var empty = await TimedOperation.RunAsync(
            _ => Task.FromResult(""),
            TimeSpan.FromSeconds(1),
            CancellationToken.None);
        AssertEq("", empty, "empty result");
    }
}
