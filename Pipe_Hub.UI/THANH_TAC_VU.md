# Thêm menu và thanh tác vụ trong Pipe Hub

| Muốn sửa | Mở tệp |
|---|---|
| Menu, phím tắt, tab của từng vai trò | [MainForm.Commands.cs](Forms/Main/MainForm.Commands.cs) |
| Logo, vị trí các nút, ví, tab đang chọn | [MainForm.Navigation.cs](Forms/Main/MainForm.Navigation.cs) |
| Mở trang và truyền mã game, đơn hàng hoặc bộ lọc | [MainForm.Pages.cs](Forms/Main/MainForm.Pages.cs) |
| Nút dùng chung trên các trang danh sách | [BaseCrudForm.cs](Forms/Base/BaseCrudForm.cs) |
| Thanh tác vụ cho một Form độc lập | [ActionToolStrip.cs](Controls/ActionToolStrip.cs) |

## Thêm nút vào một trang danh sách

Trong hàm khởi tạo của trang kế thừa `BaseCrudForm`, gọi hàm thêm nút sau khi đã gán các dịch vụ. Ví dụ sau tạo nút xóa bộ lọc và nút tải lại dữ liệu.

```csharp
AddAction("Xóa từ khóa", () => _txtSearch.Clear());
AddAsyncAction("Tải lại", OnRefreshClickedAsync);
```

Hai nút nằm sau nhóm Thêm, Sửa, Xóa. Trang đã có sẵn Làm mới (F5) và Tìm kiếm (Ctrl+F), nên chỉ cần thêm thao tác còn thiếu. Nếu muốn thêm cho **mọi** trang danh sách, sửa `InitializeToolbar()` trong `BaseCrudForm`.

Với nút cần bật hoặc tắt theo dòng được chọn, lưu kết quả trả về.

```csharp
var details = AddAction("Chi tiết", OnEditClicked);
details.Enabled = _grid.CurrentRow != null;
_grid.SelectionChanged += (_, _) => details.Enabled = _grid.CurrentRow != null;
```

Nếu đã có các nút riêng, dùng `AddActions(nutA, nutB)`. Để đổi vị trí, dùng `_toolStrip.InsertBefore(_btnRefresh, nutA)` hoặc `_toolStrip.InsertAfter(_btnRefresh, nutB)` ngay từ lúc thêm. Mỗi nút chỉ thêm một lần. Xem ví dụ trong [GameManagementForm.cs](Forms/Publisher/GameManagementForm.cs).

## Tạo thanh mới trên Form độc lập

Thêm `using Pipe_Hub.UI.Controls;` và `using Pipe_Hub.UI.Helpers;`. Ví dụ tối giản trong hàm khởi tạo của một Form có thể đóng riêng.

```csharp
var bar = new ActionToolStrip();
bar.AddButton("In thử", () => MessageBox.Show(this, "Đã bấm In thử"));
bar.AddSeparator();
bar.AddButton("Đóng", Close);
Controls.Add(bar);
Load += (_, _) => WorkspaceStyle.Toolbar(bar);
```

Dùng `bar.AddAsyncButton` khi hàm xử lý trả về `Task`. Để xem cách ghép bộ lọc và tìm kiếm, mở [SupportForm.cs](Forms/Shared/SupportForm.cs).

## Đưa trang lên menu hoặc thanh điều hướng

Chọn `BuildPlayerCommands`, `BuildPublisherCommands` hoặc `BuildAdminCommands`. Publisher dùng cả nhóm Người chơi và nhóm Nhà phát hành. Thứ tự các dòng quyết định thứ tự hiển thị. Ví dụ Chợ đã có sẵn trong nhóm Người chơi.

```csharp
AddPage<MarketForm>(player, "Chợ vật phẩm", Keys.Control | Keys.M);
AddTab<MarketForm>("CHỢ");
```

Chỉ cần dòng đầu nếu trang chỉ xuất hiện trong menu. Với trang mới, đăng ký Form trong [FormRegistration.cs](FormRegistration.cs) và chọn phím tắt chưa sử dụng. Nếu cần truyền tham số, xem lệnh Tìm kiếm game trong `BuildPlayerCommands`. Việc ẩn nút theo vai trò vẫn cần đi kèm kiểm tra quyền ở phần xử lý nghiệp vụ.
