using AtomFinance.WinUI.Data;
using AtomFinance.WinUI.ViewModels;
using Microsoft.UI.Xaml;

namespace AtomFinance.WinUI.Services;

public sealed class AppServices
{
    private readonly SqliteDatabase _sqliteDatabase;
    private readonly DialogService _dialogService;
    private int _resourcesShutDown;

    public string DatabasePath => _sqliteDatabase.DatabasePath;
    public IFinanceService FinanceService { get; }
    public ThemeService ThemeService { get; }
    public IDialogService DialogService => _dialogService;
    public ShellViewModel ShellViewModel { get; }
    public UpdateService UpdateService { get; }

    public AppServices()
    {
        _sqliteDatabase = new SqliteDatabase();
        FinanceService = new FinanceService(_sqliteDatabase);
        ThemeService = new ThemeService(FinanceService);
        _dialogService = new DialogService(FinanceService, ThemeService);
        ShellViewModel = new ShellViewModel(ThemeService);
        UpdateService = new UpdateService();
    }

    public void AttachWindow(Window window)
    {
        _dialogService.SetWindow(window);
        ThemeService.Initialize(window);
    }

    public void ShutdownResources()
    {
        if (Interlocked.Exchange(ref _resourcesShutDown, 1) != 0)
            return;

        _sqliteDatabase.Dispose();
    }

    /// <summary>
    /// Undoes <see cref="ShutdownResources"/> when an update restart fails and the app keeps running,
    /// so closing the window still shuts down cleanly. The database reopens by itself on its next query.
    /// </summary>
    public void ResumeResources()
    {
        Interlocked.Exchange(ref _resourcesShutDown, 0);
    }

    public DashboardViewModel CreateDashboardViewModel() => new(FinanceService, DialogService, ShellViewModel);

    public TransactionsViewModel CreateTransactionsViewModel() => new(FinanceService, DialogService, ShellViewModel);

    public AccountsViewModel CreateAccountsViewModel() => new(FinanceService, DialogService);

    public SettingsViewModel CreateSettingsViewModel() => new(
        FinanceService,
        DialogService,
        ThemeService,
        UpdateService,
        ShutdownResources,
        ResumeResources);
}
