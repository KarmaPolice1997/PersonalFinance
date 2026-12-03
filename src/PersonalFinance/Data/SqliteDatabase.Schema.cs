using AtomFinance.WinUI.Models;

namespace AtomFinance.WinUI.Data;

public partial class SqliteDatabase
{
    private void InitializeSchema()
    {
        const string ddl = @"
            CREATE TABLE IF NOT EXISTS accounts (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                type INTEGER NOT NULL,
                initial_balance REAL NOT NULL,
                current_balance REAL NOT NULL,
                currency TEXT NOT NULL,
                description TEXT
            );

            CREATE TABLE IF NOT EXISTS categories (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                type INTEGER NOT NULL,
                description TEXT
            );

            CREATE TABLE IF NOT EXISTS transactions (
                id TEXT PRIMARY KEY,
                tx_date TEXT NOT NULL,
                amount REAL NOT NULL,
                type INTEGER NOT NULL,
                category_id TEXT,
                source_account_id TEXT,
                dest_account_id TEXT,
                note TEXT,
                created_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS settings (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );";
        Execute(ddl);
    }

    private void SeedDefaultCategoriesIfNew()
    {
        if (ExecuteScalarInt("PRAGMA user_version;") >= 1) return;

        bool hasExistingData =
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM accounts LIMIT 1);") != 0 ||
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM categories LIMIT 1);") != 0 ||
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM transactions LIMIT 1);") != 0 ||
            ExecuteScalarInt("SELECT EXISTS(SELECT 1 FROM settings LIMIT 1);") != 0;

        if (hasExistingData)
        {
            Execute("PRAGMA user_version = 1;");
            return;
        }

        // Fresh installs start with zero accounts and zero transactions; only starter categories are seeded.
        RunInTransaction(tx =>
        {
            Category[] categories =
            [
                new() { Id = "cat_food", Name = "Ăn uống & Cà phê", Type = TransactionType.Expense, Description = "Bữa ăn, tiệc tùng, cà phê" },
                new() { Id = "cat_rent", Name = "Tiền nhà & Điện nước", Type = TransactionType.Expense, Description = "Sinh hoạt phí cố định" },
                new() { Id = "cat_trans", Name = "Xăng xe & Đi lại", Type = TransactionType.Expense, Description = "Bảo dưỡng, đổ xăng, xe công nghệ" },
                new() { Id = "cat_shop", Name = "Mua sắm cá nhân", Type = TransactionType.Expense, Description = "Quần áo, đồ dùng gia đình" },
                new() { Id = "cat_health", Name = "Y tế & Sức khỏe", Type = TransactionType.Expense, Description = "Thuốc men, khám sức khỏe" },
                new() { Id = "cat_salary", Name = "Lương hàng tháng", Type = TransactionType.Income, Description = "Thu nhập chính" },
                new() { Id = "cat_bonus", Name = "Thưởng & Dự án", Type = TransactionType.Income, Description = "Thu nhập ngoài giờ" },
                new() { Id = "cat_invest", Name = "Lãi suất & Đầu tư", Type = TransactionType.Income, Description = "Cổ tức, lãi ngân hàng" }
            ];
            foreach (var c in categories) InsertCategoryCore(c, tx);

            Execute("PRAGMA user_version = 1;", tx);
        });
    }
}
