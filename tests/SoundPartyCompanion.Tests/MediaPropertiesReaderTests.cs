using SoundPartyCompanion.Windows.Media;
using Xunit;

namespace SoundPartyCompanion.Tests;

public sealed class MediaPropertiesReaderTests
{
    [Fact]
    public async Task TimedOutReadAllowsAnotherSessionAndRetriesOnlyAfterTheOriginalReadFinishes()
    {
        var stuck = new object();
        var pending = new TaskCompletionSource<(string? Title, string? Artist)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var stuckReads = 0;
        CancellationToken firstReadToken = default;
        var reader = new MediaPropertiesReader<object>((session, token) =>
        {
            if (ReferenceEquals(session, stuck) && ++stuckReads == 1)
            {
                firstReadToken = token;
                return pending.Task;
            }

            return Task.FromResult<(string?, string?)>(("Current track", "Artist"));
        }, TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAsync<TimeoutException>(() => reader.ReadAsync(stuck, default).AsTask());
        Assert.True(firstReadToken.IsCancellationRequested);
        Assert.Equal(("Current track", "Artist"), await reader.ReadAsync(new object(), default));
        Assert.Equal(default, await reader.ReadAsync(stuck, default));
        Assert.Equal(1, stuckReads);

        pending.SetResult(("Old track", "Old artist"));
        Assert.Equal(("Current track", "Artist"), await reader.ReadAsync(stuck, default));
        Assert.Equal(2, stuckReads);
    }

    [Fact]
    public async Task CallerCancellationIsPropagatedEvenIfTheReadDoesNotComplete()
    {
        using var cancellation = new CancellationTokenSource();
        var pending = new TaskCompletionSource<(string?, string?)>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken readToken = default;
        var reader = new MediaPropertiesReader<object>((_, token) =>
        {
            readToken = token;
            return pending.Task;
        }, TimeSpan.FromSeconds(5));

        var read = reader.ReadAsync(new object(), cancellation.Token).AsTask();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read.WaitAsync(TimeSpan.FromSeconds(2)));
        Assert.True(readToken.IsCancellationRequested);
        pending.SetCanceled();
    }
}
