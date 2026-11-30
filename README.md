# Atom Finance — Quản Lý Tài Chính Cá Nhân (WinUI 3 & Native SQLite)

Ứng dụng Quản Lý Tài Chính Cá Nhân viết bằng **C# / WinUI 3 (Windows App SDK)** kết hợp kiến trúc **MVVM (`CommunityToolkit.Mvvm`)** và **Microsoft.Data.Sqlite.Core** chạy trên **SQLite tích hợp sẵn của Windows (`winsqlite3.dll`)** không cần cài đặt hay đóng gói thư viện native bên ngoài.

---

## 1. Điểm Nổi Bật

* **Giao diện WinUI 3 hiện đại (Mica Backdrop):** Hỗ trợ 3 chế độ hiển thị **Theo hệ thống Windows / Sáng (Light) / Tối (Dark)**, chuyển trang tức thì không giật lag và đồng bộ theme trên cả `ContentDialog`.
* **Biểu đồ tương tác 7 ngày & Đồng hồ ngân sách động:** Biểu đồ đường cong Cubic Bézier kết hợp cột chi tiêu 7 ngày gần nhất, hiển thị chi tiết khi rê chuột và đồng hồ bán nguyệt phản ánh tỷ lệ chi tiêu so với hạn mức tháng.
* **Bố cục chia khung linh hoạt (`CommunityToolkit.WinUI` `GridSplitter` / `WrapPanel` / `UniformGrid`):** Kéo thả để thay đổi kích thước bảng phải, thẻ số dư và khu vực biểu đồ; double-click để đặt lại và tự động lưu cấu hình vào SQLite.
* **Quản lý đầy đủ Thu / Chi / Chuyển khoản / Ví / Danh mục & Định dạng số Việt Nam:**
  * Thêm, sửa, xóa giao dịch kèm chọn ngày (`CalendarDatePicker`).
  * Lọc giao dịch theo loại (Tất cả / Chi tiêu / Thu nhập / Chuyển khoản), theo ví, theo danh mục và tìm kiếm theo từ khóa có debounce.
  * Thêm, sửa, xóa ví / tài khoản và quản lý danh mục Thu / Chi.
  * Tùy chỉnh hạn mức chi tiêu tháng trực tiếp trên trang Tổng quan; hiển thị đồng nhất định dạng tiền tệ Việt Nam (`15.000.000đ`, `5.02Mđ`, `13.7%`) bất kể Region Windows.
* **Động cơ SQLite (`Microsoft.Data.Sqlite.Core` trên `winsqlite3.dll`):** Sử dụng các câu lệnh tham số hóa, tự động tính lại số dư theo trình tự thời gian trong transaction, lưu dữ liệu an toàn tại `%LocalAppData%\AtomFinance\personal_finance.db` với 0 phụ thuộc native đóng gói kèm.
* **Sao lưu & Phục hồi có kiểm tra toàn vẹn:** Hỗ trợ sao lưu ra tệp `.db` và kiểm tra định dạng SQLite + cấu trúc bảng/cột trước khi phục hồi.
* **Kiến trúc sạch, dễ kiểm thử & đạt chuẩn tương phản WCAG AA:** Tất cả nghiệp vụ, kiểm tra form dialog, hình học biểu đồ và ánh xạ ngữ nghĩa `Tone` nằm trong các lớp C# thuần tách biệt khỏi WinUI; log lỗi tự động xoay vòng khi vượt 1 MB (`error.log.old`).

---

## 2. Cấu Trúc Mã Nguồn

```text
PersonalFinance/
├── .github/workflows/
│   ├── ci.yml                      # GitHub Actions chạy test và build x64 khi push / pull_request
│   └── release.yml                 # GitHub Actions đóng gói & phát hành Velopack khi gắn tag v* (hỗ trợ --pre)
├── App.xaml / App.xaml.cs          # Khởi tạo ứng dụng, AppServices và MainWindow
├── Program.cs                      # Điểm vào tùy biến chạy VelopackApp trước WinUI 3
├── MainWindow.xaml(.cs)            # Shell chính với thanh điều hướng bên trái & Frame
├── scripts/
│   ├── pack-velopack.ps1           # Script đóng gói bộ cài đặt Velopack (win-x64) cục bộ
│   ├── seed-demo.ps1               # Script PowerShell nạp dữ liệu mẫu qua winsqlite3.dll (không đóng gói vào app)
│   └── seed-demo.sql               # SQL tạo dữ liệu ví/giao dịch mẫu phục vụ phát triển & demo
├── Data/
│   └── SqliteDatabase.cs           # Microsoft.Data.Sqlite.Core (winsqlite3.dll), CRUD, transaction, Backup/Restore
├── Helpers/
│   ├── ChartGeometry.cs            # Tính toán điểm spline Bézier & cung tròn đồng hồ (WinUI-free)
│   ├── CurrencyParser.cs           # Phân tích chuỗi tiền tệ VND/USD linh hoạt
│   ├── DashboardBuilders.cs        # Xây dựng số liệu tổng quan, chuỗi 7 ngày & thông báo
│   ├── DashboardLayout.cs          # Tính toán bố cục Wide / Compact cho trang Tổng quan
│   ├── DialogForms.cs              # Xác thực dữ liệu 4 hộp thoại (Transaction/Account/Category/Budget)
│   ├── DialogGate.cs               # Đảm bảo mỗi lần chỉ mở một hộp thoại
│   ├── DisplayHelpers.cs           # Ánh xạ hiển thị giao dịch, ngân sách & loại tài khoản tiếng Việt
│   ├── ErrorLog.cs                 # Ghi log lỗi có giới hạn kích thước & xoay vòng (.old)
│   ├── Formatters.cs               # Định dạng tiền tệ VND/USD độc lập Region, số nhập liệu & phần trăm (WinUI-free)
│   ├── ThemeBrushes.cs             # Tra cứu Brush theo ActualTheme trên toàn bộ MergedDictionaries
│   └── ToneStyle.cs                # Attached properties ánh xạ Tone sang Brush theo theme Live
├── Models/
│   ├── Account.cs                  # Thực thể Ví & Tài khoản
│   ├── Category.cs                 # Thực thể Danh mục Thu/Chi
│   ├── Transaction.cs              # Thực thể Giao dịch tài chính
│   ├── FinancialSummary.cs         # Tổng hợp tài sản, thu nhập, chi tiêu
│   ├── NotificationItem.cs         # Model thông báo trên Dashboard (WinUI-free)
│   ├── Tone.cs                     # Enum ngữ nghĩa màu sắc (Positive, Negative, Info, Warning, Neutral)
│   ├── DisplayModels.cs            # Model hiển thị UI gắn ICommand (TransactionItem, AccountItem...)
│   └── Enums.cs                    # TransactionType, AccountType
├── Services/
│   ├── AppServices.cs              # Composition root (DI) và quản lý vòng đời tài nguyên
│   ├── IFinanceService.cs          # Interface nghiệp vụ tài chính
│   ├── FinanceService.cs           # Xử lý nghiệp vụ, lọc, thống kê & sự kiện DataChanged
│   ├── IDialogService.cs           # Interface hộp thoại & FilePicker
│   ├── DialogService.cs            # Điều phối 4 XAML ContentDialog qua DialogGate & FilePicker
│   ├── ThemeService.cs             # Quản lý và lưu trữ chế độ giao diện
│   └── UpdateService.cs            # Kiểm tra và áp dụng cập nhật qua GitHub Releases (Velopack)
├── Themes/
│   ├── Colors.xaml                 # Bảng màu Dark (Default) & Light đạt chuẩn tương phản >= 4.5:1
│   └── Styles.xaml                 # Style dùng chung cho thẻ, nút hành động và tiêu đề trang
├── ViewModels/
│   ├── ViewModelBase.cs            # Tự động đồng bộ dữ liệu qua DataChanged & DispatcherQueue
│   ├── ShellViewModel.cs           # Điều hướng trang & tìm kiếm chuyển tiếp
│   ├── DashboardViewModel.cs       # Trạng thái trang Tổng quan & lưu cấu hình khung chia
│   ├── TransactionsViewModel.cs    # Sổ giao dịch, bộ lọc & CRUD giao dịch
│   ├── AccountsViewModel.cs        # Quản lý ví / thẻ & tổng tài sản
│   └── SettingsViewModel.cs        # Giao diện, cập nhật & sao lưu/phục hồi CSDL
├── Views/
│   ├── DashboardPage.xaml(.cs)     # Trang Tổng quan (bố cục khung & chia panel)
│   ├── Dashboard/                  # Các UserControl con (BalanceCard, WeeklyActivityChart, BudgetGaugeCard, RecentActivityPanel)
│   ├── Dialogs/                    # Các ContentDialog XAML (Transaction, Account, Categories, MonthlyBudget)
│   ├── TransactionsPage.xaml(.cs)  # Trang Sổ giao dịch (ListView ảo hóa)
│   ├── AccountsPage.xaml(.cs)      # Trang Ví & Tài khoản
│   └── SettingsPage.xaml(.cs)      # Trang Cài đặt & Dữ liệu
└── Tests/
    ├── Directory.Build.props       # Cấu hình dùng chung & liên kết mã nguồn cho kiểm thử
    ├── Shared/
    │   └── TestDatabase.cs         # Tạo và dọn dẹp CSDL tạm cho mỗi test
    ├── PersonalFinance.Data.Tests/ # Kiểm thử xUnit (16 tests) cho lớp dữ liệu SQLite, rollback & script seed
    └── PersonalFinance.Logic.Tests/# Kiểm thử MSTest (69 tests) cho nghiệp vụ, form, hình học, tương phản WCAG & log
```

---

## 3. Yêu Cầu & Cách Chạy Ứng Dụng

* **Hệ điều hành:** Windows 10 (1809+) / Windows 11
* **SDK:** .NET SDK hỗ trợ `net11.0-windows10.0.26100.0` và Windows App SDK

```powershell
# Biên dịch dự án
dotnet build PersonalFinance.csproj

# Chạy ứng dụng
dotnet run --project PersonalFinance.csproj
```

### Dữ liệu khởi tạo & nạp dữ liệu mẫu (Dev / Demo)

Khi cài đặt mới (hoặc chạy lần đầu với CSDL mới), ứng dụng chỉ tạo sẵn 8 danh mục Thu / Chi mặc định (`0đ` số dư, 0 ví, 0 giao dịch) để người dùng cuối bắt đầu sạch sẽ. Script mẫu trong `scripts/` không được đóng gói vào bộ cài đặt Velopack; lập trình viên hoặc sinh viên có thể nạp dữ liệu mẫu khi cần:

```powershell
# Nạp dữ liệu mẫu cho môi trường phát triển / demo (từ chối nếu CSDL đã có ví/giao dịch, thêm -Reset -Force để thay thế)
.\scripts\seed-demo.ps1

# Hoặc nạp vào file DB riêng để kiểm thử
.\scripts\seed-demo.ps1 -DbPath .\demo.db
```

### Chạy kiểm thử

```powershell
# Chạy toàn bộ kiểm thử (xUnit + MSTest)
dotnet test PersonalFinance.slnx
```

### Chạy bằng Visual Studio 2026

1. Mở tệp `PersonalFinance.slnx` bằng **Visual Studio 2026** (yêu cầu workload **.NET desktop development**).
2. Trên thanh công cụ, kiểm tra cấu hình là **Debug | x64** (hoặc `x86` / `ARM64` tùy máy).
3. Đảm bảo profile khởi chạy là **AtomFinance.WinUI (Unpackaged)** (phù hợp với `WindowsPackageType=None`).
4. Nhấn **F5** (hoặc nút **▶ AtomFinance.WinUI (Unpackaged)**) để biên dịch và chạy ứng dụng.

### Đóng gói bộ cài đặt (Velopack) & Phát hành GitHub

```powershell
# Đóng gói bộ cài đặt cục bộ vào thư mục Releases/ (yêu cầu dotnet tool vpk 1.2.161)
.\scripts\pack-velopack.ps1 -Version 2.0.0
```

Để phát hành tự động lên **GitHub Releases** qua `.github/workflows/release.yml`:

```powershell
git tag v2.0.0
git push origin v2.0.0
```
