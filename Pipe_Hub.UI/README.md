# Tìm chỗ sửa giao diện Pipe Hub

**Mới đọc dự án?** Mở [Hướng dẫn đọc mã nguồn và tra cứu tệp](HUONG_DAN_DOC_CODE.html) bằng trình duyệt. Bắt đầu ở mục 04 để lần theo nút “Thêm vào giỏ” hoặc mục 08 để tìm tệp theo tên chức năng, vai trò và tên hàm. Hướng dẫn dùng được ngoại tuyến.

Trong **Solution Explorer**, mở thư mục `Forms`, chọn vai trò rồi bấm mũi tên cạnh tên Form. Các tệp con có cùng tên đầu và cùng khai báo `partial class` nên dùng chung biến, nút và hàm của một màn hình. Nhấn **F12** trên tên hàm để chuyển tới phần xử lý.

## Thêm nút hoặc mở trang

- **Menu và tab chính** nằm trong [MainForm.Commands.cs](Forms/Main/MainForm.Commands.cs). Chọn nhóm Player, Publisher hoặc Admin. Publisher dùng cả nhóm Player.
- **Nút của một bảng** thường được thêm trong hàm khởi tạo của Form kế thừa [BaseCrudForm](Forms/Base/BaseCrudForm.cs). Xem [ví dụ thêm nút và tạo thanh tác vụ](THANH_TAC_VU.md).
- **Đăng ký màn hình** tại [FormRegistration.cs](FormRegistration.cs). Với trang nhận tham số như mã game, xem thêm [DesktopWorkspace.CreatePage](Forms/Main/DesktopWorkspace.cs).
- **Màu và phông chữ** nằm trong [FrostyTheme.cs](Helpers/FrostyTheme.cs). Cách áp dụng cho nút, ô nhập và bảng nằm trong [FrostyTheme.Controls.cs](Helpers/FrostyTheme.Controls.cs).

## Sửa theo màn hình

| Màn hình | Tệp và hàm nên mở trước |
|---|---|
| Trang chủ | [InitializeComponents](Forms/Player/StorefrontForm.cs) ghép các phần theo thứ tự. Sửa [thanh tìm kiếm](Forms/Player/StorefrontForm.StoreBar.cs), [game nổi bật](Forms/Player/StorefrontForm.Hero.cs), [ưu đãi và gợi ý](Forms/Player/StorefrontForm.Offers.cs) hoặc [vị trí từng khối](Forms/Player/StorefrontForm.Layout.cs). |
| Tìm kiếm và khám phá | [BuildFilterRail](Forms/Player/SearchForm.Layout.cs) và [BuildFilters](Forms/Player/ExploreForm.Layout.cs) dựng bộ lọc. Điều kiện lọc nằm trong [ApplySearch](Forms/Player/SearchForm.cs) và [BuildCards](Forms/Player/ExploreForm.cs). |
| Chi tiết game | [BuildGameActions](Forms/Player/GameDetailForm.Layout.cs) tạo các nút. [Actions](Forms/Player/GameDetailForm.Actions.cs) xử lý khi bấm, [Sizing](Forms/Player/GameDetailForm.Sizing.cs) căn vị trí, [Media](Forms/Player/GameDetailForm.Media.cs) quản lý ảnh và trailer. |
| Thư viện | [BuildToolbar](Forms/Player/LibraryForm.Layout.cs) dựng thanh công cụ. [Game](Forms/Player/LibraryForm.Game.cs) dựng trang game đã chọn, [Packages](Forms/Player/LibraryForm.Packages.cs) xử lý cài đặt. |
| Tải xuống (Ctrl+J) | [DownloadsForm](Forms/Player/DownloadsForm.cs) hiển thị bảng và game đang chọn. [DownloadQueue](Forms/Player/DownloadQueue.cs) xử lý hàng đợi, tạm dừng, tiếp tục và hủy tải. |
| Chợ, giỏ hàng và yêu thích | [Chợ](Forms/Player/MarketForm.cs) chứa các thao tác, [Rows](Forms/Player/MarketForm.Rows.cs) hiển thị dữ liệu. Các nút mua, xóa và mở trang nằm ở [Giỏ hàng](Forms/Player/CartForm.Actions.cs) và [Yêu thích](Forms/Player/WishlistForm.Actions.cs). |
| Quản lý danh mục | [BuildTabs](Forms/Admin/CategoryForm.cs) khai báo dữ liệu và thao tác của từng tab. [BuildEditor](Forms/Admin/CategoryForm.Layout.cs) dựng các ô nhập và nút chung. |
| Quản lý game | [GameManagementForm](Forms/Publisher/GameManagementForm.cs) chứa thanh tác vụ. [Table](Forms/Publisher/GameManagementForm.Table.cs) xử lý cột, bộ lọc và trạng thái nút. |
| Thêm hoặc sửa game | [GameEditForm](Forms/Publisher/GameEditForm.cs) ghép các khối và lưu dữ liệu. Mở [Media](Forms/Publisher/GameEditForm.Media.cs) để sửa ảnh, [Details](Forms/Publisher/GameEditForm.Details.cs) để sửa giá và mô tả, [Requirements](Forms/Publisher/GameEditForm.Requirements.cs) để sửa cấu hình. |
| Hỗ trợ | [BuildToolbar](Forms/Shared/SupportForm.Layout.cs) tạo thanh lệnh, [BuildAdminActions](Forms/Shared/SupportForm.Layout.cs) tạo nút riêng cho Admin. Hộp tạo yêu cầu nằm trong [Request](Forms/Shared/SupportForm.Request.cs). |

## Lần theo Thư viện và Tải xuống

1. [OnRefreshClickedAsync](Forms/Player/LibraryForm.cs) nạp thư viện và khôi phục game theo mã. Mở trực tiếp một game sẽ bỏ qua bước dựng kệ ảnh. [ShowHome](Forms/Player/LibraryForm.Game.cs) gọi [BuildHome](Forms/Player/LibraryForm.Shelves.cs) khi quay lại trang chủ thư viện.
2. [SelectGameAsync](Forms/Player/LibraryForm.Game.cs) dùng lại tác vụ đang chạy nếu bấm liên tiếp cùng game. `LoadGamePageAsync` tăng `_selectionVersion` để bỏ qua kết quả cũ khi chuyển game. Danh sách định nghĩa thành tựu được lưu theo mã game đến lần làm mới tiếp theo.
3. [LoadPackageAsync](Forms/Player/LibraryForm.Packages.cs) kiểm tra bộ cài. Nếu đọc lỗi, chọn lại game hoặc bấm F5 để thử lại. F5 được bỏ qua khi Thư viện đang chờ tải hoặc cài để tránh hủy thao tác.
4. [RefreshDownloadsAsync](Forms/Player/DownloadsForm.cs) kiểm tra từng game khi mở Tải xuống hoặc nhấn F5. Nếu có game bị lỗi, dòng tổng kết báo số game chưa kiểm tra được. `Changed` thêm dòng mới hoặc cập nhật tiến độ theo lượt tải. `Details` hiển thị game ở ô đang chọn.
5. [DiscardAsync](Forms/Player/DownloadQueue.cs) khóa lượt tải trong lúc xóa phần tải dở. Nếu xóa thất bại, lượt tải trở về trạng thái trước đó. `Restore` tính phần trăm từ số byte có thể tiếp tục trên máy.

## Lần theo dữ liệu của cửa hàng và tìm kiếm

- **Số Yêu thích và Giỏ hàng** — [BuildPersonalRailsAsync](Forms/Player/StorefrontForm.Offers.cs) đọc Yêu thích một lần để cập nhật số đếm, ưu đãi và gợi ý. [LoadCartCountAsync](Forms/Player/StorefrontForm.StoreBar.cs) chỉ đọc giỏ hàng. Khi thêm game ở thẻ ưu đãi, chỉ số giỏ cần tải lại.
- **Game nổi bật** — [LoadGamesAsync](Forms/Player/StorefrontForm.cs) tính thứ hạng và xóa bộ nhớ đệm đánh giá khi nạp lại danh sách. [LoadHeroBadgeAsync](Forms/Player/StorefrontForm.Hero.cs) ưu tiên số liệu Steam có sẵn. Nếu cần đọc đánh giá mẫu, kết quả được giữ lại để dùng khi quay lại game đó. [ImageCache.LoadIntoAsync](Controls/ImageCache.cs) bỏ qua ảnh về trễ khi người dùng đã chuyển sang game khác.
- **Kết quả tìm kiếm và Bán chạy nhất** — [ShowResults](Forms/Player/SearchForm.cs) gọi `RenderRows` cho danh sách ảnh và `BindTable` cho bảng. Đổi chế độ giữ lại bảng đã sắp xếp đến khi kết quả thay đổi. `SelectTableRow` tìm theo mã game, chọn dòng đầu nếu mã cũ không còn. `CaptureView` lưu từ khóa đang gõ khi bấm F5 hoặc rời trang.
- **Lọc giá** — [ApplyPriceFilter](Forms/Player/SearchForm.Layout.cs) xử lý cả thanh kéo và danh sách giá. Chọn “Miễn phí” sẽ bỏ chọn và khóa “Ẩn game miễn phí”. Chọn mức khác để mở lại. Điều kiện so sánh giá ở [StoreSearch.Find](Helpers/StoreSearch.cs).
