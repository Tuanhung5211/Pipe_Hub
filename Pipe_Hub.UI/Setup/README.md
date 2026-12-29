# Pipe Hub Demo cho Windows x64

Chọn một trong hai tệp và chạy bằng tài khoản Windows sẽ dùng phần mềm.

| Tệp | Cách cài |
|---|---|
| `publish/PipeHub_Setup_Online.exe` | Bản nhẹ, đã kèm .NET 10. Chỉ tải các thành phần Microsoft còn thiếu hoặc cần nâng cấp. |
| `publish/PipeHub_Setup.exe` | Bản ngoại tuyến, đã kèm .NET 10 và cả ba bộ cài phụ thuộc. Dùng khi không có mạng. |

Trang **Sẵn sàng cài đặt** cho biết máy đã có Visual C++ x64, SQL Server Express LocalDB và WebView2 hay chưa. Bản nhẹ kiểm tra SHA-256 của hai tệp Visual C++ và LocalDB trước khi chạy. Trình hỗ trợ WebView2 đi kèm sẽ tải môi trường chạy từ Microsoft khi cần. Nếu kết nối bị gián đoạn, kiểm tra mạng rồi thử lại hoặc dùng bản ngoại tuyến.

Khi Windows yêu cầu quyền quản trị để cài thành phần hệ thống, kiểm tra tên nhà phát hành Microsoft. Nếu cần khởi động lại, hãy làm theo thông báo trước khi mở Pipe Hub.

Ứng dụng khởi tạo `PipeHubDemoDb` trên LocalDB của người dùng ở lần mở đầu tiên. Bản này không chứa dữ liệu từ `PipeHubDb`. Gỡ cài đặt ứng dụng không xóa cơ sở dữ liệu. Cần mạng cho trailer và các dịch vụ trực tuyến.

## Thử nhanh trên cơ sở dữ liệu demo mới

Dùng các tài khoản mẫu `player1`, `publisher1` và `admin` với mật khẩu ban đầu `123456`. Chỉ dùng cho bài trình diễn trên máy cá nhân.

1. Đăng nhập `player1`, vào Thư viện, chọn một game đã sở hữu, mở **Vật phẩm** và xác nhận mua bằng ví. Kiểm tra số lượng trong cột **Đã có** và số dư.
2. Với `publisher1`, mở **Game của tôi**, chọn game thuộc tài khoản và mở **Vật phẩm** để thêm, sửa hoặc ngừng bán. Trong menu **Báo cáo**, chọn **Tổng quan và doanh thu** để xem doanh số của game mình phát hành.
3. Với `admin`, vào **Tổng quan** để xem doanh thu toàn hệ thống. Chọn khoảng ngày rồi bấm **Tìm kiếm**. Ba số doanh thu đầu trang, danh sách và tệp xuất dùng cùng bộ lọc. Biểu đồ theo tháng dùng tối đa 12 tháng gần nhất có giao dịch. Nút đối chiếu EF và ADO kiểm tra dữ liệu theo tháng. **Quản lý game** có biểu đồ thể loại. **Quản trị → Duyệt bộ cài** vẫn dùng để xét duyệt phiên bản.
4. Để thử mua game bằng QR, sử dụng nút **Giả lập thanh toán** trong hộp thoại VietQR. **Không chuyển tiền thật.** QR là mã nhận tiền thật của người cung cấp. Bản demo không kết nối ngân hàng để xác nhận chuyển khoản. Không chia sẻ bộ cài rộng rãi nếu không muốn chia sẻ mã này.

Hai gói thử game trong bản nhẹ nằm ở `Demo\Snake` bên trong thư mục cài đặt. Khi dùng cơ sở dữ liệu mới, nhà phát hành cần tạo game và tải gói lên để quản trị viên duyệt.

## Đóng gói lại

Mở PowerShell 7 tại thư mục solution trên Windows x64 có .NET 10 SDK và chạy lệnh dưới đây với ảnh chỉ chứa ký hiệu QR.

```powershell
# Bản nhẹ
./Pipe_Hub.UI/Setup/Build-Setup.ps1 -Online -QrFile 'C:\DuLieuRieng\qr.png'

# Bản ngoại tuyến
./Pipe_Hub.UI/Setup/Build-Setup.ps1 -QrFile 'C:\DuLieuRieng\qr.png'
```

Lần đầu cần mạng để tải các thành phần đóng gói chưa được lưu đệm. Ảnh QR cá nhân, trình biên dịch và các thành phần cài đặt được giữ ngoài mã nguồn. Nếu dùng tùy chọn mặc định, đặt ảnh ở `Pipe_Hub.UI/obj/PipeSetup/cache/demo-qr.png`. Sau khi dọn thư mục obj cần cung cấp lại ảnh. Bản cài chưa ký số.
