using System.Diagnostics;
using System.Globalization;
using AtomFinance.WinUI.Models;
using Microsoft.Data.Sqlite;

namespace AtomFinance.WinUI.Data;

public partial class SqliteDatabase
{
    private static DateTime ParseStoredDate(string raw, string rowId, string columnName, DateTime fallback, string exactFormat)
    {
        if (DateTime.TryParseExact(raw, exactFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var exact))
            return exact;
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var inv))
            return inv;
        if (DateTime.TryParse(raw, CultureInfo.CurrentCulture, DateTimeStyles.None, out var local))
            return local;

        Debug.WriteLine($"[SqliteDatabase] Could not parse {columnName} ('{raw}') for transaction '{rowId}'; falling back to {fallback:o}.");
        return fallback;
    }

    #region Transactions CRUD
    public List<Transaction> GetTransactions() => GetTransactions(null);

    private List<Transaction> GetTransactions(SqliteTransaction? tx) => Query(
        "SELECT id, tx_date, amount, type, category_id, source_account_id, dest_account_id, note, created_at FROM transactions ORDER BY tx_date DESC, created_at DESC;",
        r =>
        {
            string id = r.GetString(0);
            string dateStr = GetNullableString(r, 1) ?? string.Empty;
            string createdStr = GetNullableString(r, 8) ?? string.Empty;
            DateTime createdAt = ParseStoredDate(createdStr, id, "created_at", DateTime.Now, "o");
            DateTime txDate = ParseStoredDate(dateStr, id, "tx_date", createdAt, "yyyy-MM-dd HH:mm:ss");

            return new Transaction
            {
                Id = id,
                TransactionDate = txDate,
                Amount = GetRoundedDecimal(r, 2),
                Type = (TransactionType)r.GetInt32(3),
                CategoryId = GetNullableString(r, 4),
                SourceAccountId = GetNullableString(r, 5),
                DestinationAccountId = GetNullableString(r, 6),
                Note = GetNullableString(r, 7) ?? string.Empty,
                CreatedAt = createdAt
            };
        },
        tx);

    public void InsertTransaction(Transaction t, bool recalculate = true)
    {
        if (recalculate)
        {
            RunInTransaction(tx =>
            {
                InsertTransactionCore(t, tx);
                RecalculateBalancesInternal(tx);
            });
        }
        else
        {
            InsertTransactionCore(t, null);
        }
    }

    private void InsertTransactionCore(Transaction t, SqliteTransaction? tx) => Execute(
        "INSERT INTO transactions (id, tx_date, amount, type, category_id, source_account_id, dest_account_id, note, created_at) " +
        "VALUES ($id, $date, $amount, $type, $cat, $src, $dst, $note, $created);",
        tx,
        ("$id", t.Id),
        ("$date", t.TransactionDate.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
        ("$amount", (double)t.Amount),
        ("$type", (int)t.Type),
        ("$cat", t.CategoryId),
        ("$src", t.SourceAccountId),
        ("$dst", t.DestinationAccountId),
        ("$note", t.Note),
        ("$created", t.CreatedAt.ToString("o", CultureInfo.InvariantCulture)));

    public void UpdateTransaction(Transaction t) => RunInTransaction(tx =>
    {
        Execute(
            "UPDATE transactions SET tx_date = $date, amount = $amount, type = $type, category_id = $cat, source_account_id = $src, dest_account_id = $dst, note = $note WHERE id = $id;",
            tx,
            ("$date", t.TransactionDate.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
            ("$amount", (double)t.Amount),
            ("$type", (int)t.Type),
            ("$cat", t.CategoryId),
            ("$src", t.SourceAccountId),
            ("$dst", t.DestinationAccountId),
            ("$note", t.Note),
            ("$id", t.Id));
        RecalculateBalancesInternal(tx);
    });

    public void DeleteTransaction(string id) => RunInTransaction(tx =>
    {
        Execute("DELETE FROM transactions WHERE id = $id;", tx, ("$id", id));
        RecalculateBalancesInternal(tx);
    });

    public void RecalculateBalances(bool useTransaction = true)
    {
        if (useTransaction)
        {
            RunInTransaction(RecalculateBalancesInternal);
        }
        else
        {
            RecalculateBalancesInternal(null);
        }
    }

    private void RecalculateBalancesInternal(SqliteTransaction? tx)
    {
        var accounts = GetAccounts(tx).ToDictionary(a => a.Id);
        foreach (var a in accounts.Values)
        {
            a.CurrentBalance = a.InitialBalance;
        }

        var txs = GetTransactions(tx).OrderBy(t => t.TransactionDate).ThenBy(t => t.CreatedAt);
        foreach (var item in txs)
        {
            if (item.Type == TransactionType.Income && item.SourceAccountId != null && accounts.TryGetValue(item.SourceAccountId, out var accIn))
            {
                accIn.CurrentBalance += item.Amount;
            }
            else if (item.Type == TransactionType.Expense && item.SourceAccountId != null && accounts.TryGetValue(item.SourceAccountId, out var accOut))
            {
                accOut.CurrentBalance -= item.Amount;
            }
            else if (item.Type == TransactionType.Transfer)
            {
                if (item.SourceAccountId != null && accounts.TryGetValue(item.SourceAccountId, out var src))
                {
                    src.CurrentBalance -= item.Amount;
                }
                if (item.DestinationAccountId != null && accounts.TryGetValue(item.DestinationAccountId, out var dst))
                {
                    dst.CurrentBalance += item.Amount;
                }
            }
        }

        foreach (var a in accounts.Values)
        {
            Execute(
                "UPDATE accounts SET current_balance = $balance WHERE id = $id;",
                tx,
                ("$balance", (double)Math.Round(a.CurrentBalance, 2, MidpointRounding.AwayFromZero)),
                ("$id", a.Id));
        }
    }
    #endregion
}
