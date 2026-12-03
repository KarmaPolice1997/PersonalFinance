namespace AtomFinance.WinUI.Helpers;

/// <summary>
/// Lets only one dialog be on screen at a time.
/// WinUI throws if a second ContentDialog opens while one is already showing,
/// so every dialog goes through <see cref="RunAsync{T}"/>, which waits for the previous one to close.
/// </summary>
public sealed class DialogGate
{
    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<T> RunAsync<T>(Func<Task<T>> showDialog)
    {
        await _lock.WaitAsync();
        try
        {
            // Call the function passed in. Never call RunAsync here, or the second call
            // waits for a lock the first call still holds and no dialog ever appears.
            return await showDialog();
        }
        finally
        {
            _lock.Release();
        }
    }
}
