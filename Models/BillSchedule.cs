using System.Globalization;

namespace PersonalFinance.Models;

/// <summary>
/// Pure due-date rules for bills: status, reminder window, next period and display text.
/// </summary>
public static class BillSchedule
{
    public static int DaysUntilDue(Bill bill, DateTime today) =>
        (bill.DueDate.Date - today.Date).Days;

    public static BillStatus GetStatus(Bill bill, DateTime today)
    {
        if (bill.IsPaid)
            return BillStatus.Paid;

        int days = DaysUntilDue(bill, today);
        if (days < 0) return BillStatus.Overdue;
        if (days == 0) return BillStatus.DueToday;
        if (days <= Math.Max(0, bill.RemindDaysBefore)) return BillStatus.DueSoon;
        return BillStatus.Upcoming;
    }

    public static bool NeedsReminder(Bill bill, DateTime today) =>
        GetStatus(bill, today) is BillStatus.Overdue or BillStatus.DueToday or BillStatus.DueSoon;

    /// <summary>
    /// Returns the due date one period after <paramref name="dueDate"/>, keeping the anchor day
    /// where the month allows it (31 → 28/29 in February → back to 31 in March).
    /// </summary>
    public static DateTime NextDueDate(DateTime dueDate, BillRecurrence recurrence, int anchorDay)
    {
        int anchor = anchorDay is >= 1 and <= 31 ? anchorDay : dueDate.Day;

        switch (recurrence)
        {
            case BillRecurrence.Monthly:
            {
                var firstOfNext = new DateTime(dueDate.Year, dueDate.Month, 1).AddMonths(1);
                return WithClampedDay(firstOfNext.Year, firstOfNext.Month, anchor);
            }
            case BillRecurrence.Yearly:
                return WithClampedDay(dueDate.Year + 1, dueDate.Month, anchor);
            default:
                return dueDate.Date;
        }
    }

    /// <summary>
    /// Applies a payment: recurring bills move to the next period, one-time bills become paid.
    /// Returns a new instance; the input is not modified.
    /// </summary>
    public static Bill ApplyPayment(Bill bill, DateTime paidDate)
    {
        var updated = bill.Clone();
        updated.LastPaidDate = paidDate.Date;

        if (bill.Recurrence == BillRecurrence.None)
        {
            updated.IsPaid = true;
        }
        else
        {
            updated.DueDate = NextDueDate(bill.DueDate, bill.Recurrence, bill.AnchorDay);
        }

        return updated;
    }

    public static string DescribeDue(Bill bill, DateTime today)
    {
        int days = DaysUntilDue(bill, today);
        return GetStatus(bill, today) switch
        {
            BillStatus.Paid => "Đã thanh toán",
            BillStatus.Overdue => days == -1 ? "Quá hạn 1 ngày" : $"Quá hạn {-days} ngày",
            BillStatus.DueToday => "Đến hạn hôm nay",
            BillStatus.DueSoon => days == 1 ? "Đến hạn ngày mai" : $"Còn {days} ngày",
            _ => $"Còn {days} ngày"
        };
    }

    public static string DescribeRecurrence(BillRecurrence recurrence) => recurrence switch
    {
        BillRecurrence.Monthly => "Hằng tháng",
        BillRecurrence.Yearly => "Hằng năm",
        _ => "Một lần"
    };

    public static string FormatDate(DateTime date) =>
        date.ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture);

    /// <summary>Unpaid bills first (earliest due date first), then paid one-time bills (latest payment first).</summary>
    public static List<Bill> Sort(IEnumerable<Bill> bills)
    {
        var list = bills.ToList();
        var unpaid = list
            .Where(b => !b.IsPaid)
            .OrderBy(b => b.DueDate)
            .ThenBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase);
        var paid = list
            .Where(b => b.IsPaid)
            .OrderByDescending(b => b.LastPaidDate ?? b.DueDate)
            .ThenBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase);
        return unpaid.Concat(paid).ToList();
    }

    private static DateTime WithClampedDay(int year, int month, int day) =>
        new(year, month, Math.Min(day, DateTime.DaysInMonth(year, month)));
}
