# Pipe Hub — Tài liệu tổng hợp để đánh giá

> Tài liệu này tổng hợp toàn bộ code hiện tại của dự án **Pipe_Hub** để gửi người khác
> đánh giá. Ảnh chụp mọi màn hình chức năng nằm trong thư mục `pics/` (36 ảnh +
> `STRUCTURE.md` mô tả từng trang + `pics.zip`).

## 1. Tổng quan

**Pipe Hub — Hệ thống quản lý phát hành game** là ứng dụng desktop **Windows Forms**
(.NET 10, C# 13) theo mô hình cửa hàng/phát hành game (cảm hứng từ Steam và dự án web
Pipe_Web cùng nhóm). Ứng dụng có 3 vai trò: **Player** (mua sắm, ví, thư viện, đánh giá,
hỗ trợ, AI), **Publisher** (quản lý game/build/giá/key/thành tích/marketing) và **Admin**
(duyệt game, duyệt nạp ví, người dùng, danh mục, log, cấu hình, báo cáo).

Điều hướng: `MainForm` dùng **MenuStrip theo vai trò** + **một trang lớn duy nhất**
tại một thời điểm (không cửa sổ con MDI lơ lửng, không thanh tab). Mở app xong tự hiện
trang mặc định: Admin → Dashboard, Publisher → Quản lý game, Player → Trang chủ cửa hàng.

## 2. Công nghệ và kiến trúc

Solution `Pipe_Hub.slnx` gồm 4 project, phân tầng UI / BLL / DAL + Tests:

| Project | Vai trò | Công nghệ chính |
|---|---|---|
| `Pipe_Hub.UI` (WinExe, net10.0-windows) | Giao diện WinForms: Forms, Controls tự vẽ, Helpers | LiveCharts2, GMap.NET, WebView2 (xem trailer), Serilog |
| `Pipe_Hub.BLL` (net10.0) | Nghiệp vụ: Services, DTO, Mapping, Security, Payments, Reports | BCrypt.Net, ClosedXML, QuestPDF, MailKit/MimeKit, QRCoder, RestSharp, VNPay Sandbox |
| `Pipe_Hub.DAL` (net10.0) | Dữ liệu: Entities, Configurations, Migrations, Repositories, ADO.NET thuần | EF Core SqlServer, Microsoft.Data.SqlClient |
| `Pipe_Hub.Tests` | Kiểm thử dịch vụ (xUnit + NSubstitute + EF Sqlite in-memory) | coverlet |

Nguyên tắc kiến trúc:
- Form **không** chứa logic nghiệp vụ: gọi service ở BLL; BLL dùng
  `IDbContextFactory<PipeHubDbContext>` (context ngắn hạn) qua Repository/UoW ở DAL.
- Đăng nhập tự chế bằng BCrypt + `CurrentUserContext` (singleton theo phiên đăng nhập),
  phân quyền theo vai trò được kiểm tra ngay trong từng service.
- Mọi thao tác trả về `Result<T>`/`Result`; lỗi nghiệp vụ có thông điệp tiếng Việt,
  lỗi hệ thống ghi log bằng Serilog (file theo ngày trong LocalAppData).
- Giao diện dùng ngôn ngữ thị giác tối kiểu Steam/Frosty (`Helpers/FrostyTheme.cs` +
  Controls tự vẽ GDI+: nút gradient bo góc, panel gradient, thẻ game) nhưng bố cục vẫn
  chuẩn desktop WinForms (MenuStrip, ToolStrip, DataGridView, StatusStrip).

## 3. Cơ sở dữ liệu

- SQL Server LocalDB, database `PipeHubDb`, kết nối trong `Pipe_Hub.UI/appsettings.json`
  (`ConnectionStrings:PipeHub`). Code First + Migrations (4 migration):
  `Init`, `ReviewIndexFilter`, `AddSteamSupportReviewVotes`, `AddGameTrailerUrl`.
- 25 DbSet: Users, Roles, Games, Genres, Tags, Languages, GameBuilds, GameKeys, Orders,
  OrderItems, Wallets, Transactions, TopUpRequests, Reviews, Comments, Achievements,
  UserAchievements, PlaySessions, Wishlists, SystemConfigs, LogEntries, ReviewVotes,
  SupportTickets, SupportTicketMessages, CartItems.
- Khởi động app tự `Migrate()` + seed idempotent (`DatabaseInitializer` →
  `DbSeeder.SeedAsync`): roles, users mẫu, ví, thể loại/tag/ngôn ngữ, 6 game gốc,
  builds, 25 game key, đơn hàng mẫu, top-up chờ duyệt, cấu hình hệ thống
  (CommissionRate 0.3…), play sessions 7 ngày, wishlist, achievements, review mẫu.
- **Dữ liệu Steam bổ sung** (khối seed riêng, chạy cả khi DB đã có seed gốc):
  149 game từ `Pipe_Hub.DAL/SeedData/steam-samples.json` (kèm `SteamReviewCount`,
  `FrostyKey`, ảnh bìa/ảnh chụp đặt tại `images/games/steam/{appId}` trong UI,
  trailer URL), 20 tài khoản reviewer ảo và ~2.210 review thật từ
  `steam-reviews.json` (tối đa 20/game, nội dung cắt 900 ký tự), cộng 2 ticket hỗ trợ
  mẫu và 1 giỏ hàng mẫu.

## 4. Tài khoản demo

| Vai trò | Tài khoản | Mật khẩu | Ghi chú |
|---|---|---|---|
| Admin | `admin` | `123456` | Toàn quyền quản trị |
| Publisher | `publisher1`, `publisher2` | `123456` | Chủ sở hữu các game seed |
| Player | `player1`, `player2`, `player3` | `123456` | player1 đã có ví/thư viện/giỏ mẫu |
| Dữ liệu seed | `steam_reviewer_01` … `steam_reviewer_20` | `123456` | Tài khoản gắn review Steam, không dùng để giao dịch |

## 5. Cách chạy và đóng gói

Yêu cầu: Visual Studio 2022+ (hoặc .NET 10 SDK) và SQL Server LocalDB.

```powershell
# Build + chạy từ source
dotnet build Pipe_Hub.slnx
dotnet run --project Pipe_Hub.UI\Pipe_Hub.UI.csproj

# Kiểm thử tự động (67 test)
dotnet test Pipe_Hub.slnx

# Publish bản chạy trên máy khác (khuyến nghị self-contained)
dotnet publish Pipe_Hub.UI\Pipe_Hub.UI.csproj -c Release -r win-x64 --self-contained true
```

Lưu ý khi chạy thử tự động/kiểm tra giao diện:
- Đặt `PIPEHUB_OFFSCREEN=1` trong môi trường của tiến trình để cửa sổ Login/Main nằm
  ngoài màn hình (tọa độ -3200,-200); script kiểm tra dùng UI Automation +
  PostMessage + PrintWindow nên không cần chuột/focus thật.
- AI cần khóa Gemini là tùy chọn: cấu hình `Gemini:ApiKey` (hoặc `GeminiApi:ApiKey`).
  Thiếu khóa/lỗi mạng → tự dùng Local Rule Engine tiếng Việt, không crash.
- Máy chạy bản publish cần **WebView2 Runtime** để xem trailer trong app; thiếu runtime
  thì tự chuyển sang trình chiếu ảnh chụp local.

## 6. Chức năng theo vai trò

### Player
- **Trang chủ cửa hàng:** hero carousel tự xoay (ảnh lớn + panel phải gồm tên, lượt
  đánh giá, 4 thumbnail, xếp hạng, nút Xem chi tiết, khối giá gồm badge giảm giá),
  dải ƢU ĐÃI ĐẶC BIỆT, sidebar BỘ LỌC (thể loại gồm cả tags Steam, khoảng giá, đang
  giảm giá) + lưới thẻ game cuộn dọc. Di chuột lên thẻ: ảnh bìa phóng nhẹ và phát
  trailer ngay trên thẻ (offline tự chuyển trình chiếu ảnh chụp).
- **Cửa hàng game / Tìm kiếm game:** bảng dữ liệu + lọc realtime không dấu, sắp xếp,
  mở chi tiết; Tìm kiếm có gợi ý xổ xuống dưới ô tìm.
- **Chi tiết game** (dialog): thông tin, giá/sale, số dư ví, mua ngay, xem trailer
  (WebView2 + HLS), AI Check cấu hình, thêm vào giỏ/wishlist, tab Đánh giá
  (chỉ hiện nút viết/sửa khi đã sở hữu game; đánh giá gồm Tích cực/Không tích cực;
  bình chọn Hữu ích/Vui cười cho review người khác).
- **Giỏ hàng + Thanh toán:** giỏ lưu bền ở DB; thanh toán bằng ví (cấp key ngay) hoặc
  VietQR (tạo đơn Pending chờ chuyển khoản — mã QR hiển thị ở bản web Pipe_Web).
- **Ví:** nạp tiền qua yêu cầu chờ Admin duyệt (hoặc cổng VNPay sandbox), lịch sử giao dịch.
- **Thư viện:** game đã sở hữu (từ đơn Completed) + playtime; tab con Wishlist.
- **Wishlist, Lịch sử đơn hàng, Hồ sơ cá nhân, Thành tích cá nhân, Bản đồ cộng đồng**
  (marker người chơi theo tọa độ seed).
- **Hỗ trợ:** tạo ticket (danh mục, mã đơn, đính kèm ảnh JPG/PNG/WebP ≤ 5MB), timeline
  trao đổi với Admin, thông báo trong app.
- **Trợ lý ảo (Chat)** và **AI Check cấu hình PC:** quét CPU/GPU/RAM thật của máy bằng
  registry/kernel32 (thay cho WebGL của web), đối chiếu yêu cầu cấu hình của game.

### Admin
- Dashboard tổng quan (doanh thu theo tháng, CCU 7 ngày, số game theo thể loại — LiveCharts2 từ DB thật).
- Quản lý người dùng (CRUD + khóa/mở khóa), Quản lý thể loại/thẻ/ngôn ngữ (3 tab + form nhập).
- Duyệt game (Duyệt/Từ chối), Duyệt nạp tiền (cộng ví + transaction trong 1 giao dịch).
- Hỗ trợ người dùng: xem mọi ticket, lọc trạng thái, đổi trạng thái, phản hồi và
  **hoàn tiền nhanh** (cộng tiền vào ví, thu hồi key, đơn → Refunded, ticket → Resolved).
- Log hệ thống (lọc theo khoảng ngày/hành động/từ khóa), Lịch sử Email (NotificationForm),
  Cấu hình hệ thống (CommissionRate, hạn mức nạp, tên site…).
- Báo cáo doanh thu: lọc ngày/giá, xuất Excel (ClosedXML), PDF (QuestPDF), In/Print,
  và nút “Đối chiếu EF vs ADO.NET” chạy song song truy vấn EF Core và ADO.NET thuần.

### Publisher
- Quản lý game (CRUD + gửi duyệt), Bản phát hành (build/channel), Cấu hình giá
  (giá gốc/giá sale theo lịch), Sinh key (ngẫu nhiên, Import/Export CSV, xem QR),
  Trang game (mô tả/ảnh bìa), Thành tích, Thanh toán Marketing qua VNPay,
  Bản đồ người chơi (GMap.NET), Dashboard và Báo cáo doanh thu của nhà phát hành.

## 7. Luồng nghiệp vụ đáng chú ý

- **Mua hàng:** CartService kiểm tra sở hữu/trùng giỏ trong transaction → Checkout ví
  trừ tiền + tạo Order/Transaction (cấp key qua OrderService khi mua lẻ từng game ở
  trang chi tiết/giỏ hàng) hoặc VietQR tạo đơn Pending; giỏ hàng tự xóa sau thanh toán.
- **Đánh giá:** chỉ khi đã có GameKey Activated của chính mình; mỗi user 1 review/game
  (tạo mới hoặc cập nhật), điểm 5 = Tích cực / 1 = Không tích cực, lưu `IsRecommended`;
  vote Hữu ích/Vui cười qua bảng `ReviewVotes` (bấm lại hủy, đổi loại chuyển vote).
- **Hoàn tiền:** Admin xử lý ticket hoàn tiền gắn mã đơn → hoàn toàn bộ giá trị đơn
  vào ví, thu hồi key (Revoked), đơn → Refunded; thư viện và quyền đánh giá tự mất theo.
- **Thông báo:** ghi qua `INotificationService` (hiện lưu vào LogEntry) và xem ở trang
  Thông báo của tôi; khuyến mại/kích hoạt cũng gửi email qua MailKit khi cấu hình SMTP.

## 8. Ánh xạ yêu cầu đồ án (theo chương)

| Chương | Minh chứng trong code |
|---|---|
| Ch.1 Kiến trúc/NuGet | Solution UI/BLL/DAL/Tests; nhiều gói NuGet (EF Core, ClosedXML, QuestPDF, LiveCharts, GMap, WebView2, MailKit…) |
| Ch.2 OOP/LINQ/async | Interface + service từng nghiệp vụ, `BaseCrudForm` trừu tượng, DTO dạng record, `Result<T>`, truy vấn async (`ToListAsync`, `SaveChangesAsync`), LINQ lọc/sort/thống kê |
| Ch.3 Controls/MDI·Tab/ DPI | MenuStrip theo vai trò, DataGridView binding dữ liệu thật, ≥8 loại control (Button, TextBox, ComboBox, ListBox, RadioButton, CheckBox, PictureBox, FlowLayoutPanel, TabControl con, WebView2…), AutoScaleMode Dpi/PerMonitorV2 |
| Ch.4 Event/Validation | ErrorProvider + SafeTextBox, tìm kiếm realtime có debounce 300ms, phím tắt Ctrl+F/Ctrl+S/Ctrl+L/Ctrl+W/F5, double-click mở chi tiết, data binding hai chiều ở các form nhập |
| Ch.5 I/O/Async nền | Import/Export CSV cho game key, xuất Excel/PDF, đọc/ghi JSON seed, thao tác nặng chạy async có thông báo tiến trình |
| Ch.6 Đồ họa | Dashboard LiveCharts2 từ dữ liệu DB thật; controls tự vẽ GDI+ (nút/panel gradient, thẻ game) |
| Ch.7 EF Core/ADO.NET | CRUD hoàn chỉnh bằng EF Core Code First + 4 migration, quan hệ khóa ngoại + Include/Join; minh họa ADO.NET thuần ở `RevenueAdoRepository` và nút đối chiếu EF vs ADO.NET trong Báo cáo |
| Ch.8 Report | Xuất Excel/PDF theo bộ lọc ngày/giá (`ExcelReportBuilder`, `PdfReportBuilder`), In/Print Preview |
| Ch.9 Triển khai/Log/API | Publish self-contained win-x64 (lệnh mục 5), Serilog ghi log file theo ngày + global exception handler, gọi REST ngoài bằng HttpClient (Gemini) và cổng VNPay Sandbox |

## 9. Kiểm thử

```powershell
dotnet test Pipe_Hub.slnx
```

Kết quả hiện tại: **67/67 test pass**. Các test dịch vụ nằm trong
`Pipe_Hub.Tests/Services` (Auth, Review — gồm vote và gắn cờ Tích cực, Order, Category,
Report, CSV Import/Export) dùng SQLite in-memory + NSubstitute, không cần SQL Server thật.

## 10. Điểm cần người đánh giá lưu ý

- `ChatForm` (Trợ lý ảo) giữ nguyên nền trắng mặc định, chưa theo theme tối dùng chung;
  một số ComboBox/DateTimePicker vẫn hiện nền trắng của Windows.
- Cột Thể loại ở Cửa hàng/Tìm kiếm đang trống với game Steam (genre quan hệ chưa gắn
  cho catalogue seed; tags Steam được dùng ở sidebar Trang chủ cửa hàng).
- Một số trang dữ liệu trống trong ảnh chụp vì dữ liệu seed chưa phủ hết:
  Thông báo, Lịch sử Email, Builds/Keys/Achievements của game Steam, báo cáo trong
  khoảng 30 ngày mặc định; biểu đồ Dashboard chưa có số liệu kỳ hiện tại trong ảnh.
- Trang Ví: hàng lịch sử đầu bị khối số dư che nửa khi chụp ở độ phân giải hiện tại.
- Chưa port đa ngôn ngữ (`.resx`) và ảnh mã QR VietQR chỉ hiển thị ở bản web
  Pipe_Web (desktop tạo đơn Pending và ghi số tiền cần chuyển vào kết quả/lịch sử đơn).

## 11. File nên xem đầu tiên

1. `Pipe_Hub.UI/Program.cs` — khởi tạo Serilog + DI + Migrate/Seed + chạy LoginForm.
2. `Pipe_Hub.UI/Forms/Main/MainForm.cs` — điều hướng một trang, tự mở trang mặc định theo vai trò.
3. `Pipe_Hub.BLL/Extensions/ServiceCollectionExtensions.cs` — đăng ký toàn bộ service.
4. `Pipe_Hub.BLL/Services/` — `CartService`, `SupportService`, `FrostyAiService`,
   `SearchService`, `ReviewService`, `OrderService`, `WalletService`.
5. `Pipe_Hub.DAL/Data/DbSeeder.cs` — seed gốc + khối Steam (149 game, ~2.210 review).
6. `Pipe_Hub.UI/Helpers/FrostyTheme.cs`, `Controls/SteamGameCard.cs`,
   `Forms/Player/StorefrontForm.cs`, `Forms/Player/TrailerForm.cs` — giao diện kiểu Steam.
7. `pics/STRUCTURE.md` — mô tả cấu trúc từng trang kèm ảnh trong `pics/player|admin|publisher`.
8. `docs/Port_Web_to_WinForms_FeatureMatrix.md` — bảng đối chiếu tính năng Web ↔ WinForms.
