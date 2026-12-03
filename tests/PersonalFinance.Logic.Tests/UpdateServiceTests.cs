using AtomFinance.WinUI.Services;
using Xunit;

namespace PersonalFinance.Logic.Tests;

public class UpdateServiceTests
{
    [Fact]
    public async Task RunDownloadLockedAsync_RejectsConcurrentDownloadAndResetsFlag()
    {
        var service = new UpdateService();
        Assert.False(service.IsUpdating);

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Task first = service.RunDownloadLockedAsync(async () =>
        {
            entered.SetResult();
            await release.Task;
        });

        await entered.Task;
        Assert.True(service.IsUpdating);

        bool concurrentExecuted = false;
        InvalidOperationException? ex = null;
        try
        {
            await service.RunDownloadLockedAsync(() =>
            {
                concurrentExecuted = true;
                return Task.CompletedTask;
            });
        }
        catch (InvalidOperationException caught)
        {
            ex = caught;
        }

        Assert.NotNull(ex);
        Assert.False(concurrentExecuted);

        release.SetResult();
        await first;
        Assert.False(service.IsUpdating);
    }
}
