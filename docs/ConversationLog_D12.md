# LOG HỘI THOẠI — PIPE_HUB (D12)

> Bắt đầu: 2026-10-20
> Tiếp nối ConversationLog_D11.md.

## 1. Tóm tắt D12

| Task | Nội dung | Kết quả |
|------|----------|---------|
| D12.1 | DashboardDtos + IReportService + ReportService (doanh thu 12 tháng, CCU 7 ngày, game theo Genre; chặn Player) | OK, chưa commit |
| D12.2 | DashboardForm (LiveCharts2: Bar doanh thu, Line CCU, Pie Genre) | OK, chưa commit |
| D12.3 | DI + wire menu Shared + verify + commit D12 | OK — commit d47f325 |
| D12.4 | Fix DI thiếu IReportService (F5 lỗi resolve service) | OK — commit 7c3a920 |
| D12.5 | Fix ReportService rỗng: CCU GroupBy trên RAM + Genre đếm trên RAM | OK, chưa commit |
| D12.6 | Commit D12.5 + verify cuối D12 | OK — commit 5656eea |

## 2. Ghi chú D12.1

- BLL: DashboardDtos.cs (25 dòng, mới — 3 record), IReportService.cs (19 dòng, mới — 3 method), ReportService.cs (123 dòng, mới).
- Quyền: `EnsureCanViewDashboard` — chưa đăng nhập hoặc Player → `AppException`; Admin/Publisher được xem.
- Doanh thu: `Order.Status == Completed`, group `CreatedAt.Year/Month`, `Sum(TotalAmount)`, sort giảm dần → `Take(months)` → `Reverse()` (biểu đồ trái → phải).
- CCU: `PlaySession.StartedAt >= UtcNow.AddDays(-days)`, group `StartedAt.Date`, đếm `Distinct UserId`, sort tăng dần.
- Genre: `Genres.Include(Games)` + `Any(!IsDeleted)`, `Count(!IsDeleted)`, sort giảm dần.
- Chưa đăng ký DI, chưa tạo UI, chưa wire menu (để D12.2/D12.3).
- Build: PASS, 14 warning, 0 error (4×NU1902, 4×NU1903, 6×NU1701 — warning phụ thuộc có sẵn). Test: 56/56 pass.

## 3. Ghi chú D12.2

- UI: `Forms/Shared/DashboardForm.cs` (224 dòng, mới — folder Shared tạo mới).
- Layout: ToolStrip (Làm mới + LastUpdate) → TableLayoutPanel 2x2 (Revenue top-left, CCU top-right, Genre bottom span-2) → StatusStrip.
- Chart: `CartesianChart` ×2 (ColumnSeries<decimal>, LineSeries<int>) + `PieChart` (PieSeries<int> mỗi thể loại).
- F5 và nút "Làm mới" đều gọi `LoadDataAsync`; Load form tự tải; bọc `RunSafeAsync`, disable nút khi đang tải.
- Không kế thừa BaseCrudForm (dashboard không có CRUD). Chưa DI, chưa wire menu (để D12.3).
- Build: PASS ngay lần đầu, 14 warning, 0 error. Test: 56/56 pass.
- Lưu ý: ReportService chưa fill tháng trống → BarChart chỉ có các tháng có dữ liệu seed (5/7/8/9); chấp nhận, fix D22.

## 4. Ghi chú D12.3 + trạng thái cuối D12

- DI: `Program.cs` (+1 dòng `AddTransient<DashboardForm>()` sau StorePageForm).
- Wire menu: `MainForm.cs` (+1 using, 2 block menu Dashboard thay placeholder D12 ở Admin + Publisher; placeholder "Báo cáo doanh thu" D13 giữ nguyên).
- Build: PASS, 14 warning, 0 error (4×NU1902, 4×NU1903, 6×NU1701 — warning phụ thuộc có sẵn).
- Test: 56/56 pass.
- Commit: `d47f325` "D12: Dashboard with LiveCharts2 (revenue bar, CCU line, genre pie)" — 6 file, +399/-2.
- File trong commit: DashboardDtos.cs, IReportService.cs, ReportService.cs, DashboardForm.cs (mới); Program.cs, MainForm.cs (sửa).
- Không commit: docs/*, opencode.json, Pipe_Hub.UI/Forms/Auth/ChangePasswordForm.resx (untracked, VS tự sinh).
- Git: chưa push — chờ user F5 test Dashboard.
- Menu "Báo cáo" sau D12: Dashboard (thật), Báo cáo doanh thu (placeholder D13).

## 5. Ghi chú D12.4

- Nguyên nhân: D12.3 thiếu đăng ký `IReportService` ở BLL → F5 mở Dashboard lỗi "Unable to resolve service ... IReportService".
- Sửa: `ServiceCollectionExtensions.cs` +3 dòng — nhóm Reporting + `services.AddTransient<IReportService, ReportService>();`. Using `Interfaces`/`Services` đã có sẵn.
- Build: PASS, 14 warning, 0 error. Test: 56/56 pass.
- Commit: `7c3a920` "D12.4: Fix DI registration for IReportService" — 1 file, +3/-0.
- `.resx` rác (`ChangePasswordForm.resx`) bị stage theo thư mục → `git reset`, không vào commit.
- Git: chưa push — chờ user F5 test lại Dashboard.

## 6. Ghi chú D12.5

- Nguyên nhân: EF Core dịch `GroupBy(p => p.StartedAt.Date)` và truy vấn N-N (`Include + Any/Count`) sang SQL Server trả rỗng.
- CCU: lấy `maxDate = Max(StartedAt)` (fallback `UtcNow` nếu bảng rỗng) → `fromDate = maxDate.AddDays(-days)` → load sessions → `GroupBy(StartedAt.Date)` + `Distinct UserId` trên RAM.
- Genre: bỏ `Where(Any)/Select(Count)` khỏi query; load `Genres.Include(Games)` lên RAM → đếm `!IsDeleted`, lọc `GameCount > 0`, sort giảm dần.
- Build: PASS, 14 warning, 0 error. Test: 56/56 pass.
- Chưa commit (prompt D12.5 không yêu cầu commit). Chờ F5 test lại Dashboard.

## 7. Ghi chú D12.6 + trạng thái cuối D12

- Verify lại: build PASS 14 warning, 0 error; test 56/56 pass.
- `.resx` rác lại bị stage theo thư mục → `git reset`, không vào commit.
- Commit: `5656eea` "D12.5: Fix Dashboard data (LINQ to Entities memory evaluation for CCU & Genre)" — 1 file, +24/-16.
- User F5 xác nhận Dashboard hiển thị đủ 3 biểu đồ.
- Git: chưa push — user tự push và mở session mới cho D13.




