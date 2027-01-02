namespace Audriva;

/// <summary>
/// Waits for an asynchronous operation with a hard deadline and caller cancellation,
/// even when the underlying API ignores its cancellation token.
/// </summary>
internal static class TimedOperation
{
    public static Task RunAsync(
        Func<CancellationToken, Task> operation,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return RunAsync(
            async token =>
            {
                await operation(token).ConfigureAwait(false);
                return true;
            },
            timeout,
            cancellationToken);
    }

    public static async Task<T> RunAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        cancellationToken.ThrowIfCancellationRequested();

        using var operationCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var operationTask = operation(operationCancellation.Token);
        var timeoutTask = Task.Delay(timeout, cancellationToken);
        var completed = await Task.WhenAny(operationTask, timeoutTask).ConfigureAwait(false);

        if (completed == operationTask)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await operationTask.ConfigureAwait(false);
        }

        ObserveLateFault(operationTask);
        if (!cancellationToken.IsCancellationRequested)
        {
            // Ask the underlying API to stop; a stubborn task is still abandoned below.
            try { operationCancellation.Cancel(); }
            catch (Exception) { }
        }

        cancellationToken.ThrowIfCancellationRequested();
        throw new TimeoutException(
            $"The operation did not finish within {timeout.TotalSeconds:0.#} seconds.");
    }

    private static void ObserveLateFault(Task task)
    {
        _ = task.ContinueWith(
            static t => _ = t.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}
