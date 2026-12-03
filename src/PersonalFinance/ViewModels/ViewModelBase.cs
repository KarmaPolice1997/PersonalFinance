using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Dispatching;
using AtomFinance.WinUI.Services;

namespace AtomFinance.WinUI.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    protected readonly IFinanceService FinanceService;
    private readonly DispatcherQueue? _dispatcherQueue;
    private bool _isActive = true;
    private bool _hasPendingRefresh;

    protected ViewModelBase(IFinanceService financeService)
    {
        FinanceService = financeService;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();

        FinanceService.DataChanged += OnDataChangedInternal;
    }

    public void SetActive(bool isActive)
    {
        _isActive = isActive;
        if (isActive && _hasPendingRefresh)
        {
            _hasPendingRefresh = false;
            OnDataRefreshed();
        }
    }

    protected DispatcherQueueTimer? CreateDebounceTimer(Action onTick, int delayMs = 200)
    {
        if (_dispatcherQueue == null)
            return null;

        var timer = _dispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(delayMs);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => onTick();
        return timer;
    }

    protected static void TriggerDebounced(DispatcherQueueTimer? timer, Action immediateFallback)
    {
        if (timer != null)
        {
            timer.Stop();
            timer.Start();
        }
        else
        {
            immediateFallback();
        }
    }

    private void OnDataChangedInternal(object? sender, EventArgs e)
    {
        if (_dispatcherQueue != null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(HandleDataChanged);
        }
        else
        {
            HandleDataChanged();
        }
    }

    private void HandleDataChanged()
    {
        if (!_isActive)
        {
            _hasPendingRefresh = true;
            return;
        }

        _hasPendingRefresh = false;
        OnDataRefreshed();
    }

    protected virtual void OnDataRefreshed()
    {
    }
}
