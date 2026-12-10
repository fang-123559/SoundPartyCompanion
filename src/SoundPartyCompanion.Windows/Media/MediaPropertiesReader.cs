using System.Runtime.CompilerServices;

namespace SoundPartyCompanion.Windows.Media;

internal sealed class MediaPropertiesReader<TSession>(
    Func<TSession, CancellationToken, Task<(string? Title, string? Artist)>> readProperties,
    TimeSpan timeout) where TSession : class
{
    // The snapshot gate serializes reads. Keep at most one unfinished request per live session.
    private readonly ConditionalWeakTable<TSession, Task<(string? Title, string? Artist)>> _pendingReads = new();

    public async ValueTask<(string? Title, string? Artist)> ReadAsync(
        TSession session, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_pendingReads.TryGetValue(session, out var previousRead))
        {
            if (!previousRead.IsCompleted) return default;
            _pendingReads.Remove(session);
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        var read = readProperties(session, deadline.Token);
        try
        {
            var properties = await read.WaitAsync(deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            return properties;
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            if (!read.IsCompleted) _pendingReads.Add(session, read);
            _ = ObserveCompletionAsync(read);
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException("Reading Windows media properties timed out.");
        }
    }

    private static async Task ObserveCompletionAsync(Task read) =>
        await read.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
}
