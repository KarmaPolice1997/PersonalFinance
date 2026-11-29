using AtomFinance.WinUI.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class DialogGateTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [TestMethod]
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
        Assert.IsTrue(await Finishes(run), "RunAsync never finished. Does it call itself instead of the dialog?");
        Assert.AreEqual(42, await run);
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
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
        Assert.IsFalse(secondStarted, "The second dialog opened while the first was still showing.");

        firstDialog.SetResult(true);
        Assert.IsTrue(await Finishes(Task.WhenAll(first, second)));
        Assert.IsTrue(secondStarted);
    }

    [TestMethod]
    public async Task RunAsync_WhenADialogThrows_TheNextDialogStillOpens()
    {
        var gate = new DialogGate();

        Task<bool> failing = gate.RunAsync<bool>(() => throw new InvalidOperationException("dialog failed"));
        Assert.IsTrue(await Finishes(failing), "RunAsync never finished.");
        Assert.IsInstanceOfType<InvalidOperationException>(failing.Exception?.InnerException);

        Task<bool> next = gate.RunAsync(() => Task.FromResult(true));
        Assert.IsTrue(await Finishes(next), "The gate stayed locked after a dialog threw.");
    }

    // Waits for the task without letting its exception escape, and gives up after the timeout.
    private static async Task<bool> Finishes(Task task) =>
        await Task.WhenAny(task, Task.Delay(Timeout)) == task;
}
