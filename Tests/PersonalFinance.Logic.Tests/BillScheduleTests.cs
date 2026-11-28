using Microsoft.VisualStudio.TestTools.UnitTesting;
using PersonalFinance.Models;

namespace PersonalFinance.Logic.Tests;

[TestClass]
public class BillScheduleTests
{
    [TestMethod]
    public void GetStatus_WithThreeDayReminder_ReturnsExpectedStatus()
    {
        var today = new DateTime(2026, 11, 10);

        Assert.AreEqual(BillStatus.Upcoming, BillSchedule.GetStatus(CreateBill(today.AddDays(4), remindDays: 3), today));
        Assert.AreEqual(BillStatus.DueSoon, BillSchedule.GetStatus(CreateBill(today.AddDays(3), remindDays: 3), today));
        Assert.AreEqual(BillStatus.DueSoon, BillSchedule.GetStatus(CreateBill(today.AddDays(1), remindDays: 3), today));
        Assert.AreEqual(BillStatus.DueToday, BillSchedule.GetStatus(CreateBill(today, remindDays: 3), today));
        Assert.AreEqual(BillStatus.Overdue, BillSchedule.GetStatus(CreateBill(today.AddDays(-1), remindDays: 3), today));
        Assert.AreEqual(BillStatus.Paid, BillSchedule.GetStatus(CreateBill(today.AddDays(-1), remindDays: 3, isPaid: true), today));
    }

    [TestMethod]
    public void GetStatus_WithZeroDayReminder_OnlyRemindsOnOrAfterDueDate()
    {
        var today = new DateTime(2026, 11, 10);

        Assert.AreEqual(BillStatus.Upcoming, BillSchedule.GetStatus(CreateBill(today.AddDays(1), remindDays: 0), today));
        Assert.AreEqual(BillStatus.DueToday, BillSchedule.GetStatus(CreateBill(today, remindDays: 0), today));
        Assert.AreEqual(BillStatus.Overdue, BillSchedule.GetStatus(CreateBill(today.AddDays(-1), remindDays: 0), today));
    }

    [TestMethod]
    public void NextDueDate_MonthlyAnchorThirtyFirst_ClampsFebruaryAndRestoresThirtyFirst()
    {
        var jan31 = new DateTime(2026, 1, 31);
        var feb28 = BillSchedule.NextDueDate(jan31, BillRecurrence.Monthly, anchorDay: 31);
        var mar31 = BillSchedule.NextDueDate(feb28, BillRecurrence.Monthly, anchorDay: 31);

        Assert.AreEqual(new DateTime(2026, 2, 28), feb28);
        Assert.AreEqual(new DateTime(2026, 3, 31), mar31);

        var leapJan31 = new DateTime(2028, 1, 31);
        var leapFeb29 = BillSchedule.NextDueDate(leapJan31, BillRecurrence.Monthly, anchorDay: 31);
        var leapMar31 = BillSchedule.NextDueDate(leapFeb29, BillRecurrence.Monthly, anchorDay: 31);

        Assert.AreEqual(new DateTime(2028, 2, 29), leapFeb29);
        Assert.AreEqual(new DateTime(2028, 3, 31), leapMar31);
    }

    [TestMethod]
    public void NextDueDate_YearlyLeapDay_HandlesNonLeapAndLeapYears()
    {
        var leap2028 = new DateTime(2028, 2, 29);
        var next2029 = BillSchedule.NextDueDate(leap2028, BillRecurrence.Yearly, anchorDay: 29);
        Assert.AreEqual(new DateTime(2029, 2, 28), next2029);

        var feb2031 = new DateTime(2031, 2, 28);
        var next2032 = BillSchedule.NextDueDate(feb2031, BillRecurrence.Yearly, anchorDay: 29);
        Assert.AreEqual(new DateTime(2032, 2, 29), next2032);
    }

    [TestMethod]
    public void ApplyPayment_OneTimeAndMonthly_DoesNotMutateInputAndUpdatesState()
    {
        var paidDate = new DateTime(2026, 11, 15, 16, 45, 0);

        var oneTime = CreateBill(new DateTime(2026, 11, 20), recurrence: BillRecurrence.None);
        var oneTimeAfter = BillSchedule.ApplyPayment(oneTime, paidDate);

        Assert.IsFalse(oneTime.IsPaid);
        Assert.IsNull(oneTime.LastPaidDate);
        Assert.IsTrue(oneTimeAfter.IsPaid);
        Assert.AreEqual(new DateTime(2026, 11, 20), oneTimeAfter.DueDate);
        Assert.AreEqual(paidDate.Date, oneTimeAfter.LastPaidDate);

        var monthly = CreateBill(new DateTime(2026, 1, 31), recurrence: BillRecurrence.Monthly, anchorDay: 31);
        var monthlyAfter = BillSchedule.ApplyPayment(monthly, paidDate);

        Assert.AreEqual(new DateTime(2026, 1, 31), monthly.DueDate);
        Assert.IsNull(monthly.LastPaidDate);
        Assert.IsFalse(monthlyAfter.IsPaid);
        Assert.AreEqual(new DateTime(2026, 2, 28), monthlyAfter.DueDate);
        Assert.AreEqual(paidDate.Date, monthlyAfter.LastPaidDate);
    }

    [TestMethod]
    public void DescribeDue_ReturnsExpectedVietnameseLabels()
    {
        var today = new DateTime(2026, 11, 10);

        Assert.AreEqual("Đã thanh toán", BillSchedule.DescribeDue(CreateBill(today, isPaid: true), today));
        Assert.AreEqual("Quá hạn 1 ngày", BillSchedule.DescribeDue(CreateBill(today.AddDays(-1)), today));
        Assert.AreEqual("Quá hạn 3 ngày", BillSchedule.DescribeDue(CreateBill(today.AddDays(-3)), today));
        Assert.AreEqual("Đến hạn hôm nay", BillSchedule.DescribeDue(CreateBill(today), today));
        Assert.AreEqual("Đến hạn ngày mai", BillSchedule.DescribeDue(CreateBill(today.AddDays(1), remindDays: 3), today));
        Assert.AreEqual("Còn 2 ngày", BillSchedule.DescribeDue(CreateBill(today.AddDays(2), remindDays: 3), today));
        Assert.AreEqual("Còn 10 ngày", BillSchedule.DescribeDue(CreateBill(today.AddDays(10), remindDays: 3), today));
    }

    [TestMethod]
    public void Sort_PlacesUnpaidByDueDateThenPaidByLatestPayment()
    {
        var paidOlder = CreateBill(new DateTime(2026, 10, 1), isPaid: true, name: "Paid Older");
        paidOlder.LastPaidDate = new DateTime(2026, 10, 2);

        var paidNewer = CreateBill(new DateTime(2026, 10, 5), isPaid: true, name: "Paid Newer");
        paidNewer.LastPaidDate = new DateTime(2026, 11, 1);

        var unpaidLater = CreateBill(new DateTime(2026, 11, 20), isPaid: false, name: "Unpaid Later");
        var unpaidEarlier = CreateBill(new DateTime(2026, 11, 12), isPaid: false, name: "Unpaid Earlier");

        var sorted = BillSchedule.Sort([paidOlder, unpaidLater, paidNewer, unpaidEarlier]);

        CollectionAssert.AreEqual(
            new[] { "Unpaid Earlier", "Unpaid Later", "Paid Newer", "Paid Older" },
            sorted.Select(b => b.Name).ToArray());
    }

    private static Bill CreateBill(
        DateTime dueDate,
        int remindDays = 3,
        BillRecurrence recurrence = BillRecurrence.Monthly,
        int anchorDay = 0,
        bool isPaid = false,
        string name = "Test Bill") => new()
        {
            Name = name,
            DueDate = dueDate,
            RemindDaysBefore = remindDays,
            Recurrence = recurrence,
            AnchorDay = anchorDay > 0 ? anchorDay : dueDate.Day,
            IsPaid = isPaid
        };
}
