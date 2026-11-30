using AtomFinance.WinUI.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class UpdateServiceTests
{
    [TestMethod]
    public async Task RunDownloadLockedAsync_RejectsConcurrentDownloadAndResetsFlag()
    {
        var service = new UpdateService();
        Assert.IsFalse(service.IsUpdating);

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Task first = service.RunDownloadLockedAsync(async () =>
        {
            entered.SetResult();
            await release.Task;
        });

        await entered.Task;
        Assert.IsTrue(service.IsUpdating);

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

        Assert.IsNotNull(ex);
        Assert.IsFalse(concurrentExecuted);

        release.SetResult();
        await first;
        Assert.IsFalse(service.IsUpdating);
    }
}
