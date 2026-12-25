# Pipe_Web → Pipe_Hub: Feature Matrix (UI-first port)

Nguyên tắc (đúng yêu cầu đồ án):
- **Giữ WinForms làm lõi**: `MainForm` MDI + `MenuStrip/ToolStrip/TabControl`, form chức năng là MDI child/UserControl. Không dùng ASP.NET/WebView2 làm giao diện chính.
- **Bố cục tương tự web, không copy HTML**: trên = thanh công cụ/tìm kiếm, giữa = nội dung/DataGridView, dưới = StatusStrip. Gọi là `ToolStrip`/`Panel`, không gọi là header/sidebar/footer.
- **Chức năng không đổi**: mọi thao tác trên web đều có nút/điều khiển tương ứng trong WinForms; chỉ đổi cơ chế kỹ thuật (HTTP → service call, WebGL → WMI).
- **Không đổi logic nghiệp vụ**: BLL/DAL là nơi duy nhất chứa xử lý.

## 1. Giao diện & điều hướng

| Web (`Pipe_Web\Main`) | WinForms (`Pipe_Hub.UI`) | Trạng thái | Ghi chú |
|---|---|---|---|
| Header 2 tầng, dropdown game | `MainForm` `MenuStrip` + `ToolStrip` | **Đã theme** | Giữ MDI, không dùng web header |
| Theme Steam (màu #171a21/#1b2838/#66c0f4/#beee11) | `Helpers/FrostyTheme.cs` | **Đã làm** | Palette + font + renderer dùng chung |
| Card game / badge giảm giá | `Controls/FrostyPanel`, `FrostyTitleLabel` | **Đã làm** | UserControl/Control WinForms |
| Nút primary/secondary | `Controls/FrostyButton` | **Đã làm** | Giữ nguyên sự kiện Click |
| Footer | `StatusStrip` | **Đã theme** | Đúng chuẩn desktop |
| Trang Search + filter/sort | `SearchForm` (MDI child) + `DataGridView` | **Đã port (UI)** | Web: `SearchController.cs`, `Views/Search/Index.cshtml`; tìm realtime debounce, lọc thể loại/giá/sale, sort |
| Hover card + xem trailer HLS | `SteamGameCard` zoom ảnh bìa 12% + đổ bóng khi hover; `StorefrontForm` phát trailer ngay trên thẻ bằng WebView2 dùng chung, fallback trình chiếu ảnh chụp local (Ken Burns) khi offline/thiếu runtime/lỗi HLS; nút Xem trailer ở chi tiết game | **Đã port** | Đã kiểm chứng bằng ảnh chụp: thẻ phát trailer thật khi có mạng, tự chuyển slideshow ảnh chụp local khi URL trailer hỏng |

## 2. Catalogue & review

| Web | WinForms | Trạng thái | Ghi chú |
|---|---|---|---|
| 149 game Steam + `SteamReviewCount` | `Game` entity + migration + seed | **Đã port (DAL)** | Web: `Data/SeedData/steam-samples.json`; migration `AddSteamSupportReviewVotes`, seed idempotent theo FrostyKey |
| 2.210 review, tối đa 20/game | `Review` seed + `ReviewPanel` | **Đã port (DAL)** | Web: `steam-reviews.json`, `DbSeeder.cs`; 20 reviewer ảo, cắt nội dung 900 ký tự |
| Review Tích cực / Không tích cực | `ReviewPanel` radio 👍/👎 (rating 5/1) | **Đã port (UI)** | Web: `Detail.cshtml`, `ReviewController.cs`; % tích cực hiển thị ở header |
| Vote helpful/funny | `ReviewVote` entity + `ReviewService.VoteAsync` + nút trong `ReviewPanel` | **Đã port** | Web: `ReviewController.VoteReview`; bấm lại hủy vote, đổi loại chuyển vote, không tự vote review mình |
| Trang chi tiết game | `GameDetailForm` (TabControl: Thông tin / Đánh giá) | **Đã theme** | Web: `HomeController.Frosty.cs`, `Detail.cshtml` |

## 3. Support

| Web | WinForms | Trạng thái | Ghi chú |
|---|---|---|---|
| `SupportTicket` 5 trạng thái, timeline | Entity + `SupportService` + `SupportForm` | **Đã port** | Web: `SupportTicket.cs`, `SupportController.cs` |
| Upload JPG/PNG/WebP ≤5MB | `OpenFileDialog` + `ErrorProvider` | **Đã port** | Web: antiforgery upload; validate extension + dung lượng ở UI |
| Notify khi reply | `INotificationService` | **Đã port** | Web: notification trong `SupportController`; ghi LogEntry action Notification |
| Quick refund | Admin form trong `SupportForm` + `QuickRefundAsync` | **Đã port** | Hoàn tiền thật: cộng ví + Transaction Refund, Order → Refunded, key → Revoked (thư viện tự mất game), ticket → Resolved |

## 4. AI & check cấu hình

| Web | WinForms | Trạng thái | Ghi chú |
|---|---|---|---|
| Frosty AI chat (Gemini + Local fallback) | `FrostyAiService` (IAiService + IChatService) + `ChatForm` | **Đã port** | Web: `Services/AiService.cs`; thiếu Gemini key/lỗi mạng → Local Rule Engine tiếng Việt |
| Tóm tắt review / check specs | Nút trong `GameDetailForm` / `AiSpecsForm` | **Đã port** | Web: `AiAssistantController.cs`; UI gọi `IAiService.CheckSpecsAsync` |
| Quét GPU/CPU/RAM (WebGL/WebGPU) | `Helpers/HardwareScanner.cs` (registry + kernel32) | **Đã port** | Đổi cơ chế, giữ chức năng "quét máy tôi"; phân biệt card rời/tích hợp |
| Option CPU/GPU/RAM hiện đại | `ComboBox` trong `AiSpecsForm` | **Đã port** | Web: RTX 50/RX 9000/Core Ultra, RAM tới 128 GB |

## 5. Giao dịch

| Web | WinForms | Trạng thái | Ghi chú |
|---|---|---|---|
| Giỏ hàng | `CartForm` + `DataGridView` | **Đã port** | Web: `CartController.cs`, `Home/Cart.cshtml`; lưu bền qua `ICartService`/`CartItem` |
| Checkout + VietQR + ví + split | `CheckoutForm` + `RadioButton` | **Đã port** | Web: `DatHang`, `cart-checkout.js`; ví hoàn tất ngay (cấp key qua `PurchaseAsync`), VietQR tạo đơn Pending qua `ICartService` (mã QR hiển thị ở bản web) |
| Thanh toán bằng ví | `OrderService.PurchaseAsync` | **Đã nối UI** | Web: `HomeController.Frosty.cs` |
| Hoàn tiền / hủy đơn | `OrderFulfillmentService.RefundAsync/CancelPendingAsync` | Có nền tảng | Đã test 51/51 ở web |
| Webhook/IPN | Bỏ (desktop không có HTTP endpoint) | Không port | Không ảnh hưởng chức năng người dùng |

## 6. Khác

| Web | WinForms | Trạng thái |
|---|---|---|
| Notification bell | Menu "Thông báo của tôi" → `MyNotificationsForm` | **Đã port (dạng menu)** | Web: chuông thông báo; desktop mở form danh sách qua `INotificationService.GetForUserAsync` |
| Profile + đổi mật khẩu | `ProfileForm` (đã có) | Có nền tảng |
| Wishlist | `WishlistForm` + nút ở `GameDetailForm` | **Đã port** | Qua `IWishlistService`; xem chi tiết/thêm giỏ/xóa ngay trong form |
| Đa ngôn ngữ | Resource `.resx` | Chưa port |

## 7. Đối chiếu rubric (phải giữ nguyên)

| Rubric | Pipe_Hub hiện có | Bị ảnh hưởng bởi port? |
|---|---|---|
| Ch.1–2 UI/BLL/DAL, OOP, LINQ, async | Đã có | Không |
| Ch.3 MDI, Controls, DataGridView, DPI | Đã có + theme mới | Không, tăng |
| Ch.4 Event, ErrorProvider, debounce, binding | Đã có (`DebounceTimer`, `SafeTextBox`) | Không |
| Ch.5 Import/Export CSV, ProgressBar | Đã có | Không |
| Ch.6 LiveCharts dashboard | Đã có | Không |
| Ch.7 EF Core + ADO.NET demo + Migrations | Đã có | Không |
| Ch.8 Excel/PDF + PrintPreview | Đã có | Không |
| Ch.9 Publish + Serilog + HttpClient REST | Đã có | Không |

## 8. Trạng thái hiện tại

Đã xong:
1. `docs/Port_Web_to_WinForms_FeatureMatrix.md` — file này.
2. `Pipe_Hub.UI/Helpers/FrostyTheme.cs` — palette, renderer, áp cho Form/MenuStrip/ToolStrip/StatusStrip/DataGridView/TabControl/Label/TextBox/Button.
3. `Pipe_Hub.UI/Controls/FrostyControls.cs` — `FrostyButton`, `FrostyPanel`, `FrostyTitleLabel`.
4. Áp theme: `MainForm`, mọi `BaseCrudForm` (bao gồm `StoreForm`), `GameDetailForm`, `LoginForm`, `ReviewPanel`.
5. DAL: entity/migration `AddSteamSupportReviewVotes`, seed 149 game + ~2.210 review + ticket/cart mẫu (`DbSeeder`).
6. BLL: `SupportService`, `FrostyAiService` (Gemini + local fallback), `SearchService`, `CartService`, `NotificationService` + đăng ký DI.
7. UI: `SearchForm` (ISearchService), `CartForm`/`CheckoutForm` (ICartService + PurchaseAsync cấp key), `AiSpecsForm` (IAiService + HardwareScanner), `SupportForm`, `MyNotificationsForm`, `TrailerForm`, `ReviewPanel` 2 lựa chọn Tích cực/Không tích cực.
8. Nâng cấp giao diện theo video redesign Steam (Juxtopposed) + Pipe_Web, đối chiếu với trang chủ Steam thật: nút/Panel gradient bo góc (GDI+), nền MDI gradient, `StorefrontForm` mở Maximized gồm hero key-art phủ kín + panel phải (tên/đánh giá/4 thumbnail/Xếp hạng/khối giá -% như Steam & Pipe_Web), dải ƯU ĐÃI ĐẶC BIỆT với badge giảm giá đè lên ảnh bìa, sidebar BỘ LỌC (thể loại từ cả Genre lẫn tags Steam/giá/giảm giá, không lặp danh mục ở giữa), lưới `SteamGameCard` bo góc với ảnh bìa thật (149 cover + 596 ảnh chụp đã nén copy từ Pipe_Web vào `Pipe_Hub.UI\images`), ô tìm kiếm rộng và được focus ngay khi mở trang, trailer HLS phát trong app bằng WebView2, thanh điều hướng phụ (Cửa hàng/Ưu đãi đặc biệt/Bán chạy nhất/Top Charts) kèm ô tìm kiếm lớn tự focus ngay khi mở trang, hero carousel tự xoay 6 giây với mũi tên ‹ › và dots điều hướng, khối giá ở panel phải gồm badge giảm giá + giá gốc gạch ngang + giá sale, hover lên thẻ game phát trailer HLS ngay trên ảnh bìa bằng một WebView2 dùng chung (đã kiểm chứng bằng ảnh chụp: thẻ Ys IX phát trailer khi di chuột), gợi ý tìm kiếm xổ xuống dưới ô search, số dư ví hiển thị trên StatusStrip của MainForm.

9. Điều hướng một trang lớn (MainForm): bỏ hẳn cửa sổ con MDI lơ lửng và thanh tab; mỗi mục menu mở form thay thế toàn bộ vùng nội dung (đóng + dispose form cũ và DI scope), tự mở Dashboard (Admin) / Game Management (Publisher) / Trang chủ cửa hàng (Player) ngay khi đăng nhập.

Còn lại (chưa port / khác biệt có chủ đích):
- Đa ngôn ngữ `.resx`.
- Ảnh QR VietQR chỉ hiển thị ở bản web (desktop tạo đơn Pending, ghi số tiền cần chuyển vào kết quả + lịch sử đơn).
- Trailer HLS của Steam được mở bằng trình duyệt mặc định từ `TrailerForm` (WinForms thuần không phát HLS trực tiếp).
- Đã đồng bộ ở đợt này: vote review, wishlist, trailer URL end-to-end (entity→DTO→chi tiết game), hoàn tiền thật, lọc review đã xóa trong ReviewService, cột lượt đánh giá Steam ở cửa hàng.
