using AtomFinance.WinUI.Helpers;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using PersonalFinance.Models;
using PersonalFinance.Services;

namespace AtomFinance.WinUI.Services;

public sealed class BillNotificationService
{
    public const string EnabledSettingKey = "Bill_WindowsNotifications_Enabled";
    public const string LastShownSettingKey = "Bill_WindowsNotifications_LastShown";

    private readonly IFinanceService _financeService;

    public bool IsRegistered { get; private set; }

    public event EventHandler? NotificationClicked;

    public BillNotificationService(IFinanceService financeService)
    {
        _financeService = financeService;
    }

    public bool IsEnabled
    {
        get => !string.Equals(_financeService.GetSetting(EnabledSettingKey, "true"), "false", StringComparison.OrdinalIgnoreCase);
        set
        {
            _financeService.SetSetting(EnabledSettingKey, value ? "true" : "false");
            if (value)
            {
                CheckAndShowDueNotifications();
            }
        }
    }

    public bool IsDisabledByWindows
    {
        get
        {
            if (!IsRegistered)
                return false;

            try
            {
                return AppNotificationManager.Default.Setting != AppNotificationSetting.Enabled;
            }
            catch
            {
                return false;
            }
        }
    }

    public void Register()
    {
        if (IsRegistered)
            return;

        try
        {
            if (!AppNotificationManager.IsSupported())
            {
                ErrorLog.Log("BillNotificationService.Register", new PlatformNotSupportedException("AppNotificationManager is not supported in this environment."));
                return;
            }

            AppNotificationManager.Default.NotificationInvoked += OnNotificationInvoked;
            AppNotificationManager.Default.Register();
            IsRegistered = true;
        }
        catch (Exception ex)
        {
            IsRegistered = false;
            ErrorLog.Log("BillNotificationService.Register", ex);
        }
    }

    public void Unregister()
    {
        if (!IsRegistered)
            return;

        try
        {
            AppNotificationManager.Default.NotificationInvoked -= OnNotificationInvoked;
            AppNotificationManager.Default.Unregister();
        }
        catch (Exception ex)
        {
            ErrorLog.Log("BillNotificationService.Unregister", ex);
        }
        finally
        {
            IsRegistered = false;
        }
    }

    public void CheckAndShowDueNotifications(DateTime? now = null)
    {
        if (!IsRegistered || !IsEnabled)
            return;

        try
        {
            DateTime today = (now ?? DateTime.Today).Date;
            var bills = _financeService.GetBills();
            var lastShown = BillReminderPolicy.ParseLastShownMap(_financeService.GetSetting(LastShownSettingKey, string.Empty));
            var toNotify = BillReminderPolicy.SelectForToast(bills, today, lastShown);

            if (toNotify.Count == 0)
                return;

            if (toNotify.Count > 3)
            {
                string preview = string.Join(", ", toNotify.Take(3).Select(b => b.Name));
                string summaryBody = toNotify.Count > 3
                    ? $"{preview} và {toNotify.Count - 3} khoản khác"
                    : preview;

                var notification = new AppNotificationBuilder()
                    .AddText($"Có {toNotify.Count} khoản sắp đến hạn thanh toán")
                    .AddText(summaryBody)
                    .SetTag("summary")
                    .SetGroup("bills")
                    .BuildNotification();

                AppNotificationManager.Default.Show(notification);
            }
            else
            {
                foreach (var bill in toNotify)
                {
                    string amountText = bill.Amount > 0m ? Formatters.Currency(bill.Amount) : "Số tiền thay đổi";
                    var notification = new AppNotificationBuilder()
                        .AddText($"{bill.Name} · {BillSchedule.DescribeDue(bill, today)}")
                        .AddText($"{amountText} · hạn trả {BillSchedule.FormatDate(bill.DueDate)}")
                        .SetTag(bill.Id)
                        .SetGroup("bills")
                        .BuildNotification();

                    AppNotificationManager.Default.Show(notification);
                }
            }

            foreach (var bill in toNotify)
            {
                lastShown[bill.Id] = today;
            }

            _financeService.SetSetting(LastShownSettingKey, BillReminderPolicy.FormatLastShownMap(lastShown, today));
        }
        catch (Exception ex)
        {
            ErrorLog.Log("BillNotificationService.CheckAndShowDueNotifications", ex);
        }
    }

    private void OnNotificationInvoked(AppNotificationManager sender, AppNotificationActivatedEventArgs args)
    {
        NotificationClicked?.Invoke(this, EventArgs.Empty);
    }
}
