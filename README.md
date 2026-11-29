# Atom Finance — Quản Lý Tài Chính Cá Nhân (WinUI 3 & Native SQLite)

Ứng dụng Quản Lý Tài Chính Cá Nhân viết bằng **C# / WinUI 3 (Windows App SDK)** kết hợp kiến trúc **MVVM (`CommunityToolkit.Mvvm`)** và cơ sở dữ liệu **SQLite native (`winsqlite3.dll`)** không cần cài đặt phụ thuộc bên ngoài.

---

## 1. Điểm Nổi Bật

* **Giao diện WinUI 3 hiện đại (Mica Backdrop):** Hỗ trợ 3 chế độ hiển thị **Theo hệ thống Windows / Sáng (Light) / Tối (Dark)**, chuyển trang tức thì không giật lag và đồng bộ theme trên cả `ContentDialog`.
* **Biểu đồ tương tác 7 ngày & Đồng hồ ngân sách động:** Biểu đồ đường cong Cubic Bézier kết hợp cột chi tiêu 7 ngày gần nhất, hiển thị chi tiết khi rê chuột và đồng hồ bán nguyệt phản ánh tỷ lệ chi tiêu so với hạn mức tháng.
* **Bố cục chia khung linh hoạt (`PaneSplitter`):** Kéo thả để thay đổi kích thước bảng phải, thẻ số dư và khu vực biểu đồ; double-click để đặt lại và tự động lưu cấu hình vào SQLite.
* **Quản lý đầy đủ Thu / Chi / Chuyển khoản / Ví / Danh mục:**
  * Thêm, sửa, xóa giao dịch kèm chọn ngày (`CalendarDatePicker`).
  * Lọc giao dịch theo loại (Tất cả / Chi tiêu / Thu nhập / Chuyển khoản), theo ví, theo danh mục và tìm kiếm theo từ khóa.
  * Thêm, sửa, xóa ví / tài khoản và quản lý danh mục Thu / Chi.
  * Tùy chỉnh hạn mức chi tiêu tháng trực tiếp trên trang Tổng quan.
  * Quản lý **Hạn thanh toán** (một lần / hằng tháng / hằng năm), đánh dấu **Đã trả** kèm ghi nhận chi tiêu tự động, nhắc nhở trong ứng dụng (thẻ Tổng quan, thông báo, huy hiệu thanh bên) và thông báo Windows khi ứng dụng đang chạy.
* **Động cơ SQLite Native (`winsqlite3.dll`):** Sử dụng các câu lệnh chuẩn bị sẵn (prepared statements), tự động tính lại số dư theo trình tự thời gian trong transaction, lưu dữ liệu an toàn tại `%LocalAppData%\AtomFinance\personal_finance.db`.
* **Sao lưu & Phục hồi có kiểm tra toàn vẹn:** Hỗ trợ sao lưu ra tệp `.db` và kiểm tra định dạng SQLite + cấu trúc bảng trước khi phục hồi.

---

## 2. Cấu Trúc Mã Nguồn

```text
PersonalFinance/
├── .github/workflows/release.yml   # GitHub Actions đóng gói & phát hành Velopack khi gắn tag v*
├── App.xaml / App.xaml.cs          # Khởi tạo ứng dụng, services và MainWindow
├── Program.cs                      # Điểm vào tùy biến chạy VelopackApp trước WinUI 3
├── MainWindow.xaml(.cs)            # Shell chính với thanh điều hướng bên trái & Frame
├── scripts/
│   └── pack-velopack.ps1           # Script đóng gói bộ cài đặt Velopack (win-x64) cục bộ
├── Controls/
│   ├── EqualColumnsPanel.cs        # Panel chia cột đều cho biểu đồ 7 ngày
│   ├── PaneSplitter.cs             # Thanh chia khung kéo thả + lưu kích thước
│   └── WrapPanel.cs                # Panel tự động xuống dòng cho danh sách thẻ/ví
├── Data/
│   └── SqliteDatabase.cs           # P/Invoke winsqlite3.dll, CRUD, tính số dư, Backup/Restore
├── Helpers/
│   ├── DashboardLayout.cs          # Tính toán bố cục Wide / Compact cho trang Tổng quan
│   ├── ErrorLog.cs                 # Ghi log lỗi ra %LocalAppData%\AtomFinance\logs\error.log
│   └── Formatters.cs               # Định dạng tiền tệ VND/USD, ngày tương đối, phân tích số tiền
├── Models/
│   ├── Account.cs                  # Thực thể Ví & Tài khoản
│   ├── Bill.cs                     # Thực thể Khoản cần trả & chu kỳ lặp
│   ├── BillReminderPolicy.cs       # Quy tắc lọc nhắc hạn & chống lặp thông báo
│   ├── BillSchedule.cs             # Tính trạng thái hạn trả & kỳ tiếp theo
│   ├── Category.cs                 # Thực thể Danh mục Thu/Chi
│   ├── Transaction.cs              # Thực thể Giao dịch tài chính
│   ├── FinancialSummary.cs         # Tổng hợp tài sản, thu nhập, chi tiêu
│   ├── DisplayModels.cs            # Model hiển thị UI (TransactionItem, AccountItem, BillItem...)
│   └── Enums.cs                    # TransactionType, AccountType
├── Services/
│   ├── BillNotificationService.cs  # Thông báo Windows (AppNotificationManager) cho khoản đến hạn
│   ├── IFinanceService.cs          # Interface nghiệp vụ tài chính
│   ├── FinanceService.cs           # Xử lý nghiệp vụ, lọc, thống kê & sự kiện DataChanged
│   ├── IDialogService.cs           # Interface hộp thoại & FilePicker
│   ├── DialogService.cs            # ContentDialog (Giao dịch, Ví, Danh mục, Hạn thanh toán) & Picker
│   ├── ThemeService.cs             # Quản lý và lưu trữ chế độ giao diện
│   └── UpdateService.cs            # Kiểm tra và áp dụng cập nhật qua GitHub Releases (Velopack)
├── Themes/
│   └── Colors.xaml                 # Bảng màu Dark (Default) & Light
├── ViewModels/
│   ├── ViewModelBase.cs            # Tự động đồng bộ dữ liệu qua DataChanged & DispatcherQueue
│   ├── ShellViewModel.cs           # Điều hướng trang, huy hiệu nhắc hạn & tìm kiếm chuyển tiếp
│   ├── DashboardViewModel.cs       # Số liệu tổng quan, biểu đồ 7 ngày, hạn mức tháng, nhắc hạn & bố cục
│   ├── TransactionsViewModel.cs    # Sổ giao dịch, bộ lọc & CRUD giao dịch
│   ├── AccountsViewModel.cs        # Quản lý ví / thẻ & tổng tài sản
│   ├── BillsViewModel.cs           # Quản lý khoản cần trả & thanh toán nhanh
│   └── SettingsViewModel.cs        # Giao diện, thông báo Windows & sao lưu/phục hồi CSDL
├── Views/
│   ├── DashboardPage.xaml(.cs)     # Trang Tổng quan
│   ├── TransactionsPage.xaml(.cs)  # Trang Sổ giao dịch (ListView ảo hóa)
│   ├── AccountsPage.xaml(.cs)      # Trang Ví & Tài khoản
│   ├── BillsPage.xaml(.cs)         # Trang Hạn thanh toán
│   └── SettingsPage.xaml(.cs)      # Trang Cài đặt & Dữ liệu
└── Tests/
    ├── Directory.Build.props       # Cấu hình dùng chung & liên kết mã nguồn cho kiểm thử
    ├── Shared/
    │   └── TestDatabase.cs         # Tạo và dọn dẹp CSDL tạm cho mỗi test
    ├── PersonalFinance.Data.Tests/ # Kiểm thử xUnit cho lớp dữ liệu SQLite
    └── PersonalFinance.Logic.Tests/# Kiểm thử MSTest cho nghiệp vụ ngân sách & bố cục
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
