using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using AtomFinance.WinUI.Helpers;
using PersonalFinance.Models;
using PersonalFinance.Services;

namespace AtomFinance.WinUI.Services;

public class DialogService : IDialogService
{
    private readonly IFinanceService _financeService;
    private readonly DialogGate _dialogGate = new();

    public DialogService(IFinanceService financeService)
    {
        _financeService = financeService;
    }

    // Every dialog in this class must be shown through here so two never open at once.
    private Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog) =>
        _dialogGate.RunAsync(() => dialog.ShowAsync().AsTask());

    private XamlRoot? CurrentXamlRoot => App.MainWindowInstance?.Content?.XamlRoot;
    private ElementTheme DialogTheme => App.ThemeService?.CurrentTheme ?? ElementTheme.Default;
    private nint WindowHandle => App.MainWindowInstance != null
        ? WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindowInstance)
        : nint.Zero;

    public async Task ShowMessageAsync(string title, string message)
    {
        if (CurrentXamlRoot == null) return;

        var dlg = new ContentDialog
        {
            XamlRoot = CurrentXamlRoot,
            RequestedTheme = DialogTheme,
            Title = title,
            Content = message,
            CloseButtonText = "Đóng"
        };
        await ShowDialogAsync(dlg);
    }

    public async Task<bool> ShowConfirmAsync(string title, string message, string confirmText = "Đồng ý", string cancelText = "Hủy")
    {
        if (CurrentXamlRoot == null) return false;

        var dlg = new ContentDialog
        {
            XamlRoot = CurrentXamlRoot,
            RequestedTheme = DialogTheme,
            Title = title,
            Content = message,
            PrimaryButtonText = confirmText,
            CloseButtonText = cancelText,
            DefaultButton = ContentDialogButton.Primary
        };
        var res = await ShowDialogAsync(dlg);
        return res == ContentDialogResult.Primary;
    }

    public Task<Transaction?> ShowAddTransactionDialogAsync() =>
        ShowTransactionDialogInternalAsync(null);

    public Task<Transaction?> ShowEditTransactionDialogAsync(Transaction existing) =>
        ShowTransactionDialogInternalAsync(existing);

    private async Task<Transaction?> ShowTransactionDialogInternalAsync(Transaction? existing)
    {
        if (CurrentXamlRoot == null) return null;

        var accounts = _financeService.GetAllAccounts();
        var expenseCategories = _financeService.GetAllCategories(TransactionType.Expense);
        var incomeCategories = _financeService.GetAllCategories(TransactionType.Income);

        if (accounts.Count == 0)
        {
            await ShowMessageAsync("Chưa có tài khoản", "Vui lòng tạo ít nhất một tài khoản / thẻ trước khi ghi nhận giao dịch.");
            return null;
        }

        bool isEdit = existing != null;
        var stack = new StackPanel { Spacing = 12, Width = 360 };

        int initialTypeIndex = existing?.Type switch
        {
            TransactionType.Income => 1,
            TransactionType.Transfer => 2,
            _ => 0
        };

        var typeCombo = new ComboBox
        {
            Header = "Loại giao dịch",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectedIndex = initialTypeIndex
        };
        typeCombo.Items.Add("Chi tiêu (Expense)");
        typeCombo.Items.Add("Thu nhập (Income)");
        typeCombo.Items.Add("Chuyển khoản (Transfer)");

        var datePicker = new CalendarDatePicker
        {
            Header = "Ngày giao dịch",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Date = existing != null ? new DateTimeOffset(existing.TransactionDate) : DateTimeOffset.Now
        };

        var amountBox = new TextBox
        {
            Header = "Số tiền (VND)",
            PlaceholderText = "Ví dụ: 50,000",
            Text = existing != null ? existing.Amount.ToString("N0") : string.Empty
        };

        var catCombo = new ComboBox { Header = "Danh mục", HorizontalAlignment = HorizontalAlignment.Stretch };
        void UpdateCategories(string? preferredCategoryId = null)
        {
            catCombo.Items.Clear();
            var list = typeCombo.SelectedIndex == 1 ? incomeCategories : expenseCategories;
            int selectedIdx = 0;
            for (int i = 0; i < list.Count; i++)
            {
                catCombo.Items.Add(list[i].Name);
                if (preferredCategoryId != null && list[i].Id == preferredCategoryId)
                {
                    selectedIdx = i;
                }
            }
            if (catCombo.Items.Count > 0) catCombo.SelectedIndex = selectedIdx;
            catCombo.Visibility = typeCombo.SelectedIndex == 2 ? Visibility.Collapsed : Visibility.Visible;
        }
        UpdateCategories(existing?.CategoryId);

        var accCombo = new ComboBox { Header = "Tài khoản nguồn", HorizontalAlignment = HorizontalAlignment.Stretch };
        int srcIndex = 0;
        for (int i = 0; i < accounts.Count; i++)
        {
            accCombo.Items.Add(accounts[i].Name);
            if (existing?.SourceAccountId == accounts[i].Id) srcIndex = i;
        }
        if (accCombo.Items.Count > 0) accCombo.SelectedIndex = srcIndex;

        var destAccCombo = new ComboBox
        {
            Header = "Tài khoản đích",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Visibility = initialTypeIndex == 2 ? Visibility.Visible : Visibility.Collapsed
        };
        int destIndex = accounts.Count > 1 ? 1 : 0;
        for (int i = 0; i < accounts.Count; i++)
        {
            destAccCombo.Items.Add(accounts[i].Name);
            if (existing?.DestinationAccountId == accounts[i].Id) destIndex = i;
        }
        if (destAccCombo.Items.Count > 0) destAccCombo.SelectedIndex = destIndex;

        var noteBox = new TextBox
        {
            Header = "Ghi chú",
            PlaceholderText = "Ăn uống, lương, tiền điện...",
            Text = existing?.Note ?? string.Empty
        };

        var errorText = new TextBlock
        {
            Foreground = Formatters.RedBrush,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed
        };

        stack.Children.Add(typeCombo);
        stack.Children.Add(datePicker);
        stack.Children.Add(amountBox);
        stack.Children.Add(catCombo);
        stack.Children.Add(accCombo);
        stack.Children.Add(destAccCombo);
        stack.Children.Add(noteBox);
        stack.Children.Add(errorText);

        var dialog = new ContentDialog
        {
            XamlRoot = CurrentXamlRoot,
            RequestedTheme = DialogTheme,
            Title = isEdit ? "Sửa giao dịch" : "Thêm giao dịch mới",
            PrimaryButtonText = isEdit ? "Cập nhật" : "Lưu giao dịch",
            CloseButtonText = "Hủy",
            DefaultButton = ContentDialogButton.Primary,
            Content = stack
        };

        void UpdateTransferAvailability()
        {
            bool transferBlocked = typeCombo.SelectedIndex == 2 && accounts.Count < 2;
            dialog.IsPrimaryButtonEnabled = !transferBlocked;
            if (transferBlocked)
            {
                errorText.Text = "Cần ít nhất 2 tài khoản khác nhau để thực hiện chuyển khoản.";
                errorText.Visibility = Visibility.Visible;
            }
            else
            {
                errorText.Visibility = Visibility.Collapsed;
            }
        }

        typeCombo.SelectionChanged += (s, e) =>
        {
            UpdateCategories();
            destAccCombo.Visibility = typeCombo.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
            UpdateTransferAvailability();
        };
        UpdateTransferAvailability();

        Transaction? savedResult = null;

        dialog.PrimaryButtonClick += (_, args) =>
        {
            void Fail(string message)
            {
                errorText.Text = message;
                errorText.Visibility = Visibility.Visible;
                args.Cancel = true;
            }

            errorText.Visibility = Visibility.Collapsed;

            if (!Formatters.TryParseCurrency(amountBox.Text, out decimal amount) || amount <= 0)
            {
                Fail("Số tiền giao dịch không hợp lệ (phải lớn hơn 0).");
                return;
            }

            if (accCombo.SelectedIndex < 0 || accCombo.SelectedIndex >= accounts.Count)
            {
                Fail("Vui lòng chọn tài khoản nguồn.");
                return;
            }

            var selSourceAcc = accounts[accCombo.SelectedIndex];
            DateTime selectedDate = datePicker.Date?.DateTime ?? DateTime.Now;
            if (existing != null && selectedDate.Date == existing.TransactionDate.Date)
            {
                selectedDate = existing.TransactionDate;
            }
            else if (selectedDate.TimeOfDay == TimeSpan.Zero && selectedDate.Date == DateTime.Today)
            {
                selectedDate = DateTime.Now;
            }

            try
            {
                if (typeCombo.SelectedIndex == 2) // Transfer
                {
                    if (accounts.Count < 2)
                    {
                        Fail("Cần ít nhất 2 tài khoản khác nhau để thực hiện chuyển khoản.");
                        return;
                    }

                    if (destAccCombo.SelectedIndex < 0 || destAccCombo.SelectedIndex >= accounts.Count)
                    {
                        Fail("Vui lòng chọn tài khoản đích.");
                        return;
                    }

                    var selDestAcc = accounts[destAccCombo.SelectedIndex];
                    if (selSourceAcc.Id == selDestAcc.Id)
                    {
                        Fail("Tài khoản nguồn và tài khoản đích phải khác nhau.");
                        return;
                    }

                    if (isEdit && existing != null)
                    {
                        var updated = new Transaction
                        {
                            Id = existing.Id,
                            CreatedAt = existing.CreatedAt,
                            TransactionDate = selectedDate,
                            Amount = amount,
                            Type = TransactionType.Transfer,
                            CategoryId = null,
                            SourceAccountId = selSourceAcc.Id,
                            DestinationAccountId = selDestAcc.Id,
                            Note = string.IsNullOrWhiteSpace(noteBox.Text) ? "Chuyển tiền giữa các ví" : noteBox.Text.Trim()
                        };
                        _financeService.UpdateTransaction(updated);
                        savedResult = updated;
                        return;
                    }

                    _financeService.TransferFunds(selSourceAcc.Id, selDestAcc.Id, amount, selectedDate, noteBox.Text.Trim());
                    savedResult = null;
                    return;
                }

                var txType = typeCombo.SelectedIndex == 1 ? TransactionType.Income : TransactionType.Expense;
                var catList = txType == TransactionType.Income ? incomeCategories : expenseCategories;
                var selCategory = catCombo.SelectedIndex >= 0 && catCombo.SelectedIndex < catList.Count
                    ? catList[catCombo.SelectedIndex]
                    : null;

                if (isEdit && existing != null)
                {
                    var updated = new Transaction
                    {
                        Id = existing.Id,
                        CreatedAt = existing.CreatedAt,
                        TransactionDate = selectedDate,
                        Amount = amount,
                        Type = txType,
                        CategoryId = selCategory?.Id,
                        SourceAccountId = selSourceAcc.Id,
                        DestinationAccountId = null,
                        Note = noteBox.Text.Trim()
                    };
                    _financeService.UpdateTransaction(updated);
                    savedResult = updated;
                    return;
                }

                var tx = new Transaction
                {
                    TransactionDate = selectedDate,
                    Amount = amount,
                    Type = txType,
                    CategoryId = selCategory?.Id,
                    SourceAccountId = selSourceAcc.Id,
                    Note = noteBox.Text.Trim()
                };

                _financeService.AddTransaction(tx);
                savedResult = tx;
            }
            catch (Exception ex)
            {
                Fail(ex.Message);
            }
        };

        var result = await ShowDialogAsync(dialog);
        return result == ContentDialogResult.Primary ? savedResult : null;
    }

    public Task<Account?> ShowAddAccountDialogAsync() =>
        ShowAccountDialogInternalAsync(null);

    public Task<Account?> ShowEditAccountDialogAsync(Account existing) =>
        ShowAccountDialogInternalAsync(existing);

    private async Task<Account?> ShowAccountDialogInternalAsync(Account? existing)
    {
        if (CurrentXamlRoot == null) return null;

        bool isEdit = existing != null;
        var stack = new StackPanel { Spacing = 12, Width = 340 };
        var nameBox = new TextBox
        {
            Header = "Tên tài khoản / Ví / Thẻ",
            PlaceholderText = "Ví dụ: MB Bank, Tiền mặt",
            Text = existing?.Name ?? string.Empty
        };

        var typeCombo = new ComboBox
        {
            Header = "Loại tài khoản",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectedIndex = existing != null ? Math.Clamp((int)existing.Type, 0, 4) : 0
        };
        typeCombo.Items.Add("Tiền mặt (Cash)");
        typeCombo.Items.Add("Ngân hàng (Bank)");
        typeCombo.Items.Add("Thẻ tín dụng (Credit Card)");
        typeCombo.Items.Add("Ví điện tử (E-Wallet)");
        typeCombo.Items.Add("Sổ tiết kiệm (Savings)");

        var balanceBox = new TextBox
        {
            Header = "Số dư ban đầu (VND)",
            PlaceholderText = "0",
            Text = existing != null ? existing.InitialBalance.ToString("N0") : string.Empty
        };
        var descBox = new TextBox
        {
            Header = "Ghi chú",
            PlaceholderText = "Tài khoản chi tiêu chính",
            Text = existing?.Description ?? string.Empty
        };

        var errorText = new TextBlock
        {
            Foreground = Formatters.RedBrush,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed
        };

        stack.Children.Add(nameBox);
        stack.Children.Add(typeCombo);
        stack.Children.Add(balanceBox);
        stack.Children.Add(descBox);
        stack.Children.Add(errorText);

        var dlg = new ContentDialog
        {
            XamlRoot = CurrentXamlRoot,
            RequestedTheme = DialogTheme,
            Title = isEdit ? "Sửa tài khoản / ví" : "Thêm ví / thẻ mới",
            PrimaryButtonText = isEdit ? "Cập nhật" : "Tạo tài khoản",
            CloseButtonText = "Hủy",
            DefaultButton = ContentDialogButton.Primary,
            Content = stack
        };

        Account? savedAccount = null;

        dlg.PrimaryButtonClick += (_, args) =>
        {
            void Fail(string message)
            {
                errorText.Text = message;
                errorText.Visibility = Visibility.Visible;
                args.Cancel = true;
            }

            errorText.Visibility = Visibility.Collapsed;

            if (string.IsNullOrWhiteSpace(nameBox.Text))
            {
                Fail("Tên tài khoản không được để trống.");
                return;
            }

            decimal initialBal = 0m;
            if (!string.IsNullOrWhiteSpace(balanceBox.Text) && !Formatters.TryParseCurrency(balanceBox.Text, out initialBal))
            {
                Fail("Số dư ban đầu không hợp lệ.");
                return;
            }

            try
            {
                if (isEdit && existing != null)
                {
                    var updated = new Account
                    {
                        Id = existing.Id,
                        Name = nameBox.Text.Trim(),
                        Type = (AccountType)typeCombo.SelectedIndex,
                        InitialBalance = initialBal,
                        CurrentBalance = existing.CurrentBalance,
                        Currency = existing.Currency,
                        Description = descBox.Text.Trim(),
                        CreatedAt = existing.CreatedAt,
                        IsActive = existing.IsActive
                    };
                    _financeService.UpdateAccount(updated);
                    savedAccount = updated;
                    return;
                }

                var newAcc = new Account
                {
                    Name = nameBox.Text.Trim(),
                    Type = (AccountType)typeCombo.SelectedIndex,
                    InitialBalance = initialBal,
                    CurrentBalance = initialBal,
                    Description = descBox.Text.Trim()
                };

                _financeService.CreateAccount(newAcc);
                savedAccount = newAcc;
            }
            catch (Exception ex)
            {
                Fail(ex.Message);
            }
        };

        var result = await ShowDialogAsync(dlg);
        return result == ContentDialogResult.Primary ? savedAccount : null;
    }

    public async Task ShowManageCategoriesDialogAsync()
    {
        if (CurrentXamlRoot == null) return;

        var rootStack = new StackPanel { Spacing = 12, Width = 420 };

        var nameBox = new TextBox
        {
            PlaceholderText = "Tên danh mục mới...",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        var typeCombo = new ComboBox { SelectedIndex = 0, Width = 120 };
        typeCombo.Items.Add("Chi tiêu");
        typeCombo.Items.Add("Thu nhập");

        var addBtn = new Button { Content = "Thêm" };

        var addGrid = new Grid { ColumnSpacing = 8 };
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(nameBox, 0);
        Grid.SetColumn(typeCombo, 1);
        Grid.SetColumn(addBtn, 2);
        addGrid.Children.Add(nameBox);
        addGrid.Children.Add(typeCombo);
        addGrid.Children.Add(addBtn);

        var errorText = new TextBlock
        {
            Foreground = Formatters.RedBrush,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed
        };

        var listStack = new StackPanel { Spacing = 6 };
        var scrollViewer = new ScrollViewer
        {
            MaxHeight = 280,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = listStack
        };

        void RebuildCategoryList()
        {
            listStack.Children.Clear();
            var categories = _financeService.GetAllCategories();
            foreach (var cat in categories)
            {
                var rowGrid = new Grid { ColumnSpacing = 8 };
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var titleBlock = new TextBlock
                {
                    Text = cat.Name,
                    FontSize = 13,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };

                bool isIncome = cat.Type == TransactionType.Income;
                var badge = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 2, 8, 2),
                    Background = isIncome ? Formatters.MintBgBrush : Formatters.RedBgBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = isIncome ? "Thu nhập" : "Chi tiêu",
                        FontSize = 11,
                        Foreground = isIncome ? Formatters.MintBrush : Formatters.RedBrush
                    }
                };

                var delBtn = new Button
                {
                    Content = new FontIcon { Glyph = "\uE74D", FontSize = 12 },
                    Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(6)
                };
                ToolTipService.SetToolTip(delBtn, "Xóa danh mục");

                string catId = cat.Id;
                delBtn.Click += (_, _) =>
                {
                    errorText.Visibility = Visibility.Collapsed;
                    if (_financeService.DeleteCategory(catId, out string err))
                    {
                        RebuildCategoryList();
                    }
                    else
                    {
                        errorText.Text = err;
                        errorText.Visibility = Visibility.Visible;
                    }
                };

                Grid.SetColumn(titleBlock, 0);
                Grid.SetColumn(badge, 1);
                Grid.SetColumn(delBtn, 2);
                rowGrid.Children.Add(titleBlock);
                rowGrid.Children.Add(badge);
                rowGrid.Children.Add(delBtn);

                var rowBorder = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 6, 6, 6),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(40, 140, 140, 160)),
                    Child = rowGrid
                };

                listStack.Children.Add(rowBorder);
            }
        }

        addBtn.Click += (_, _) =>
        {
            errorText.Visibility = Visibility.Collapsed;
            string name = nameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                errorText.Text = "Tên danh mục không được để trống.";
                errorText.Visibility = Visibility.Visible;
                return;
            }

            try
            {
                var newCat = new Category
                {
                    Name = name,
                    Type = typeCombo.SelectedIndex == 1 ? TransactionType.Income : TransactionType.Expense
                };
                _financeService.CreateCategory(newCat);
                nameBox.Text = string.Empty;
                RebuildCategoryList();
            }
            catch (Exception ex)
            {
                errorText.Text = ex.Message;
                errorText.Visibility = Visibility.Visible;
            }
        };

        RebuildCategoryList();

        rootStack.Children.Add(addGrid);
        rootStack.Children.Add(errorText);
        rootStack.Children.Add(scrollViewer);

        var dlg = new ContentDialog
        {
            XamlRoot = CurrentXamlRoot,
            RequestedTheme = DialogTheme,
            Title = "Quản lý danh mục Thu / Chi",
            CloseButtonText = "Đóng",
            Content = rootStack
        };

        await ShowDialogAsync(dlg);
    }

    public async Task ShowMonthlyBudgetDialogAsync()
    {
        if (CurrentXamlRoot == null) return;

        decimal currentBudget = _financeService.GetMonthlyBudget();

        var stack = new StackPanel { Spacing = 12, Width = 340 };
        stack.Children.Add(new TextBlock
        {
            Text = "Dùng để theo dõi tiến độ chi tiêu tháng và cảnh báo ngân sách trên trang Tổng quan.",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.75
        });

        var budgetBox = new TextBox
        {
            Header = "Hạn mức chi tiêu tháng (VND)",
            PlaceholderText = "Ví dụ: 15,000,000",
            Text = currentBudget.ToString("N0", CultureInfo.InvariantCulture)
        };

        var errorText = new TextBlock
        {
            Foreground = Formatters.RedBrush,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed
        };

        stack.Children.Add(budgetBox);
        stack.Children.Add(errorText);

        var dlg = new ContentDialog
        {
            XamlRoot = CurrentXamlRoot,
            RequestedTheme = DialogTheme,
            Title = "Thiết lập hạn mức chi tiêu tháng",
            PrimaryButtonText = "Lưu hạn mức",
            CloseButtonText = "Hủy",
            DefaultButton = ContentDialogButton.Primary,
            Content = stack
        };

        decimal savedAmount = 0m;
        dlg.PrimaryButtonClick += (_, args) =>
        {
            errorText.Visibility = Visibility.Collapsed;

            if (!Formatters.TryParseCurrency(budgetBox.Text, out decimal amount) || amount <= 0)
            {
                errorText.Text = "Hạn mức chi tiêu tháng phải là số dương lớn hơn 0.";
                errorText.Visibility = Visibility.Visible;
                args.Cancel = true;
                return;
            }

            try
            {
                _financeService.SetMonthlyBudget(amount);
                savedAmount = amount;
            }
            catch (Exception ex)
            {
                errorText.Text = ex.Message;
                errorText.Visibility = Visibility.Visible;
                args.Cancel = true;
            }
        };

        var result = await ShowDialogAsync(dlg);
        if (result != ContentDialogResult.Primary || savedAmount <= 0m) return;

        await ShowMessageAsync("Đã lưu hạn mức", $"Hạn mức chi tiêu tháng mới là {Formatters.Currency(savedAmount)}.");
    }

    public Task<Bill?> ShowAddBillDialogAsync() =>
        ShowBillDialogInternalAsync(null);

    public Task<Bill?> ShowEditBillDialogAsync(Bill existing) =>
        ShowBillDialogInternalAsync(existing);

    private async Task<Bill?> ShowBillDialogInternalAsync(Bill? existing)
    {
        if (CurrentXamlRoot == null) return null;

        bool isEdit = existing != null;
        var expenseCategories = _financeService.GetAllCategories(TransactionType.Expense);
        var accounts = _financeService.GetAllAccounts();

        var stack = new StackPanel { Spacing = 12, Width = 380 };

        var nameBox = new TextBox
        {
            Header = "Tên khoản cần trả",
            PlaceholderText = "Ví dụ: Tiền điện, Internet, Tiền nhà",
            Text = existing?.Name ?? string.Empty
        };

        var amountBox = new TextBox
        {
            Header = "Số tiền dự kiến (VND)",
            PlaceholderText = "Để trống nếu thay đổi mỗi kỳ",
            Text = existing != null && existing.Amount > 0m ? existing.Amount.ToString("N0", CultureInfo.InvariantCulture) : string.Empty
        };

        var dueDatePicker = new CalendarDatePicker
        {
            Header = "Ngày hạn trả",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Date = existing != null ? new DateTimeOffset(existing.DueDate) : new DateTimeOffset(DateTime.Today)
        };

        var recurrenceCombo = new ComboBox
        {
            Header = "Lặp lại",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectedIndex = existing != null ? Math.Clamp((int)existing.Recurrence, 0, 2) : 1
        };
        recurrenceCombo.Items.Add("Một lần");
        recurrenceCombo.Items.Add("Hằng tháng");
        recurrenceCombo.Items.Add("Hằng năm");

        var remindBox = new NumberBox
        {
            Header = "Nhắc trước (ngày)",
            Minimum = 0,
            Maximum = Bill.MaxRemindDaysBefore,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            Value = existing?.RemindDaysBefore ?? Bill.DefaultRemindDaysBefore
        };

        var catCombo = new ComboBox { Header = "Danh mục chi (tùy chọn)", HorizontalAlignment = HorizontalAlignment.Stretch };
        catCombo.Items.Add("Không chọn");
        int catIdx = 0;
        for (int i = 0; i < expenseCategories.Count; i++)
        {
            catCombo.Items.Add(expenseCategories[i].Name);
            if (existing?.CategoryId == expenseCategories[i].Id)
            {
                catIdx = i + 1;
            }
        }
        catCombo.SelectedIndex = catIdx;

        var accCombo = new ComboBox { Header = "Tài khoản trả mặc định (tùy chọn)", HorizontalAlignment = HorizontalAlignment.Stretch };
        accCombo.Items.Add("Không chọn");
        int accIdx = 0;
        for (int i = 0; i < accounts.Count; i++)
        {
            accCombo.Items.Add(accounts[i].Name);
            if (existing?.AccountId == accounts[i].Id)
            {
                accIdx = i + 1;
            }
        }
        accCombo.SelectedIndex = accIdx;

        var noteBox = new TextBox
        {
            Header = "Ghi chú",
            PlaceholderText = "Mã khách hàng, thông tin thêm...",
            Text = existing?.Note ?? string.Empty
        };

        var errorText = new TextBlock
        {
            Foreground = Formatters.RedBrush,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed
        };

        stack.Children.Add(nameBox);
        stack.Children.Add(amountBox);
        stack.Children.Add(dueDatePicker);
        stack.Children.Add(recurrenceCombo);
        stack.Children.Add(remindBox);
        stack.Children.Add(catCombo);
        stack.Children.Add(accCombo);
        stack.Children.Add(noteBox);
        stack.Children.Add(errorText);

        var scroll = new ScrollViewer
        {
            MaxHeight = 460,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = stack
        };

        var dlg = new ContentDialog
        {
            XamlRoot = CurrentXamlRoot,
            RequestedTheme = DialogTheme,
            Title = isEdit ? "Sửa khoản cần trả" : "Thêm khoản cần trả",
            PrimaryButtonText = isEdit ? "Cập nhật" : "Lưu khoản",
            CloseButtonText = "Hủy",
            DefaultButton = ContentDialogButton.Primary,
            Content = scroll
        };

        Bill? savedBill = null;
        dlg.PrimaryButtonClick += (_, args) =>
        {
            void Fail(string message)
            {
                errorText.Text = message;
                errorText.Visibility = Visibility.Visible;
                args.Cancel = true;
            }

            errorText.Visibility = Visibility.Collapsed;

            if (string.IsNullOrWhiteSpace(nameBox.Text))
            {
                Fail("Tên khoản cần trả không được để trống.");
                return;
            }

            decimal amount = 0m;
            if (!string.IsNullOrWhiteSpace(amountBox.Text) &&
                (!Formatters.TryParseCurrency(amountBox.Text, out amount) || amount < 0m))
            {
                Fail("Số tiền không hợp lệ (để trống nếu thay đổi mỗi kỳ).");
                return;
            }

            if (!dueDatePicker.Date.HasValue)
            {
                Fail("Vui lòng chọn ngày hạn trả.");
                return;
            }

            if (double.IsNaN(remindBox.Value) || remindBox.Value < 0 || remindBox.Value > Bill.MaxRemindDaysBefore)
            {
                Fail($"Số ngày nhắc trước phải từ 0 đến {Bill.MaxRemindDaysBefore}.");
                return;
            }

            DateTime selectedDueDate = dueDatePicker.Date.Value.Date;
            int remindDays = (int)Math.Round(remindBox.Value);
            var recurrence = (BillRecurrence)Math.Clamp(recurrenceCombo.SelectedIndex, 0, 2);
            string? selectedCategoryId = catCombo.SelectedIndex > 0 && catCombo.SelectedIndex - 1 < expenseCategories.Count
                ? expenseCategories[catCombo.SelectedIndex - 1].Id
                : null;
            string? selectedAccountId = accCombo.SelectedIndex > 0 && accCombo.SelectedIndex - 1 < accounts.Count
                ? accounts[accCombo.SelectedIndex - 1].Id
                : null;

            try
            {
                if (isEdit && existing != null)
                {
                    int anchorDay = selectedDueDate != existing.DueDate.Date
                        ? selectedDueDate.Day
                        : existing.AnchorDay;

                    var updated = new Bill
                    {
                        Id = existing.Id,
                        Name = nameBox.Text.Trim(),
                        Amount = amount,
                        DueDate = selectedDueDate,
                        AnchorDay = anchorDay,
                        Recurrence = recurrence,
                        RemindDaysBefore = remindDays,
                        CategoryId = selectedCategoryId,
                        AccountId = selectedAccountId,
                        Note = noteBox.Text.Trim(),
                        IsPaid = recurrence != BillRecurrence.None ? false : existing.IsPaid,
                        LastPaidDate = existing.LastPaidDate,
                        CreatedAt = existing.CreatedAt
                    };
                    _financeService.UpdateBill(updated);
                    savedBill = updated;
                }
                else
                {
                    var newBill = new Bill
                    {
                        Name = nameBox.Text.Trim(),
                        Amount = amount,
                        DueDate = selectedDueDate,
                        AnchorDay = selectedDueDate.Day,
                        Recurrence = recurrence,
                        RemindDaysBefore = remindDays,
                        CategoryId = selectedCategoryId,
                        AccountId = selectedAccountId,
                        Note = noteBox.Text.Trim()
                    };
                    _financeService.CreateBill(newBill);
                    savedBill = newBill;
                }
            }
            catch (Exception ex)
            {
                Fail(ex.Message);
            }
        };

        var result = await ShowDialogAsync(dlg);
        if (result != ContentDialogResult.Primary || savedBill == null)
            return null;

        App.BillNotificationService?.CheckAndShowDueNotifications();
        return savedBill;
    }

    public async Task<Bill?> ShowPayBillDialogAsync(Bill bill)
    {
        if (CurrentXamlRoot == null) return null;

        var accounts = _financeService.GetAllAccounts();
        var stack = new StackPanel { Spacing = 12, Width = 360 };

        stack.Children.Add(new TextBlock
        {
            Text = $"{bill.Name} · hạn trả {BillSchedule.FormatDate(bill.DueDate)}",
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });

        var amountBox = new TextBox
        {
            Header = "Số tiền thanh toán (VND)",
            PlaceholderText = "Ví dụ: 1,200,000",
            Text = bill.Amount > 0m ? bill.Amount.ToString("N0", CultureInfo.InvariantCulture) : string.Empty
        };

        var paidDatePicker = new CalendarDatePicker
        {
            Header = "Ngày thanh toán",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Date = new DateTimeOffset(DateTime.Today)
        };

        var accCombo = new ComboBox
        {
            Header = "Tài khoản thanh toán",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        int selectedAccIdx = 0;
        for (int i = 0; i < accounts.Count; i++)
        {
            accCombo.Items.Add(accounts[i].Name);
            if (bill.AccountId == accounts[i].Id)
            {
                selectedAccIdx = i;
            }
        }
        if (accCombo.Items.Count > 0)
        {
            accCombo.SelectedIndex = selectedAccIdx;
        }

        var recordTxCheck = new CheckBox
        {
            Content = "Ghi vào sổ giao dịch",
            IsChecked = true
        };

        var errorText = new TextBlock
        {
            Foreground = Formatters.RedBrush,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed
        };

        void SyncAccountAvailability()
        {
            bool recordTx = recordTxCheck.IsChecked == true;
            accCombo.IsEnabled = recordTx && accounts.Count > 0;
            amountBox.IsEnabled = recordTx;
            if (recordTx && accounts.Count == 0)
            {
                errorText.Text = "Chưa có tài khoản để ghi chi tiêu. Bỏ chọn 'Ghi vào sổ giao dịch' hoặc tạo ví trước.";
                errorText.Visibility = Visibility.Visible;
            }
            else
            {
                errorText.Visibility = Visibility.Collapsed;
            }
        }

        recordTxCheck.Checked += (_, _) => SyncAccountAvailability();
        recordTxCheck.Unchecked += (_, _) => SyncAccountAvailability();
        SyncAccountAvailability();

        stack.Children.Add(amountBox);
        stack.Children.Add(paidDatePicker);
        stack.Children.Add(accCombo);
        stack.Children.Add(recordTxCheck);

        if (bill.Recurrence != BillRecurrence.None)
        {
            DateTime nextDate = BillSchedule.NextDueDate(bill.DueDate, bill.Recurrence, bill.AnchorDay);
            stack.Children.Add(new TextBlock
            {
                Text = $"Kỳ tiếp theo: {BillSchedule.FormatDate(nextDate)}",
                FontSize = 12,
                Opacity = 0.8,
                TextWrapping = TextWrapping.Wrap
            });
        }

        stack.Children.Add(errorText);

        var dlg = new ContentDialog
        {
            XamlRoot = CurrentXamlRoot,
            RequestedTheme = DialogTheme,
            Title = "Xác nhận đã trả",
            PrimaryButtonText = "Đã trả",
            CloseButtonText = "Hủy",
            DefaultButton = ContentDialogButton.Primary,
            Content = stack
        };

        Bill? updatedBill = null;
        dlg.PrimaryButtonClick += (_, args) =>
        {
            void Fail(string message)
            {
                errorText.Text = message;
                errorText.Visibility = Visibility.Visible;
                args.Cancel = true;
            }

            errorText.Visibility = Visibility.Collapsed;

            bool recordTx = recordTxCheck.IsChecked == true;
            decimal amount = 0m;
            string? accountId = null;

            if (recordTx)
            {
                if (!Formatters.TryParseCurrency(amountBox.Text, out amount) || amount <= 0m)
                {
                    Fail("Vui lòng nhập số tiền thanh toán hợp lệ (lớn hơn 0).");
                    return;
                }

                if (accounts.Count == 0 || accCombo.SelectedIndex < 0 || accCombo.SelectedIndex >= accounts.Count)
                {
                    Fail("Vui lòng chọn tài khoản thanh toán.");
                    return;
                }

                accountId = accounts[accCombo.SelectedIndex].Id;
            }

            DateTime paidDate = paidDatePicker.Date?.DateTime ?? DateTime.Today;

            try
            {
                updatedBill = _financeService.PayBill(bill.Id, paidDate, amount, accountId, recordTx);
            }
            catch (Exception ex)
            {
                Fail(ex.Message);
            }
        };

        var result = await ShowDialogAsync(dlg);
        if (result != ContentDialogResult.Primary || updatedBill == null)
            return null;

        return updatedBill;
    }

    public async Task<string?> PickSaveDatabaseFileAsync()
    {
        try
        {
            var savePicker = new Windows.Storage.Pickers.FileSavePicker();
            savePicker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
            savePicker.FileTypeChoices.Add("SQLite Database", new List<string>() { ".db" });
            savePicker.SuggestedFileName = $"PersonalFinance_Backup_{DateTime.Now:yyyyMMdd_HHmmss}";

            WinRT.Interop.InitializeWithWindow.Initialize(savePicker, WindowHandle);
            var file = await savePicker.PickSaveFileAsync();
            return file?.Path;
        }
        catch
        {
            return null;
        }
    }

    public async Task<string?> PickOpenDatabaseFileAsync()
    {
        try
        {
            var openPicker = new Windows.Storage.Pickers.FileOpenPicker();
            openPicker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
            openPicker.FileTypeFilter.Add(".db");

            WinRT.Interop.InitializeWithWindow.Initialize(openPicker, WindowHandle);
            var file = await openPicker.PickSingleFileAsync();
            return file?.Path;
        }
        catch
        {
            return null;
        }
    }
}
