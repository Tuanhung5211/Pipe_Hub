# Đối chiếu "Yêu cầu đồ án.pdf" với code hiện tại (T12 Bước 2 — chỉ báo cáo)

Ngày đối chiếu: 22/12/2026. Nguồn yêu cầu: `docs/Yêu cầu đồ án.pdf`.
Trạng thái: **Có** / **Thiếu** / **Chưa chắc** (mờ về cách chấm hoặc chưa kiểm chứng bằng chạy thử trong lượt này vì không khởi chạy app).

## II. Yêu cầu chung về sản phẩm

| # | Yêu cầu | Trạng thái | Bằng chứng (file) |
|---|---------|-----------|-------------------|
| 1 | WinForms C#/.NET (không Console/WPF/MAUI/ASP.NET thay lõi) | Có* | `Pipe_Hub.UI/Pipe_Hub.UI.csproj` (net10.0-windows, WinForms). *WebView2 chỉ dùng cho trailer, không thay lõi. |
| 2 | SQL Server + EF Core Code First + Migrations làm chính | Có | `Pipe_Hub.DAL/Data/PipeHubDbContext.cs`, `Pipe_Hub.DAL/Migrations/` (9 migration) |
| 2b | Minh họa ADO.NET thuần cho ít nhất một chức năng | Có | `Pipe_Hub.DAL/AdoNet/RevenueAdoRepository.cs` (SqlCommand/SqlDataReader), dùng ở `Pipe_Hub.UI/Forms/Shared/ReportForm.cs` qua `IRevenueAdoRepository` |
| 3 | Domain nghiệp vụ (bán game) | Có | Toàn bộ solution |
| 4 | Kiến trúc phân tầng UI/BLL/DAL, không dồn logic vào code-behind | Có | `Pipe_Hub.UI` (Forms), `Pipe_Hub.BLL/Services` + `Interfaces`, `Pipe_Hub.DAL/Data` + `Entities` + `AdoNet` |
| 5 | Chạy được trên máy khác qua bản publish | Có (đã publish ở T12) | `publish/Pipe_Hub-win-x64/Pipe_Hub.UI.exe` (self-contained win-x64, 282,6 MB). Lệnh: `dotnet publish Pipe_Hub.UI/Pipe_Hub.UI.csproj -c Release -r win-x64 --self-contained true -o publish/Pipe_Hub-win-x64`. Máy chạy cần: SQL Server LocalDB/Express (hoặc sửa ConnectionStrings trong appsettings.json đi kèm) và Microsoft Edge WebView2 Runtime (cho Trailer WebView2); không cần cài .NET vì bản tự chứa. `appsettings.json` đã kiểm: chỉ có ConnectionStrings (Trusted_Connection, không mật khẩu) + Serilog, không chứa API key/secret. |
| 6 | Sản phẩm nộp: source + DB script/backup + báo cáo + publish (+ video khuyến khích) | Chưa chắc | Zip eval có source + pics; chưa thấy file báo cáo Word/PDF nộp và video trong thư mục dự án. |

## III. Chức năng tối thiểu theo vai trò

| Vai trò | Yêu cầu | Trạng thái | Bằng chứng |
|---------|---------|-----------|------------|
| Chung | ≥2 vai trò, phân quyền ngay ở đăng nhập | Có | `Forms/Auth/LoginForm.cs`, `BLL/Services/AuthService.cs`, `CurrentUserContext` |
| Chung | MainForm MDI hoặc MenuStrip/ToolStrip/TabControl; form con MDI/UserControl nhúng, không bố cục web | Có (Chưa chắc về nhãn "MDI") | `Forms/Main/MainForm.cs`: giữ MenuStrip + thanh nav kiểu Steam + một trang lớn thay MDI cửa sổ con (EmbedForm Dock=Fill). Cần xác nhận với giảng viên rằng cách này không bị coi là "kiểu website" (đã ghi trong AGENTS.md). |
| Người dùng | Đăng nhập/đăng xuất; đổi mật khẩu | Có | `AuthService` (đăng nhập), menu Hệ thống → Đổi mật khẩu trong MainForm |
| Người dùng | Tìm kiếm, lọc, sắp xếp (DataGridView + LINQ/EF) | Có | `Forms/Player/SearchForm.cs` (Danh sách ảnh + chế độ Bảng DataGridView, lọc/sắp xếp), `BLL/Services/SearchService.cs` |
| Người dùng | Tạo mới nghiệp vụ chính (đơn hàng) | Có | `CartService.AddAsync/CheckoutAsync`, `CheckoutForm` |
| Người dùng | Xem trạng thái/lịch sử giao dịch của mình | Có | `Forms/Player/OrderHistoryForm.cs`, `WalletForm` (lịch sử nạp) |
| Người dùng | Cập nhật thông tin cá nhân (validate đầy đủ) | Có | `Forms/Player/ProfileForm.cs` + `EditProfileDialog.cs` (Validating/ErrorProvider) |
| Quản trị | Cùng cơ chế đăng nhập, menu khác theo quyền | Có | `MainForm.BuildMenuByRole` (Admin/Publisher/Player khác nhau) |
| Quản trị | Dashboard tổng quan (số liệu + biểu đồ) | Có* | `Forms/Shared/DashboardForm.cs` (LiveCharts2). *Biểu đồ đã sửa lỗi trục ở T12 Bước 1; hiển thị ghi Chưa kiểm cho đến khi chụp. |
| Quản trị | Quản lý tài khoản người dùng (CRUD) | Có | `Forms/Admin/UserManagementForm.cs` + `UserEditForm.cs` |
| Quản trị | CRUD danh mục chính qua EF Core | Có | `Forms/Admin/*`, `Forms/Publisher/*` (Game/Category/Genre/Build/Pricing/StorePage...) |
| Quản trị | Duyệt/xử lý giao dịch, yêu cầu (đổi trạng thái, phê duyệt, từ chối) | Có | `Forms/Admin/ApprovalForm.cs`, `TopUpApprovalForm.cs` |
| Quản trị | Thống kê biểu đồ (doanh thu, số lượng theo thời gian/danh mục) | Có* | `DashboardForm` + `ReportService` (doanh thu theo tháng, CCU 7 ngày, game theo thể loại). *Đã sửa trục ở T12. |
| Quản trị | Xuất báo cáo Excel/PDF theo tiêu chí lọc | Có | `Forms/Shared/ReportForm.cs` (lọc ngày/khoảng giá + Excel/PDF + in preview), `BLL/Reports/ExcelReportBuilder`, `PdfReportBuilder` |

## IV. Công nghệ theo chương

| Chương | Yêu cầu | Trạng thái | Bằng chứng |
|--------|---------|-----------|------------|
| Ch.1 | Solution UI/BLL/DAL; ≥2 NuGet ngoài | Có | `Pipe_Hub.slnx`; NuGet: EF Core, ClosedXML, QuestPDF, CsvHelper, Serilog, MailKit, BCrypt.Net-Next, LiveCharts2, GMap.NET, WebView2... |
| Ch.2 | ≥3 class nghiệp vụ kế thừa/interface/abstract; LINQ; ≥1 async thật | Có | Interface từng service (`BLL/Interfaces/*`), `BaseCrudForm` abstract, LINQ khắp BLL, async/await toàn bộ truy vấn |
| Ch.3 | MainForm MDI/MenuStrip; DataGridView binding thật; ≥8 loại control | Có | 135 tham chiếu DataGridView ở Admin/Publisher/Base; control đa dạng (TextBox, ComboBox, DateTimePicker, RadioButton, CheckBox, ListBox, FlowLayoutPanel, PictureBox, WebView2, biểu đồ...). MDI: xem ghi chú mục III. |
| Ch.3 | DPI | Chưa chắc | `AutoScaleMode.Dpi` có ở nhiều form; chưa kiểm chứng bằng chụp ở 150% trong lượt này (không khởi chạy app). |
| Ch.4 | Validate bằng Validating/ErrorProvider | Có | 49 tham chiếu Validating/ErrorProvider ở Admin/Publisher/Base; `EditProfileDialog`; các form nhập liệu |
| Ch.4 | Sự kiện bàn phím/chuột, tìm realtime có debounce, phím tắt | Có | `DebounceTimer` + tìm realtime ở SearchForm/LibraryForm; `RegisterShortcut` (Ctrl+F, F5...); menu phím tắt phòng Player |
| Ch.5 | Import/Export CSV/Excel/JSON ≥1 chức năng | Có | `BLL/Services/CsvKeyImporter.cs`, `CsvKeyExporter.cs` (+ test), xuất Excel/PDF ở ReportForm |
| Ch.5 | Tác vụ nặng nền + ProgressBar không đơ UI | Có (bổ sung ở T12 sau đối chiếu) | `Forms/Shared/ReportForm.cs`: ProgressBar gắn vào hai luồng xuất Excel/PDF; `BLL/Reports/ExcelReportBuilder.cs` và `PdfReportBuilder.cs` báo % qua `IProgress<int>` theo số dòng, vẫn chạy nền bằng Task.Run. |
| Ch.6 | ≥1 biểu đồ từ dữ liệu thật | Có* | LiveCharts2 trong DashboardForm, dữ liệu từ ReportService. *Đã sửa trục ở T12 Bước 1; hiển thị ghi Chưa kiểm. |
| Ch.7 | CRUD EF Core Code First + Migrations; ≥2 bảng FK dùng Include/Join; async | Có | 9 migration; quan hệ Order–OrderItem, Game–Genre (N-N), User–Wallet...; Include/ToListAsync/SaveChangesAsync khắp BLL |
| Ch.8 | Xuất PDF + Excel theo tiêu chí lọc; in preview hoặc FastReport | Có | `ReportForm` (Excel qua ClosedXML, PDF qua QuestPDF, PrintPreviewDialog), lọc ngày/khoảng giá |
| Ch.9 | Publish self-contained chạy máy khác | Thiếu (thư mục publish) | Chưa có output publish trong `bin/Release` tại thời điểm đối chiếu — cần tạo trước khi nộp. |
| Ch.9 | Ghi log lỗi tối thiểu | Có | Serilog cấu hình đầu `Program.cs` (UI Thread/AppDomain/Task exception handlers) |
| Ch.9 | (Khuyến khích) REST API ngoài bằng HttpClient async | Có | BLL dùng RestSharp/HttpClient cho AI thật (Frosty AI/Gemini) — `FrostyAiService` |

## V + VI. Rubric liên quan (điểm trừ nếu thiếu)

| Tiêu chí rubric | Trạng thái | Ghi chú |
|-----------------|-----------|---------|
| 1 Kiến trúc & OOP (1.0) | Có | Phân tầng rõ, interface/abstract/record/nullables dùng rộng rãi. |
| 2 Giao diện & Controls (1.0) | Có* | MenuStrip giữ nguyên; *cần giảng viên xác nhận cách nav kiểu Steam + một trang lớn không vi phạm "không bố cục web". |
| 3 Sự kiện & nhập liệu (1.0) | Có | Validate/ErrorProvider, debounce realtime, phím tắt, binding hai chiều ở Hồ sơ/Tìm kiếm. |
| 4 I/O, Async & tác vụ nền (1.0) | Chưa chắc | Import/export CSV/Excel có; ProgressBar cho tác vụ nặng chưa xác định. |
| 5 GDI+/biểu đồ (0.5) | Có* | LiveCharts2 dữ liệu thật; *đã sửa trục T12, hiển thị Chưa kiểm. |
| 6 CSDL EF/ADO (2.0) | Có | EF chính + ADO.NET đối chiếu ở RevenueAdoRepository; 9 migration; FK + Include. |
| 7 Report & xuất tài liệu (1.5) | Có | Excel + PDF + lọc + in preview ở ReportForm. |
| 8 Triển khai/Log/tích hợp (1.0) | Chưa chắc | Log có; publish self-contained chưa có thư mục output. |
| 9 Báo cáo & bảo vệ (1.0) | Chưa chắc | Chưa thấy file báo cáo Word/PDF nộp và video demo trong dự án. |

## Kết luận mục 2 (chỉ báo cáo, chưa sửa)

- Thiếu cần bổ sung trước khi nộp: thư mục **publish self-contained**, file **báo cáo Word/PDF** (kiến trúc, ERD, phân công) và **video demo 3–5 phút** nếu muốn điểm khuyến khích.
- Chưa chắc cần xác nhận/rà soát tiếp: nhãn "MDI" cho cách điều hướng một trang lớn; ProgressBar cho tác vụ nặng; kiểm chứng DPI 150%.
- Không có yêu cầu nào trong bảng bị thiếu hẳn ở tầng chức năng lõi (WinForms/EF/DataGridView/validate/biểu đồ/xuất báo cáo đều có minh chứng trong code).
