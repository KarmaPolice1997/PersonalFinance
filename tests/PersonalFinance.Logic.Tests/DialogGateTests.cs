using AtomFinance.WinUI.Helpers;
using Xunit;

namespace PersonalFinance.Logic.Tests;

public class DialogGateTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task RunAsync_CallsTheDialogOnceAndReturnsItsResult()
    {
        var gate = new DialogGate();
        int calls = 0;

        Task<int> run = gate.RunAsync(() =>
        {
            calls++;
            return Task.FromResult(42);
        });

        // A gate that waits on itself never finishes, so time out instead of hanging the test run.
        Assert.True(await Finishes(run), "RunAsync never finished. Does it call itself instead of the dialog?");
        Assert.Equal(42, await run);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task RunAsync_SecondDialogWaitsUntilTheFirstCloses()
    {
        var gate = new DialogGate();
        var firstDialog = new TaskCompletionSource<bool>();
        bool secondStarted = false;

        Task<bool> first = gate.RunAsync(() => firstDialog.Task);
        Task<bool> second = gate.RunAsync(() =>
        {
            secondStarted = true;
            return Task.FromResult(true);
        });

        await Task.Delay(100);
        Assert.False(secondStarted, "The second dialog opened while the first was still showing.");

        firstDialog.SetResult(true);
        Assert.True(await Finishes(Task.WhenAll(first, second)));
        Assert.True(secondStarted);
    }

    [Fact]
    public async Task RunAsync_WhenADialogThrows_TheNextDialogStillOpens()
    {
        var gate = new DialogGate();

        Task<bool> failing = gate.RunAsync<bool>(() => throw new InvalidOperationException("dialog failed"));
        Assert.True(await Finishes(failing), "RunAsync never finished.");
        Assert.IsType<InvalidOperationException>(failing.Exception?.InnerException);

        Task<bool> next = gate.RunAsync(() => Task.FromResult(true));
        Assert.True(await Finishes(next), "The gate stayed locked after a dialog threw.");
    }

    // Waits for the task without letting its exception escape, and gives up after the timeout.
    private static async Task<bool> Finishes(Task task) =>
        await Task.WhenAny(task, Task.Delay(Timeout)) == task;
}
