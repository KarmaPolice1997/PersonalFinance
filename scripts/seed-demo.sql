-- Atom Finance standalone demo data seed script.
-- Kept outside the installed app binary so fresh end-user installs start empty.
BEGIN TRANSACTION;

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
);

INSERT OR IGNORE INTO accounts (id, name, type, initial_balance, current_balance, currency, description) VALUES
    ('acc_cash', 'Ví tiền mặt', 0, 3000000, 3000000, 'VND', 'Tiêu dùng hằng ngày'),
    ('acc_bank', 'Ngân hàng Vietcombank', 1, 25000000, 25000000, 'VND', 'Nhận lương & Thanh toán'),
    ('acc_momo', 'Ví MoMo', 3, 1500000, 1500000, 'VND', 'Thanh toán hoá đơn'),
    ('acc_save', 'Sổ tiết kiệm', 4, 50000000, 50000000, 'VND', 'Quỹ dự phòng dài hạn');

INSERT OR IGNORE INTO categories (id, name, type, description) VALUES
    ('cat_food', 'Ăn uống & Cà phê', 0, 'Bữa ăn, tiệc tùng, cà phê'),
    ('cat_rent', 'Tiền nhà & Điện nước', 0, 'Sinh hoạt phí cố định'),
    ('cat_trans', 'Xăng xe & Đi lại', 0, 'Bảo dưỡng, đổ xăng, xe công nghệ'),
    ('cat_shop', 'Mua sắm cá nhân', 0, 'Quần áo, đồ dùng gia đình'),
    ('cat_health', 'Y tế & Sức khỏe', 0, 'Thuốc men, khám sức khỏe'),
    ('cat_salary', 'Lương hàng tháng', 1, 'Thu nhập chính'),
    ('cat_bonus', 'Thưởng & Dự án', 1, 'Thu nhập ngoài giờ'),
    ('cat_invest', 'Lãi suất & Đầu tư', 1, 'Cổ tức, lãi ngân hàng');

INSERT OR IGNORE INTO transactions (id, tx_date, amount, type, category_id, source_account_id, dest_account_id, note, created_at) VALUES
    ('tx_1', date('now', '-5 days') || ' 00:00:00', 20000000, 1, 'cat_salary', 'acc_bank', NULL, 'Lương công ty', strftime('%Y-%m-%dT%H:%M:%SZ', 'now')),
    ('tx_2', date('now', '-4 days') || ' 00:00:00', 4500000, 0, 'cat_rent', 'acc_bank', NULL, 'Tiền nhà tháng', strftime('%Y-%m-%dT%H:%M:%SZ', 'now')),
    ('tx_3', date('now', '-3 days') || ' 00:00:00', 1000000, 2, NULL, 'acc_bank', 'acc_cash', 'Rút tiền mặt chi tiêu', strftime('%Y-%m-%dT%H:%M:%SZ', 'now')),
    ('tx_4', date('now', '-2 days') || ' 00:00:00', 250000, 0, 'cat_food', 'acc_cash', NULL, 'Ăn trưa bạn bè', strftime('%Y-%m-%dT%H:%M:%SZ', 'now')),
    ('tx_5', date('now', '-1 day') || ' 00:00:00', 80000, 0, 'cat_trans', 'acc_cash', NULL, 'Đổ xăng xe máy', strftime('%Y-%m-%dT%H:%M:%SZ', 'now'));

UPDATE accounts
SET current_balance = ROUND(
    initial_balance
    + COALESCE((SELECT SUM(amount) FROM transactions WHERE type = 1 AND source_account_id = accounts.id), 0)
    - COALESCE((SELECT SUM(amount) FROM transactions WHERE type = 0 AND source_account_id = accounts.id), 0)
    - COALESCE((SELECT SUM(amount) FROM transactions WHERE type = 2 AND source_account_id = accounts.id), 0)
    + COALESCE((SELECT SUM(amount) FROM transactions WHERE type = 2 AND dest_account_id = accounts.id), 0),
    2
);

PRAGMA user_version = 1;
COMMIT;
