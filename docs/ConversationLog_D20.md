# LOG HỘI THOẠI — PIPE_HUB (D20)

> Bắt đầu: 2026-10-21
> Tiếp nối ConversationLog_D19.md.
> Mục tiêu D20: sửa lỗi Critical từ Audit trước khi làm tài liệu.

## 1. Tóm tắt D20

| Task | Nội dung | Kết quả |
|------|----------|---------|
| D20.1 | Fix 6 lỗi Critical Security & Logic (8 file) | OK, chưa commit |
| D20.2 | Fix in trang trắng (BeginPrint) + Marketing callback (txn=999999) | OK, chưa commit |
| D20.3 | Fix lệch múi giờ UTC/Local (filter, grid, GroupBy) | OK, chưa commit |
| D20.4 | Fix rò rỉ bộ nhớ (DI scope per form + using Dialog) | OK, chưa commit |
| D20.5 | Build/Test + commit D20 | OK — commit 768cbf5 |

## 2. Ghi chú D20.1 — Fix Critical Security & Logic Bugs

- A. `BLL/Services/GameService.cs`: `GetAllVisibleAsync` + `GetByIdAsync` đảo logic — `if (IsAdmin)` không lọc; `else if (IsPublisher && UserId.HasValue)` lọc `PublisherId == myId || Status == Approved`; `else` (Player/Anonymous) chỉ `Status == Approved`.
- A. `BLL/Services/KeyService.cs` (`GenerateQrCodeAsync`): đầu method `if (!_currentUser.IsAuthenticated) throw new AppException("Bạn chưa đăng nhập.");`; điều kiện Player đổi thành `if (_currentUser.IsPlayer && (key.Order == null || key.Order.UserId != _currentUser.UserId))` → chặn Anonymous lấy QR key chưa mua.
- A. `BLL/Services/SystemConfigService.cs`: inject `CurrentUserContext _currentUser` vào constructor; thêm `EnsureAdmin()` (throw AppException); gọi ở đầu `SetAsync` và `GetAllAsync`, không gọi ở các hàm Get lẻ.
- B. `BLL/Services/WalletService.cs` (`ApproveTopUpAsync`): load request `AsNoTracking()`, dùng `ExecuteUpdateAsync` với `Where(Id == id && Status == Pending)` set `Status = Approved` + `ApprovedAt`; `rows == 0` → `RollbackAsync()` + `Failure("Yêu cầu đã được xử lý hoặc không tồn tại.")`; sau đó mới load Wallet và cộng tiền.
- B. `WalletService.RejectTopUpAsync`: tương tự với `ExecuteUpdateAsync` set `Status = Rejected` + `RejectReason`.
- C. `BLL/Payments/VnPaySandboxClient.cs`: URL dùng `request.OrderCode` cho tham số `txn` thay vì Guid.
- C. `BLL/Services/PaymentService.cs` (`ProcessCallbackAsync`): bỏ hoàn toàn nhánh fallback lấy yêu cầu Pending mới nhất; không có `txn` → `Result.Failure("Thiếu mã giao dịch.")`.
- D. `BLL/Services/OrderService.cs` (`PurchaseAsync`): thêm `int orderId;` trước try; trong try gán `orderId = order.Id`; query `freshOrder` chuyển ra ngoài try-catch → lỗi sau `CommitAsync()` không gọi `RollbackAsync()`.
- E. `BLL/Services/GameService.cs` (`UpdateAsync`): sau check quyền, nếu `game.SalePrice.HasValue && price <= game.SalePrice.Value` → `Result<GameDto>.Failure("Giá gốc mới phải lớn hơn giá sale đang áp dụng.")`.
- Side effect: `MarketingPaymentForm` nút "Giả lập callback" gọi `ProcessCallbackAsync("vnp_ResponseCode=00")` (không có txn) → giờ trả Failure "Thiếu mã giao dịch." theo đúng yêu cầu C (chưa sửa UI, thuộc D20.2).
- Verify: build PASS 14 warning / 0 error; test 62/62 pass. Không commit.

## 3. Ghi chú D20.2 — Fix UI: in trang trắng + Marketing callback

- A. `UI/Forms/Shared/ReportForm.cs` (`PrintPreview`): thêm `int pageNumber = 0;` cùng cấp `rowIndex`; đăng ký `printDoc.BeginPrint += (_, _) => { rowIndex = 0; pageNumber = 0; };` ngay sau `new PrintDocument()`; `pageNumber++;` ở đầu handler `PrintPage`; header đổi thành `$"... — Trang {pageNumber}"` (bỏ `(rowIndex == 0 ? 1 : (rowIndex / 25) + 1)`). Nguyên nhân lỗi: mở Preview xong `rowIndex == Count`, bấm In trong dialog chạy lại `PrintPage` nhưng con trỏ đã ở cuối → chỉ in header.
- B. `UI/Forms/Publisher/MarketingPaymentForm.cs` (`BtnSimulateCallback_Click`): `ProcessCallbackAsync("vnp_ResponseCode=00")` → `"vnp_ResponseCode=00&txn=999999"`. `999999` không khớp `TopUpRequest` nào → `PaymentService` log "không có yêu cầu nạp tiền tương ứng" + `Result.Success()` → đúng luồng callback Marketing (không qua DB).
- Không sửa MarginBounds (để D20.4), không đổi HasMorePages threshold, không sửa `ReportService`, không sửa test.
- Verify: build PASS 14 warning / 0 error; test 62/62 pass. Không commit.

## 4. Ghi chú D20.3 — Fix lệch múi giờ UTC/Local

- A. Filter Local → UTC:
  - `UI/Forms/Shared/ReportForm.cs` (`LoadDataAsync`): `FromDate = _dtpFrom.Value.Date.ToUniversalTime()`, `ToDate = _dtpTo.Value.Date.AddDays(1).AddTicks(-1).ToUniversalTime()`.
  - `UI/Forms/Admin/LogViewerForm.cs` (`OnRefreshClickedAsync`): `fromDate`/`toDate` thêm `.ToUniversalTime()`.
  - `UI/Forms/Publisher/PublisherReportForm.cs` (`LoadDataAsync`): giống ReportForm.
- B. Grid UTC → Local:
  - `UI/Forms/Player/OrderHistoryForm.cs` (`BindToGrid`): `order.CreatedAt.ToLocalTime()`.
  - `UI/Forms/Shared/ReportForm.cs`: tạo `displayData = _currentData.Select(o => o with { CreatedAt = o.CreatedAt.ToLocalTime() }).ToList()` rồi `_grid.DataSource = new SortableBindingList<OrderDto>(displayData)` (`_currentData` vẫn giữ UTC cho Export/Print).
  - `UI/Forms/Admin/LogViewerForm.cs` (`BindToGrid`): `log.CreatedAt.ToLocalTime()`.
  - `UI/Forms/Publisher/PublisherReportForm.cs` (`BindToGrid`): `item.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy")`.
- C. `BLL/Services/ReportService.cs` (`GetRevenueByMonthAsync`): nhánh Publisher load `OrderItems` (`AsNoTracking().Include(oi => oi.Order)`, projection `CreatedAt/UnitPrice/Quantity`) bằng `ToListAsync()` rồi `GroupBy` trên RAM theo `CreatedAt.ToLocalTime().Year/Month`; nhánh Admin load `Orders` (`CreatedAt/TotalAmount`) rồi GroupBy tương tự. Giữ `OrderByDescending(Year).ThenByDescending(Month).Take(months)` và `Reverse()`.
- Trade-off: load entity lên RAM (dữ liệu đồ án nhỏ) để GroupBy Local; không sửa `GetRevenueDetails*`, `RevenueAdoRepository`, test.
- Lưu ý: nút "Đối chiếu EF vs ADO" có thể báo lệch ở các tháng có đơn sát biên tháng (EF giờ Local, ADO vẫn GroupBy UTC theo SQL) — chưa xử lý theo đúng phạm vi D20.3.
- Verify: build PASS 14 warning / 0 error; test 62/62 pass. Không commit.

## 5. Ghi chú D20.4 — Fix rò rỉ bộ nhớ (DI + Dispose Dialog)

- A. DI Transient root:
  - `UI/Forms/Main/MainForm.cs` (`OpenMdiChild<TForm>`): tạo `var scope = _serviceProvider.CreateScope();`, resolve form qua `scope.ServiceProvider.GetRequiredService<TForm>()`, gắn `form.FormClosed += (_, _) => scope.Dispose();` trước `form.Show()` → scope (và các Transient IDisposable bên trong) được dispose khi đóng form.
  - `MainForm.MenuChangePassword_Click`: `using var scope = _serviceProvider.CreateScope();` + `scope.ServiceProvider.GetRequiredService<ChangePasswordForm>()`.
  - `UI/Forms/Auth/LoginForm.cs` (`BtnRegister_Click`): tương tự với `RegisterForm`.
  - Giữ nguyên `BtnLogin_Click` (MainForm resolve từ root nhưng đã `mainForm.Dispose()` tường minh).
- B. Dialog không Dispose:
  - `UI/Forms/Player/StoreForm.cs` (`OnEditClicked`): `using var detailForm = ActivatorUtilities.CreateInstance<GameDetailForm>(_serviceProvider, selected.Id);` rồi `ShowDialog(this)`.
  - `UI/Forms/Player/LibraryForm.cs` (`OnLibraryDoubleClick`): `using var detailForm = ... item.GameId` + `ShowDialog(this)`.
- Không đổi đăng ký Transient → Scoped trong `Program.cs`; không sửa các form đã `using var` đúng.
- Verify: build PASS 14 warning / 0 error; test 62/62 pass. Không commit.

## 6. Ghi chú D20.5 — Commit D20.1–4

- Build cuối: PASS — 14 warning, 0 error. Test: 62/62 pass.
- Staging: `git add Pipe_Hub.BLL/ Pipe_Hub.UI/ Pipe_Hub.Tests/` → **20 file**; không có `.resx`, không có `docs/`, không có `opencode.json` (3 nhóm này vẫn ở working tree: `opencode.json` modified, `docs/` untracked).
- Commit `768cbf5` "D20: Fix critical bugs from audit (security, double top-up, VNPay flow, UTC/Local, DI leak)" — 20 file, +397/−80. Chưa push.
- 3 file có thay đổi từ trước D20 (chưa commit ở D19) cũng vào commit theo lệnh add cả thư mục: `LibraryService` (AsNoTracking + lọc OrderStatus.Completed), `GameDetailForm` (dispose `_saleFont`), `PricingEditForm` (UTC ↔ Local cho DateTimePicker sale).
- Sau commit: `git status --short` chỉ còn `M opencode.json` và `?? docs/`.




