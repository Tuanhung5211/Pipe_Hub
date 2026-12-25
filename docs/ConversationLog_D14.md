# LOG HỘI THOẠI — PIPE_HUB (D14)

> Bắt đầu: 2026-10-21
> Tiếp nối ConversationLog_D13.md.

## 1. Tóm tắt D14

| Task | Nội dung | Kết quả |
|------|----------|---------|
| D14.1 | ILogService.GetLogsByFilterAsync + LogService + LogViewerForm (Admin) | OK, chưa commit |
| D14.2 | SystemConfigDto + GetAllAsync + SystemConfigForm/SystemConfigEditForm (chỉ sửa) | OK, chưa commit |
| D14.3 | PublisherRevenueItemDto + GetRevenueDetailsForPublisherAsync + PublisherReportForm | OK, chưa commit |
| D14.4 | AchievementDto + IAchievementService/AchievementService + AchievementForm/AchievementEditForm | OK, chưa commit |
| D14.5 | DI (1 service + 4 form) + wire 4 menu + build/test + commit D14 | OK — commit 29112c1 |

## 2. Ghi chú D14.1

- BLL: `Interfaces/ILogService.cs` thêm 1 method `GetLogsByFilterAsync(DateTime? fromDate, DateTime? toDate, string? action, int? userId)` → `IReadOnlyList<LogEntryDto>`.
- `Services/LogService.cs`: dùng `IDbContextFactory<PipeHubDbContext>`; base query `LogEntries.Include(l => l.User).AsQueryable()`; filter có điều kiện: `CreatedAt >= fromDate`, `CreatedAt <= toDate`, `Action.Contains(action)` (bỏ qua khi null/rỗng), `UserId == userId`; `OrderByDescending(CreatedAt).Take(1000)`; `ToListAsync` → `ToDto`.
- UI: `Forms/Admin/LogViewerForm.cs` (mới, 184 dòng, kế thừa `BaseCrudForm`, inject `ILogService`): ẩn nút Thêm/Sửa/Xóa; chèn `ToolStripLabel` + `ToolStripControlHost(DateTimePicker)` ×2 + `ToolStripTextBox` + nút "Lọc" vào ToolStrip ngay trước nút "Làm mới"; grid 6 cột (Id ẩn, Thời gian, Người dùng, Hành động, Đối tượng, Chi tiết).
- `toDate` truyền xuống service là cuối ngày (`Date.AddDays(1).AddTicks(-1)`) để bao trùm log trong ngày; `userId` truyền `null` (chưa có control chọn user — đúng phạm vi task).
- Search box của BaseCrudForm filter client-side theo `Action` (không gọi lại server).
- Không đăng ký DI, không wire menu, không commit.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass.

## 3. Ghi chú D14.2

- BLL: `DTOs/SystemConfigDto.cs` (mới, record 5 property: Id, Key, Value, Description, UpdatedAt).
- `Interfaces/ISystemConfigService.cs`: thêm `using Pipe_Hub.BLL.DTOs;` + `Task<IReadOnlyList<SystemConfigDto>> GetAllAsync()`.
- `Services/SystemConfigService.cs`: `GetAllAsync` query **trực tiếp DB** (không dùng `_cache`) qua `IDbContextFactory`, `OrderBy(sc => sc.Key)`, map thủ công sang `SystemConfigDto` (chưa có mapping extension cho entity này).
- UI dialog: `Forms/Admin/SystemConfigEditForm.cs` (mới, 182 dòng, `Form`, ClientSize 480×320, FixedDialog): Key `ReadOnly` + nền xám, Value/Description multiline 60px, ErrorProvider validate Value không rỗng, lưu qua `SetAsync` → `DialogResult.OK`; lỗi được `RunSafeAsync` bắt và hiện MessageBox (không lộ stack trace).
- UI list: `Forms/Admin/SystemConfigForm.cs` (mới, 160 dòng, `BaseCrudForm`): ẩn Thêm/Xóa, nút Sửa đổi nhãn "Sửa giá trị", mở dialog bằng `using var` + `ShowDialog(this)`; grid 5 cột, `UpdatedAt` null hiển thị "—"; search client-side theo Key/Description.
- Không đăng ký DI, không wire menu, không commit.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass.

## 4. Ghi chú D14.3

- BLL: `DTOs/PublisherRevenueItemDto.cs` (mới, record 10 property — đơn vị doanh thu là **OrderItem**, không phải Order).
- `Interfaces/IReportService.cs`: thêm `GetRevenueDetailsForPublisherAsync(RevenueFilterDto)` → `IReadOnlyList<PublisherRevenueItemDto>`.
- `Services/ReportService.cs`: chặn `!_currentUser.IsPublisher` → `AppException`; query `OrderItems.AsNoTracking().Include(oi => oi.Order).ThenInclude(o => o.User).Include(oi => oi.Game)` với điều kiện `Game.PublisherId == publisherId && Order.Status == Completed`; filter tiền trên `UnitPrice * Quantity`, filter ngày trên `Order.CreatedAt`; `Subtotal` tính lại trong DTO.
- UI: `Forms/Publisher/PublisherReportForm.cs` (mới, `Form`): filter ngày + grid 7 cột (`Rows.Add`) + Xuất Excel/PDF + StatusStrip tổng doanh thu.
- Tái sử dụng builder: `TransformToOrderDto` bọc mỗi `PublisherRevenueItemDto` thành 1 `OrderDto` chỉ có 1 `OrderItem` → Excel/PDF hiện đúng 1 dòng/item, `TotalAmount = Subtotal`.
- Không PrintPreview, không ADO compare (đã có ở ReportForm của Admin).
- Không đăng ký DI, không wire menu, không commit.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass.

## 5. Ghi chú D14.4

- BLL: `DTOs/AchievementDto.cs` (mới, 7 property), `Interfaces/IAchievementService.cs` (mới, 4 method trả `Result`/`Result<T>`), `Services/AchievementService.cs` (mới, 228 dòng).
- Phân quyền tập trung ở `EnsureCanManageAsync(context, gameId)` (private, trả `Game`): game null → `AppException`; chưa login → `AppException`; không phải Admin/Publisher → `AppException`; Publisher không sở hữu game → `AppException`.
- `GetByGameAsync` kiểm tra quyền trước khi query (game không tồn tại → throw, không trả rỗng).
- `Create/Update` validate tên: không rỗng, ≤ 100 ký tự (UI cũng đặt `MaxLength = 100`); Description/IconPath rỗng → lưu `null`.
- `DeleteAsync` bắt `DbUpdateException` (ràng buộc FK `UserAchievement`) → trả `Result.Failure` thay vì crash.
- Log audit fire-and-forget (`_ = _logService.WriteAsync(...)`) cho Create/Update/Delete.
- UI: `AchievementEditForm.cs` (mới, 214 dòng) hỗ trợ cả Add/Edit, chọn ảnh qua `OpenFileDialog` (`*.png;*.jpg;*.jpeg`); `AchievementForm.cs` (mới, 273 dòng, `BaseCrudForm`) có ComboBox chọn game — **Admin dùng `GetAllVisibleAsync()`**, Publisher dùng `GetByPublisherAsync(UserId)` (khác BuildForm vốn chỉ dành cho Publisher).
- Không đăng ký DI, không wire menu, không commit.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass.

## 6. Ghi chú D14.5

- DI: `ServiceCollectionExtensions` thêm `AddTransient<IAchievementService, AchievementService>()` (nhóm Publisher); `Program.cs` thêm 4 form mới.
- Menu: Admin có "Xem log hệ thống" + "Cấu hình hệ thống"; Publisher có "Thành tích" + "Báo cáo doanh thu" (mở `PublisherReportForm`, không phải `ReportForm` của Admin).
- Placeholder còn lại: "Thanh toán Marketing" (D16), "Bản đồ người chơi" (D21) — Publisher; "Bản đồ cộng đồng" (D21), "Chatbot" (D18) — Player.
- Staging: loại `ChangePasswordForm.resx` (untracked do VS sinh) bằng `git reset --`; không add `docs/`, `opencode.json`.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass.
- Commit: `29112c1` — 20 file, +1773/−4. **Chưa push** (user tự push sau khi F5).
