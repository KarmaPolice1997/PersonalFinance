using AtomFinance.WinUI.Helpers;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using PersonalFinance.Models;
using Windows.UI.Text;

namespace AtomFinance.WinUI.Models;

public record TransactionItem(
    string Id,
    string Title,
    string Subtitle,
    string AmountText,
    Brush AmountBrush,
    Brush BadgeBgBrush,
    string Glyph,
    Transaction RawTransaction
);

public record AccountItem(
    string Id,
    string Name,
    string BalanceText,
    string Description,
    string TypeName,
    int StyleIndex,
    Account RawAccount
);

public partial class DailyActivityItem : ObservableObject
{
    public string DayName { get; }
    public string FullDateLabel { get; }
    public decimal Amount { get; }
    public string AmountText { get; }
    public double NormalizedValue { get; }
    public bool IsToday { get; }
    public FontWeight DayFontWeight => IsToday ? FontWeights.Bold : FontWeights.Normal;

    [ObservableProperty]
    public partial double BarHeight { get; set; }

    [ObservableProperty]
    public partial double BarOpacity { get; set; }

    public DailyActivityItem(
        string dayName,
        string fullDateLabel,
        decimal amount,
        string amountText,
        double normalizedValue,
        double barHeight,
        double barOpacity,
        bool isToday)
    {
        DayName = dayName;
        FullDateLabel = fullDateLabel;
        Amount = amount;
        AmountText = amountText;
        NormalizedValue = normalizedValue;
        BarHeight = barHeight;
        BarOpacity = barOpacity;
        IsToday = isToday;
    }
}

public record NotificationItem(
    string Title,
    string Message,
    string TimeText,
    string Glyph,
    Brush AccentBrush,
    Brush BadgeBgBrush
);

public record BillItem(
    string Id,
    string Name,
    string DueLine,
    string AmountText,
    string StatusText,
    Brush StatusBgBrush,
    Brush StatusBorderBrush,
    double RowOpacity,
    Visibility PayButtonVisibility,
    BillStatus Status,
    Bill RawBill
)
{
    public static BillItem FromBill(Bill bill, DateTime today)
    {
        BillStatus status = BillSchedule.GetStatus(bill, today);
        string statusText = BillSchedule.DescribeDue(bill, today);
        string amountText = bill.Amount > 0m ? Formatters.Currency(bill.Amount) : "Số tiền thay đổi";
        string dueLine = $"Hạn trả {BillSchedule.FormatDate(bill.DueDate)} · {BillSchedule.DescribeRecurrence(bill.Recurrence)}";

        var (bgBrush, borderBrush) = status switch
        {
            BillStatus.Overdue or BillStatus.DueToday => (Formatters.RedBgBrush, Formatters.RedBrush),
            BillStatus.DueSoon => (Formatters.YellowBgBrush, Formatters.YellowBrush),
            BillStatus.Paid => (Formatters.MintBgBrush, Formatters.MintBrush),
            _ => (Formatters.PurpleBgBrush, Formatters.PurpleBrush)
        };

        return new BillItem(
            bill.Id,
            bill.Name,
            dueLine,
            amountText,
            statusText,
            bgBrush,
            borderBrush,
            status == BillStatus.Paid ? 0.6 : 1.0,
            status == BillStatus.Paid ? Visibility.Collapsed : Visibility.Visible,
            status,
            bill);
    }
}
