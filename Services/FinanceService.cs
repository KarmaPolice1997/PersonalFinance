using System.Globalization;
using PersonalFinance.Data;
using PersonalFinance.Models;

namespace PersonalFinance.Services;

public class FinanceService : IFinanceService
{
    public const string MonthlyBudgetKey = "Monthly_Budget_Target";
    public const decimal DefaultMonthlyBudget = 15_000_000m;

    private readonly SqliteDatabase _db;

    public event EventHandler? DataChanged;

    public string DatabasePath => _db.DatabasePath;

    public FinanceService(SqliteDatabase db)
    {
        _db = db;
    }

    public List<Account> GetAllAccounts() => _db.GetAccounts();

    public void CreateAccount(Account a)
    {
        if (string.IsNullOrWhiteSpace(a.Name))
            throw new ArgumentException("Tên tài khoản không được để trống.");

        a.CurrentBalance = a.InitialBalance;
        _db.InsertAccount(a);
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateAccount(Account a)
    {
        if (string.IsNullOrWhiteSpace(a.Name))
            throw new ArgumentException("Tên tài khoản không được để trống.");

        _db.UpdateAccount(a);
        _db.RecalculateBalances();
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool DeleteAccount(string id, out string error)
    {
        bool success = _db.DeleteAccount(id, out error);
        if (success)
        {
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
        return success;
    }

    public List<Category> GetAllCategories(TransactionType? type = null) => _db.GetCategories(type);

    public void CreateCategory(Category c)
    {
        if (string.IsNullOrWhiteSpace(c.Name))
            throw new ArgumentException("Tên danh mục không được để trống.");

        _db.InsertCategory(c);
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateCategory(Category c)
    {
        if (string.IsNullOrWhiteSpace(c.Name))
            throw new ArgumentException("Tên danh mục không được để trống.");

        _db.UpdateCategory(c);
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool DeleteCategory(string id, out string error)
    {
        bool success = _db.DeleteCategory(id, out error);
        if (success)
        {
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
        return success;
    }

    public List<Transaction> GetTransactions(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? accountId = null,
        string? categoryId = null,
        TransactionType? type = null,
        string? keyword = null)
    {
        var query = _db.GetTransactions().AsEnumerable();

        if (fromDate.HasValue)
            query = query.Where(t => t.TransactionDate.Date >= fromDate.Value.Date);

        if (toDate.HasValue)
            query = query.Where(t => t.TransactionDate.Date <= toDate.Value.Date);

        if (!string.IsNullOrEmpty(accountId))
            query = query.Where(t => t.SourceAccountId == accountId || t.DestinationAccountId == accountId);

        if (!string.IsNullOrEmpty(categoryId))
            query = query.Where(t => t.CategoryId == categoryId);

        if (type.HasValue)
            query = query.Where(t => t.Type == type.Value);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            string kw = keyword.Trim();
            var categories = _db.GetCategories().ToDictionary(c => c.Id, c => c.Name);
            var accounts = _db.GetAccounts().ToDictionary(a => a.Id, a => a.Name);

            query = query.Where(t =>
            {
                if (t.Note.Contains(kw, StringComparison.OrdinalIgnoreCase))
                    return true;

                if (t.CategoryId != null && categories.TryGetValue(t.CategoryId, out var catName) &&
                    catName.Contains(kw, StringComparison.OrdinalIgnoreCase))
                    return true;

                if (t.SourceAccountId != null && accounts.TryGetValue(t.SourceAccountId, out var accName) &&
                    accName.Contains(kw, StringComparison.OrdinalIgnoreCase))
                    return true;

                return false;
            });
        }

        return query.OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.CreatedAt).ToList();
    }

    public void AddTransaction(Transaction t)
    {
        if (t.Amount <= 0)
            throw new ArgumentException("Số tiền giao dịch phải lớn hơn 0.");

        _db.InsertTransaction(t);
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateTransaction(Transaction t)
    {
        if (t.Amount <= 0)
            throw new ArgumentException("Số tiền giao dịch phải lớn hơn 0.");

        _db.UpdateTransaction(t);
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public void DeleteTransaction(string id)
    {
        _db.DeleteTransaction(id);
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public void TransferFunds(string fromAccountId, string toAccountId, decimal amount, DateTime date, string note)
    {
        if (fromAccountId == toAccountId)
            throw new ArgumentException("Ví gửi và ví nhận phải khác nhau.");

        if (amount <= 0)
            throw new ArgumentException("Số tiền chuyển phải lớn hơn 0.");

        var tx = new Transaction
        {
            Id = Guid.NewGuid().ToString("N"),
            TransactionDate = date,
            Amount = amount,
            Type = TransactionType.Transfer,
            SourceAccountId = fromAccountId,
            DestinationAccountId = toAccountId,
            Note = string.IsNullOrWhiteSpace(note) ? "Chuyển tiền giữa các ví" : note,
            CreatedAt = DateTime.Now
        };

        AddTransaction(tx);
    }

    public FinancialSummary GetSummary(DateTime? fromDate = null, DateTime? toDate = null)
    {
        var accounts = _db.GetAccounts();
        var allTx = GetTransactions(fromDate, toDate);
        var categories = _db.GetCategories().ToDictionary(c => c.Id, c => c.Name);

        var summary = new FinancialSummary
        {
            TotalAssets = accounts.Sum(a => a.CurrentBalance),
            TotalIncome = allTx.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount),
            TotalExpense = allTx.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount)
        };

        foreach (var acc in accounts)
        {
            summary.BalanceByAccount[acc.Name] = acc.CurrentBalance;
        }

        var expenseTx = allTx.Where(t => t.Type == TransactionType.Expense);
        foreach (var group in expenseTx.GroupBy(t => t.CategoryId ?? "Khác"))
        {
            string catName = categories.TryGetValue(group.Key, out var name) ? name : "Khác";
            summary.ExpenseByCategory[catName] = group.Sum(t => t.Amount);
        }

        return summary;
    }

    public void BackupDatabase(string targetPath)
    {
        _db.BackupDatabase(targetPath);
    }

    public void RestoreDatabase(string sourcePath)
    {
        try
        {
            _db.RestoreDatabase(sourcePath);
        }
        finally
        {
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public List<Bill> GetBills() => BillSchedule.Sort(_db.GetBills());

    public void CreateBill(Bill bill)
    {
        ValidateAndNormalizeBill(bill);
        _db.InsertBill(bill);
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateBill(Bill bill)
    {
        ValidateAndNormalizeBill(bill);
        _db.UpdateBill(bill);
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public void DeleteBill(string id)
    {
        _db.DeleteBill(id);
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public Bill PayBill(string billId, DateTime paidDate, decimal amount, string? accountId, bool recordTransaction = true)
    {
        var existing = _db.GetBills().FirstOrDefault(b => b.Id == billId)
            ?? throw new InvalidOperationException($"Không tìm thấy khoản cần trả với mã '{billId}'.");

        Transaction? expense = null;
        if (recordTransaction)
        {
            if (amount <= 0m)
            {
                throw new ArgumentException("Số tiền thanh toán phải lớn hơn 0 khi ghi vào sổ giao dịch.", nameof(amount));
            }

            if (string.IsNullOrWhiteSpace(accountId) || !_db.GetAccounts().Any(a => a.Id == accountId))
            {
                throw new ArgumentException("Vui lòng chọn tài khoản thanh toán hợp lệ.", nameof(accountId));
            }

            string? validCategoryId = existing.CategoryId != null &&
                _db.GetCategories().Any(c => c.Id == existing.CategoryId)
                ? existing.CategoryId
                : null;

            DateTime txDate = paidDate.TimeOfDay == TimeSpan.Zero && paidDate.Date == DateTime.Today
                ? DateTime.Now
                : paidDate;

            expense = new Transaction
            {
                Id = Guid.NewGuid().ToString("N"),
                TransactionDate = txDate,
                Amount = amount,
                Type = TransactionType.Expense,
                CategoryId = validCategoryId,
                SourceAccountId = accountId,
                Note = $"Thanh toán: {existing.Name}",
                CreatedAt = DateTime.Now
            };
        }

        var updated = BillSchedule.ApplyPayment(existing, paidDate);
        _db.PayBill(updated, expense);
        DataChanged?.Invoke(this, EventArgs.Empty);
        return updated;
    }

    private static void ValidateAndNormalizeBill(Bill bill)
    {
        if (string.IsNullOrWhiteSpace(bill.Name))
            throw new ArgumentException("Tên khoản cần trả không được để trống.", nameof(bill));

        if (bill.Amount < 0m)
            throw new ArgumentException("Số tiền không được âm.", nameof(bill));

        if (bill.RemindDaysBefore < 0 || bill.RemindDaysBefore > Bill.MaxRemindDaysBefore)
            throw new ArgumentException($"Số ngày nhắc trước phải nằm trong khoảng 0–{Bill.MaxRemindDaysBefore}.", nameof(bill));

        bill.Name = bill.Name.Trim();
        bill.Note = bill.Note?.Trim() ?? string.Empty;
        bill.DueDate = bill.DueDate.Date;
        if (bill.AnchorDay is < 1 or > 31)
        {
            bill.AnchorDay = bill.DueDate.Day;
        }
    }

    public decimal GetMonthlyBudget()
    {
        string raw = _db.GetSetting(MonthlyBudgetKey, string.Empty);
        if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsed) && parsed > 0m)
        {
            return parsed;
        }
        return DefaultMonthlyBudget;
    }

    public void SetMonthlyBudget(decimal amount)
    {
        if (amount <= 0m)
        {
            throw new ArgumentException("Hạn mức chi tiêu tháng phải lớn hơn 0.", nameof(amount));
        }

        _db.SetSetting(MonthlyBudgetKey, amount.ToString(CultureInfo.InvariantCulture));
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public string GetSetting(string key, string defaultValue = "")
    {
        return _db.GetSetting(key, defaultValue);
    }

    public void SetSetting(string key, string value)
    {
        _db.SetSetting(key, value);
    }

    public void NotifyDataChanged()
    {
        DataChanged?.Invoke(this, EventArgs.Empty);
    }
}
