using AtomFinance.WinUI.Models;
using Microsoft.Data.Sqlite;

namespace AtomFinance.WinUI.Data;

public partial class SqliteDatabase
{
    #region Accounts CRUD
    public List<Account> GetAccounts() => GetAccounts(null);

    private List<Account> GetAccounts(SqliteTransaction? tx) => Query(
        "SELECT id, name, type, initial_balance, current_balance, currency, description FROM accounts ORDER BY name;",
        r => new Account
        {
            Id = r.GetString(0),
            Name = r.GetString(1),
            Type = (AccountType)r.GetInt32(2),
            InitialBalance = GetRoundedDecimal(r, 3),
            CurrentBalance = GetRoundedDecimal(r, 4),
            Currency = GetNullableString(r, 5) ?? "VND",
            Description = GetNullableString(r, 6) ?? string.Empty
        },
        tx);

    public void InsertAccount(Account a) => InsertAccountCore(a, null);

    private void InsertAccountCore(Account a, SqliteTransaction? tx) => Execute(
        "INSERT INTO accounts (id, name, type, initial_balance, current_balance, currency, description) VALUES ($id, $name, $type, $init, $curr, $cur, $desc);",
        tx,
        ("$id", a.Id),
        ("$name", a.Name),
        ("$type", (int)a.Type),
        ("$init", (double)a.InitialBalance),
        ("$curr", (double)a.CurrentBalance),
        ("$cur", a.Currency),
        ("$desc", a.Description));

    public void UpdateAccount(Account a) => RunInTransaction(tx =>
    {
        Execute(
            "UPDATE accounts SET name = $name, type = $type, initial_balance = $init, currency = $cur, description = $desc WHERE id = $id;",
            tx,
            ("$name", a.Name),
            ("$type", (int)a.Type),
            ("$init", (double)a.InitialBalance),
            ("$cur", a.Currency),
            ("$desc", a.Description),
            ("$id", a.Id));
        RecalculateBalancesInternal(tx);
    });

    public bool DeleteAccount(string id, out string error)
    {
        int hasTx = ExecuteScalarInt(
            "SELECT EXISTS(SELECT 1 FROM transactions WHERE source_account_id = $id OR dest_account_id = $id LIMIT 1);",
            null,
            ("$id", id));
        if (hasTx != 0)
        {
            error = "Không thể xóa tài khoản/ví đang có giao dịch phát sinh. Hãy xóa các giao dịch liên quan trước.";
            return false;
        }

        Execute("DELETE FROM accounts WHERE id = $id;", null, ("$id", id));
        error = string.Empty;
        return true;
    }
    #endregion

    #region Categories CRUD
    public List<Category> GetCategories(TransactionType? type = null)
    {
        string sql = type.HasValue
            ? "SELECT id, name, type, description FROM categories WHERE type = $type ORDER BY name;"
            : "SELECT id, name, type, description FROM categories ORDER BY name;";
        (string, object?)[] parameters = type.HasValue ? [("$type", (int)type.Value)] : [];

        return Query(sql, r => new Category
        {
            Id = r.GetString(0),
            Name = r.GetString(1),
            Type = (TransactionType)r.GetInt32(2),
            Description = GetNullableString(r, 3) ?? string.Empty
        }, null, parameters);
    }

    public void InsertCategory(Category c) => InsertCategoryCore(c, null);

    private void InsertCategoryCore(Category c, SqliteTransaction? tx) => Execute(
        "INSERT INTO categories (id, name, type, description) VALUES ($id, $name, $type, $desc);",
        tx,
        ("$id", c.Id),
        ("$name", c.Name),
        ("$type", (int)c.Type),
        ("$desc", c.Description));

    public void UpdateCategory(Category c) => Execute(
        "UPDATE categories SET name = $name, type = $type, description = $desc WHERE id = $id;",
        null,
        ("$name", c.Name),
        ("$type", (int)c.Type),
        ("$desc", c.Description),
        ("$id", c.Id));

    public bool DeleteCategory(string id, out string error)
    {
        int hasTx = ExecuteScalarInt(
            "SELECT EXISTS(SELECT 1 FROM transactions WHERE category_id = $id LIMIT 1);",
            null,
            ("$id", id));
        if (hasTx != 0)
        {
            error = "Không thể xóa danh mục đang có giao dịch liên kết.";
            return false;
        }

        Execute("DELETE FROM categories WHERE id = $id;", null, ("$id", id));
        error = string.Empty;
        return true;
    }
    #endregion
}
