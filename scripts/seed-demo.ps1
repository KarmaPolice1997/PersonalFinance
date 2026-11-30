param(
    [string]$DbPath = "",
    [switch]$Reset,
    [switch]$Force
)

$ErrorActionPreference = "Stop"

$defaultDbPath = [System.IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA "AtomFinance\personal_finance.db"))
$targetDbPath = if ([string]::IsNullOrWhiteSpace($DbPath)) {
    $defaultDbPath
} else {
    [System.IO.Path]::GetFullPath($DbPath)
}

$sqlPath = Join-Path $PSScriptRoot "seed-demo.sql"
if (-not (Test-Path $sqlPath)) {
    Write-Error "Missing seed SQL script at '$sqlPath'."
    exit 1
}

if ($targetDbPath.Equals($defaultDbPath, [System.StringComparison]::OrdinalIgnoreCase)) {
    $running = Get-Process -Name "PersonalFinance" -ErrorAction SilentlyContinue
    if ($running) {
        Write-Error "Please close Atom Finance before seeding '$targetDbPath'."
        exit 1
    }
}

$targetDir = Split-Path -Parent $targetDbPath
if (-not [string]::IsNullOrWhiteSpace($targetDir) -and -not (Test-Path $targetDir)) {
    New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
}

if (-not ("AtomFinanceWinSqlite" -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class AtomFinanceWinSqlite
{
    private const string DllName = "winsqlite3.dll";

    [DllImport(DllName, EntryPoint = "sqlite3_open16", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)] string filename, out IntPtr db);

    [DllImport(DllName, EntryPoint = "sqlite3_close", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_close(IntPtr db);

    [DllImport(DllName, EntryPoint = "sqlite3_exec", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_exec(IntPtr db, byte[] sqlUtf8, IntPtr callback, IntPtr arg, out IntPtr errMsg);

    [DllImport(DllName, EntryPoint = "sqlite3_free", CallingConvention = CallingConvention.Winapi)]
    private static extern void sqlite3_free(IntPtr ptr);

    [DllImport(DllName, EntryPoint = "sqlite3_prepare16_v2", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_prepare16_v2(IntPtr db, [MarshalAs(UnmanagedType.LPWStr)] string zSql, int nByte, out IntPtr ppStmt, IntPtr pzTail);

    [DllImport(DllName, EntryPoint = "sqlite3_step", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_step(IntPtr pStmt);

    [DllImport(DllName, EntryPoint = "sqlite3_column_int", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_column_int(IntPtr pStmt, int col);

    [DllImport(DllName, EntryPoint = "sqlite3_finalize", CallingConvention = CallingConvention.Winapi)]
    private static extern int sqlite3_finalize(IntPtr pStmt);

    [DllImport(DllName, EntryPoint = "sqlite3_errmsg16", CallingConvention = CallingConvention.Winapi)]
    private static extern IntPtr sqlite3_errmsg16(IntPtr db);

    public static IntPtr Open(string path)
    {
        IntPtr db;
        int rc = sqlite3_open16(path, out db);
        if (rc != 0)
        {
            string msg = db != IntPtr.Zero ? (Marshal.PtrToStringUni(sqlite3_errmsg16(db)) ?? "open failed") : "open failed";
            if (db != IntPtr.Zero) sqlite3_close(db);
            throw new InvalidOperationException(string.Format("SQLite open error ({0}): {1}", rc, msg));
        }
        return db;
    }

    public static void Close(IntPtr db)
    {
        if (db != IntPtr.Zero) sqlite3_close(db);
    }

    public static void Exec(IntPtr db, string sql)
    {
        byte[] raw = Encoding.UTF8.GetBytes(sql);
        byte[] terminated = new byte[raw.Length + 1];
        Buffer.BlockCopy(raw, 0, terminated, 0, raw.Length);

        IntPtr errPtr;
        int rc = sqlite3_exec(db, terminated, IntPtr.Zero, IntPtr.Zero, out errPtr);
        if (rc != 0)
        {
            string msg = errPtr != IntPtr.Zero ? (Marshal.PtrToStringAnsi(errPtr) ?? "exec failed") : "exec failed";
            if (errPtr != IntPtr.Zero) sqlite3_free(errPtr);
            throw new InvalidOperationException(string.Format("SQLite exec error ({0}): {1}", rc, msg));
        }
    }

    public static int ScalarInt(IntPtr db, string sql)
    {
        IntPtr stmt;
        int rc = sqlite3_prepare16_v2(db, sql, -1, out stmt, IntPtr.Zero);
        if (rc != 0)
        {
            string msg = Marshal.PtrToStringUni(sqlite3_errmsg16(db)) ?? "prepare failed";
            throw new InvalidOperationException(string.Format("SQLite prepare error ({0}): {1}", rc, msg));
        }

        try
        {
            int step = sqlite3_step(stmt);
            return step == 100 ? sqlite3_column_int(stmt, 0) : 0;
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }
}
"@
}

$sql = Get-Content -Path $sqlPath -Raw -Encoding UTF8
$db = [AtomFinanceWinSqlite]::Open($targetDbPath)

try {
    $hasAccountsTable = [AtomFinanceWinSqlite]::ScalarInt($db, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='accounts';") -gt 0
    $hasTxTable = [AtomFinanceWinSqlite]::ScalarInt($db, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='transactions';") -gt 0

    $existingAccounts = if ($hasAccountsTable) { [AtomFinanceWinSqlite]::ScalarInt($db, "SELECT COUNT(*) FROM accounts;") } else { 0 }
    $existingTx = if ($hasTxTable) { [AtomFinanceWinSqlite]::ScalarInt($db, "SELECT COUNT(*) FROM transactions;") } else { 0 }

    if (($existingAccounts -gt 0 -or $existingTx -gt 0) -and (-not $Force) -and (-not $Reset)) {
        Write-Error "Database '$targetDbPath' already contains $existingAccounts account(s) and $existingTx transaction(s). Pass -Force to merge demo rows, -Reset -Force to replace, or target another file with -DbPath .\demo.db."
        exit 1
    }

    if ($Reset) {
        if ($hasTxTable) { [AtomFinanceWinSqlite]::Exec($db, "DELETE FROM transactions;") }
        if ($hasAccountsTable) { [AtomFinanceWinSqlite]::Exec($db, "DELETE FROM accounts;") }
        $hasCategoriesTable = [AtomFinanceWinSqlite]::ScalarInt($db, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='categories';") -gt 0
        if ($hasCategoriesTable) { [AtomFinanceWinSqlite]::Exec($db, "DELETE FROM categories;") }
    }

    [AtomFinanceWinSqlite]::Exec($db, $sql)

    $accountsCount = [AtomFinanceWinSqlite]::ScalarInt($db, "SELECT COUNT(*) FROM accounts;")
    $categoriesCount = [AtomFinanceWinSqlite]::ScalarInt($db, "SELECT COUNT(*) FROM categories;")
    $transactionsCount = [AtomFinanceWinSqlite]::ScalarInt($db, "SELECT COUNT(*) FROM transactions;")

    Write-Host "Seeded demo database at '$targetDbPath': $accountsCount accounts, $categoriesCount categories, $transactionsCount transactions."
}
finally {
    [AtomFinanceWinSqlite]::Close($db)
}
