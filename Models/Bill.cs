namespace PersonalFinance.Models;

public enum BillRecurrence
{
    None = 0,    // Mot lan
    Monthly = 1, // Hang thang
    Yearly = 2   // Hang nam
}

public enum BillStatus
{
    Paid,     // Da thanh toan (khoan mot lan)
    Overdue,  // Qua han
    DueToday, // Den han hom nay
    DueSoon,  // Trong khoang nhac truoc
    Upcoming  // Con xa
}

/// <summary>
/// A fee or bill that must be paid before a due date (ngày hạn trả), optionally repeating.
/// </summary>
public class Bill
{
    public const int DefaultRemindDaysBefore = 3;
    public const int MaxRemindDaysBefore = 60;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;

    /// <summary>Expected amount per period. 0 means the amount changes each period.</summary>
    public decimal Amount { get; set; }

    /// <summary>Next unpaid due date (date only).</summary>
    public DateTime DueDate { get; set; } = DateTime.Today;

    /// <summary>
    /// Day of month the bill is normally due (1–31). Keeps a bill due on the 31st
    /// from drifting to the 28th after February.
    /// </summary>
    public int AnchorDay { get; set; }

    public BillRecurrence Recurrence { get; set; } = BillRecurrence.Monthly;
    public int RemindDaysBefore { get; set; } = DefaultRemindDaysBefore;
    public string? CategoryId { get; set; }
    public string? AccountId { get; set; }
    public string Note { get; set; } = string.Empty;

    /// <summary>True once a one-time bill has been paid. Recurring bills never set this.</summary>
    public bool IsPaid { get; set; }

    public DateTime? LastPaidDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Bill Clone() => (Bill)MemberwiseClone();
}
