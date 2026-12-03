using System.Reflection;
using AtomFinance.WinUI.Helpers;
using Velopack;
using Velopack.Sources;

namespace AtomFinance.WinUI.Services;

/// <summary>
/// Checks and applies Velopack updates hosted on GitHub Releases.
/// </summary>
public sealed class UpdateService
{
    public const string GitHubRepoUrl = "https://github.com/KarmaPolice1997/PersonalFinance";

    private readonly UpdateManager? _updateManager;
    private readonly SemaphoreSlim _downloadLock = new(1, 1);

    public bool IsInstalled => _updateManager?.IsInstalled ?? false;

    public bool IsUpdating => _downloadLock.CurrentCount == 0;

    public string CurrentVersionText { get; }

    public UpdateService()
    {
        try
        {
            var source = new GithubSource(GitHubRepoUrl, accessToken: null, prerelease: false);
            _updateManager = new UpdateManager(source);
        }
        catch (Exception ex)
        {
            ErrorLog.Log("UpdateService.ctor", ex);
        }

        CurrentVersionText = ResolveCurrentVersionText(_updateManager);
    }

    public async Task<UpdateInfo?> CheckForUpdatesAsync()
    {
        if (_updateManager == null || !_updateManager.IsInstalled)
            return null;

        return await _updateManager.CheckForUpdatesAsync();
    }

    public async Task DownloadAndApplyAsync(
        UpdateInfo update,
        Action<int>? onProgress = null,
        Action? beforeRestart = null,
        Action? restartFailed = null)
    {
        await RunDownloadLockedAsync(async () =>
        {
            if (_updateManager == null)
                throw new InvalidOperationException("UpdateManager chưa được khởi tạo.");

            await _updateManager.DownloadUpdatesAsync(update, onProgress);

            beforeRestart?.Invoke();
            try
            {
                _updateManager.ApplyUpdatesAndRestart(update.TargetFullRelease);
            }
            catch
            {
                // The app keeps running, so undo what beforeRestart did.
                restartFailed?.Invoke();
                throw;
            }
        });
    }

    internal async Task RunDownloadLockedAsync(Func<Task> action)
    {
        if (!await _downloadLock.WaitAsync(0))
            throw new InvalidOperationException("Đang tải bản cập nhật khác, vui lòng đợi.");

        try
        {
            await action();
        }
        finally
        {
            _downloadLock.Release();
        }
    }

    private static string ResolveCurrentVersionText(UpdateManager? updateManager)
    {
        if (updateManager?.CurrentVersion != null)
        {
            return updateManager.CurrentVersion.ToString();
        }

        var assembly = Assembly.GetExecutingAssembly();
        string? infoVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(infoVersion))
        {
            int plusIndex = infoVersion.IndexOf('+');
            return plusIndex > 0 ? infoVersion[..plusIndex] : infoVersion;
        }

        return assembly.GetName().Version?.ToString(3) ?? "2.0.0";
    }
}
