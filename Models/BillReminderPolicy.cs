using System.Globalization;

namespace PersonalFinance.Models;

public sealed record BillReminderSummary(
    IReadOnlyList<Bill> DueBills,
    int OverdueCount,
    int DueTodayCount,
    int DueSoonCount)
{
    public int TotalDueCount => DueBills.Count;
}

/// <summary>
/// Pure policy for selecting and ordering due-date reminders and throttling Windows toast notifications.
/// </summary>
public static class BillReminderPolicy
{
    public static BillReminderSummary Evaluate(IEnumerable<Bill> bills, DateTime today)
    {
        DateTime refDate = today.Date;
        var dueBills = bills
            .Where(b => BillSchedule.NeedsReminder(b, refDate))
            .OrderBy(b => b.DueDate.Date)
            .ThenBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        int overdue = 0;
        int dueToday = 0;
        int dueSoon = 0;

        foreach (var bill in dueBills)
        {
            switch (BillSchedule.GetStatus(bill, refDate))
            {
                case BillStatus.Overdue:
                    overdue++;
                    break;
                case BillStatus.DueToday:
                    dueToday++;
                    break;
                case BillStatus.DueSoon:
                    dueSoon++;
                    break;
            }
        }

        return new BillReminderSummary(dueBills, overdue, dueToday, dueSoon);
    }

    public static IReadOnlyList<Bill> SelectForToast(
        IEnumerable<Bill> bills,
        DateTime today,
        IReadOnlyDictionary<string, DateTime> lastShownByBillId)
    {
        DateTime refDate = today.Date;
        var summary = Evaluate(bills, refDate);
        return summary.DueBills
            .Where(b => !(lastShownByBillId.TryGetValue(b.Id, out var lastShown) && lastShown.Date == refDate))
            .ToList();
    }

    public static Dictionary<string, DateTime> ParseLastShownMap(string? raw)
    {
        var map = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(raw))
            return map;

        foreach (string entry in raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int eq = entry.IndexOf('=');
            if (eq <= 0 || eq == entry.Length - 1)
                continue;

            string id = entry[..eq].Trim();
            string dateStr = entry[(eq + 1)..].Trim();
            if (!string.IsNullOrEmpty(id) &&
                DateTime.TryParseExact(dateStr, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                map[id] = date.Date;
            }
        }

        return map;
    }

    public static string FormatLastShownMap(IReadOnlyDictionary<string, DateTime> map, DateTime today)
    {
        DateTime refDate = today.Date;
        return string.Join(";",
            map.Where(kvp => !string.IsNullOrWhiteSpace(kvp.Key) && kvp.Value.Date == refDate)
               .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
               .Select(kvp => $"{kvp.Key}={kvp.Value:yyyy-MM-dd}"));
    }
}
