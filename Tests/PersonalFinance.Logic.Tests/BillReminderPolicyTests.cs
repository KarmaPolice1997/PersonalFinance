using Microsoft.VisualStudio.TestTools.UnitTesting;
using PersonalFinance.Models;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class BillReminderPolicyTests
{
    [TestMethod]
    public void Evaluate_OrdersMostOverdueThenDueTodayThenDueSoonAndCountsGroups()
    {
        var today = new DateTime(2026, 11, 20);

        var bills = new[]
        {
            new Bill { Id = "upcoming", Name = "Upcoming", DueDate = today.AddDays(5), RemindDaysBefore = 3 },
            new Bill { Id = "paid", Name = "Paid", DueDate = today.AddDays(-2), RemindDaysBefore = 3, IsPaid = true },
            new Bill { Id = "soon", Name = "Soon", DueDate = today.AddDays(2), RemindDaysBefore = 3 },
            new Bill { Id = "today", Name = "Today", DueDate = today, RemindDaysBefore = 3 },
            new Bill { Id = "over1", Name = "Overdue 1", DueDate = today.AddDays(-1), RemindDaysBefore = 3 },
            new Bill { Id = "over4", Name = "Overdue 4", DueDate = today.AddDays(-4), RemindDaysBefore = 3 }
        };

        var summary = BillReminderPolicy.Evaluate(bills, today);

        Assert.AreEqual(4, summary.TotalDueCount);
        Assert.AreEqual(2, summary.OverdueCount);
        Assert.AreEqual(1, summary.DueTodayCount);
        Assert.AreEqual(1, summary.DueSoonCount);
        CollectionAssert.AreEqual(
            new[] { "over4", "over1", "today", "soon" },
            summary.DueBills.Select(b => b.Id).ToArray());
    }

    [TestMethod]
    public void SelectForToast_LimitsEachBillToOncePerDay()
    {
        var today = new DateTime(2026, 11, 20);
        var bills = new[]
        {
            new Bill { Id = "b1", Name = "Điện", DueDate = today, RemindDaysBefore = 3 },
            new Bill { Id = "b2", Name = "Nước", DueDate = today.AddDays(1), RemindDaysBefore = 3 },
            new Bill { Id = "b3", Name = "Internet", DueDate = today.AddDays(10), RemindDaysBefore = 3 }
        };

        var lastShown = new Dictionary<string, DateTime>
        {
            ["b1"] = today,
            ["b2"] = today.AddDays(-1)
        };

        var toastsToday = BillReminderPolicy.SelectForToast(bills, today, lastShown);
        CollectionAssert.AreEqual(new[] { "b2" }, toastsToday.Select(b => b.Id).ToArray());

        var toastsTomorrow = BillReminderPolicy.SelectForToast(bills, today.AddDays(1), lastShown);
        CollectionAssert.AreEqual(new[] { "b1", "b2" }, toastsTomorrow.Select(b => b.Id).ToArray());
    }

    [TestMethod]
    public void LastShownMap_RoundTripAndPrunesOldEntries()
    {
        var today = new DateTime(2026, 11, 20);
        var map = new Dictionary<string, DateTime>
        {
            ["old"] = today.AddDays(-1),
            ["cur"] = today
        };

        string formatted = BillReminderPolicy.FormatLastShownMap(map, today);
        Assert.AreEqual("cur=2026-11-20", formatted);

        var parsed = BillReminderPolicy.ParseLastShownMap(formatted + ";invalid;bad=notdate");
        Assert.AreEqual(1, parsed.Count);
        Assert.AreEqual(today, parsed["cur"]);
    }
}
