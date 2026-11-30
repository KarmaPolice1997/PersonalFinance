using AtomFinance.WinUI.Models;

namespace AtomFinance.WinUI.Helpers;

public readonly record struct FormResult<T>(bool IsValid, T? Value, string Error)
{
    public static FormResult<T> Ok(T value) => new(true, value, string.Empty);
    public static FormResult<T> Fail(string error) => new(false, default, error);
}

public sealed record ValidatedTransaction(
    bool IsNewTransfer,
    Transaction? Transaction,
    string? FromAccountId,
    string? ToAccountId,
    decimal Amount,
    DateTime Date,
    string Note);

public static class TransactionForm
{
    public static FormResult<ValidatedTransaction> Validate(
        int typeIndex,
        DateTimeOffset? pickedDate,
        string? amountText,
        int sourceAccountIndex,
        int destAccountIndex,
        int categoryIndex,
        IReadOnlyList<Account> accounts,
        IReadOnlyList<Category> expenseCategories,
        IReadOnlyList<Category> incomeCategories,
        string? noteText,
        Transaction? existing,
        DateTime now)
    {
        if (!CurrencyParser.TryParse(amountText, out decimal amount) || amount <= 0m)
            return FormResult<ValidatedTransaction>.Fail("Số tiền giao dịch không hợp lệ (phải lớn hơn 0).");

        if (sourceAccountIndex < 0 || sourceAccountIndex >= accounts.Count)
            return FormResult<ValidatedTransaction>.Fail("Vui lòng chọn tài khoản nguồn.");

        var sourceAccount = accounts[sourceAccountIndex];
        DateTime selectedDate = pickedDate?.DateTime ?? now;
        if (existing != null && selectedDate.Date == existing.TransactionDate.Date)
        {
            selectedDate = existing.TransactionDate;
        }
        else if (selectedDate.TimeOfDay == TimeSpan.Zero && selectedDate.Date == now.Date)
        {
            selectedDate = now;
        }

        string trimmedNote = noteText?.Trim() ?? string.Empty;

        if (typeIndex == 2)
        {
            if (accounts.Count < 2)
                return FormResult<ValidatedTransaction>.Fail("Cần ít nhất 2 tài khoản khác nhau để thực hiện chuyển khoản.");

            if (destAccountIndex < 0 || destAccountIndex >= accounts.Count)
                return FormResult<ValidatedTransaction>.Fail("Vui lòng chọn tài khoản đích.");

            var destAccount = accounts[destAccountIndex];
            if (sourceAccount.Id == destAccount.Id)
                return FormResult<ValidatedTransaction>.Fail("Tài khoản nguồn và tài khoản đích phải khác nhau.");

            if (existing != null)
            {
                var updated = new Transaction
                {
                    Id = existing.Id,
                    CreatedAt = existing.CreatedAt,
                    TransactionDate = selectedDate,
                    Amount = amount,
                    Type = TransactionType.Transfer,
                    CategoryId = null,
                    SourceAccountId = sourceAccount.Id,
                    DestinationAccountId = destAccount.Id,
                    Note = string.IsNullOrWhiteSpace(trimmedNote) ? "Chuyển tiền giữa các ví" : trimmedNote
                };
                return FormResult<ValidatedTransaction>.Ok(new ValidatedTransaction(false, updated, null, null, amount, selectedDate, updated.Note));
            }

            return FormResult<ValidatedTransaction>.Ok(new ValidatedTransaction(true, null, sourceAccount.Id, destAccount.Id, amount, selectedDate, trimmedNote));
        }

        var txType = typeIndex == 1 ? TransactionType.Income : TransactionType.Expense;
        var categories = txType == TransactionType.Income ? incomeCategories : expenseCategories;
        var selectedCategory = categoryIndex >= 0 && categoryIndex < categories.Count
            ? categories[categoryIndex]
            : null;

        var tx = existing != null
            ? new Transaction
            {
                Id = existing.Id,
                CreatedAt = existing.CreatedAt,
                TransactionDate = selectedDate,
                Amount = amount,
                Type = txType,
                CategoryId = selectedCategory?.Id,
                SourceAccountId = sourceAccount.Id,
                DestinationAccountId = null,
                Note = trimmedNote
            }
            : new Transaction
            {
                TransactionDate = selectedDate,
                Amount = amount,
                Type = txType,
                CategoryId = selectedCategory?.Id,
                SourceAccountId = sourceAccount.Id,
                Note = trimmedNote
            };

        return FormResult<ValidatedTransaction>.Ok(new ValidatedTransaction(false, tx, null, null, amount, selectedDate, trimmedNote));
    }
}

public static class AccountForm
{
    public static FormResult<Account> Validate(
        string? name,
        int typeIndex,
        string? initialBalanceText,
        string? description,
        Account? existing)
    {
        if (string.IsNullOrWhiteSpace(name))
            return FormResult<Account>.Fail("Tên tài khoản không được để trống.");

        decimal initialBalance = 0m;
        if (!string.IsNullOrWhiteSpace(initialBalanceText) && !CurrencyParser.TryParse(initialBalanceText, out initialBalance))
            return FormResult<Account>.Fail("Số dư ban đầu không hợp lệ.");

        var type = (AccountType)Math.Clamp(typeIndex, 0, 4);
        string trimmedName = name.Trim();
        string trimmedDesc = description?.Trim() ?? string.Empty;

        var account = existing != null
            ? new Account
            {
                Id = existing.Id,
                Name = trimmedName,
                Type = type,
                InitialBalance = initialBalance,
                CurrentBalance = existing.CurrentBalance,
                Currency = existing.Currency,
                Description = trimmedDesc,
                CreatedAt = existing.CreatedAt,
                IsActive = existing.IsActive
            }
            : new Account
            {
                Name = trimmedName,
                Type = type,
                InitialBalance = initialBalance,
                CurrentBalance = initialBalance,
                Description = trimmedDesc
            };

        return FormResult<Account>.Ok(account);
    }
}

public static class CategoryForm
{
    public static FormResult<Category> ValidateNew(string? name, int typeIndex)
    {
        if (string.IsNullOrWhiteSpace(name))
            return FormResult<Category>.Fail("Tên danh mục không được để trống.");

        return FormResult<Category>.Ok(new Category
        {
            Name = name.Trim(),
            Type = typeIndex == 1 ? TransactionType.Income : TransactionType.Expense
        });
    }
}

public static class MonthlyBudgetForm
{
    public static FormResult<decimal> Validate(string? amountText)
    {
        if (!CurrencyParser.TryParse(amountText, out decimal amount) || amount <= 0m)
            return FormResult<decimal>.Fail("Hạn mức chi tiêu tháng phải là số dương lớn hơn 0.");

        return FormResult<decimal>.Ok(amount);
    }
}
