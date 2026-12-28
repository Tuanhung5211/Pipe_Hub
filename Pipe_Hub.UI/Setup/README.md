# Pipe Hub Demo cho Windows x64

Chạy `publish/PipeHub_Setup.exe` bằng tài khoản Windows sẽ dùng phần mềm. Bản cài bao gồm .NET, Visual C++ x64, SQL Server Express LocalDB và WebView2. Nếu thiếu thành phần hệ thống, làm theo cửa sổ cài đặt và yêu cầu cấp quyền của Windows. Khi được nhắc khởi động lại, hãy khởi động lại trước khi mở Pipe Hub.

Ứng dụng khởi tạo `PipeHubDemoDb` trên LocalDB của người dùng ở lần mở đầu tiên. Bản này không chứa dữ liệu từ `PipeHubDb`. Gỡ cài đặt ứng dụng không xóa cơ sở dữ liệu. Cần mạng cho trailer và các dịch vụ trực tuyến.

## Thử nhanh trên cơ sở dữ liệu demo mới

Dùng các tài khoản mẫu `player1`, `publisher1` và `admin` với mật khẩu ban đầu `123456`. Chỉ dùng cho bài trình diễn trên máy cá nhân.

1. Đăng nhập `player1`, vào Thư viện, chọn một game đã sở hữu, mở **Vật phẩm** và xác nhận mua bằng ví. Kiểm tra số lượng trong cột **Đã có** và số dư.
2. Với `publisher1`, mở **Game của tôi**, chọn game thuộc tài khoản và mở **Vật phẩm** để thêm, sửa hoặc ngừng bán. Trong menu **Báo cáo**, chọn **Tổng quan và doanh thu** để xem doanh số của game mình phát hành.
3. Với `admin`, vào **Tổng quan** để xem doanh thu toàn hệ thống. Chọn khoảng ngày rồi bấm **Tìm kiếm**. Ba số doanh thu đầu trang, danh sách và tệp xuất dùng cùng bộ lọc. Biểu đồ theo tháng dùng tối đa 12 tháng gần nhất có giao dịch. Nút đối chiếu EF và ADO kiểm tra dữ liệu theo tháng. **Quản lý game** có biểu đồ thể loại. **Quản trị → Duyệt bộ cài** vẫn dùng để xét duyệt phiên bản.
4. Để thử mua game bằng QR, sử dụng nút **Giả lập thanh toán** trong hộp thoại VietQR. **Không chuyển tiền thật.** QR là mã nhận tiền thật của người cung cấp. Bản demo không kết nối ngân hàng để xác nhận chuyển khoản. Không chia sẻ bộ cài rộng rãi nếu không muốn chia sẻ mã này.

## Đóng gói lại

Mở PowerShell 7 tại thư mục solution trên Windows x64 có .NET 10 SDK và chạy lệnh dưới đây với ảnh chỉ chứa ký hiệu QR.

```powershell
./Pipe_Hub.UI/Setup/Build-Setup.ps1 -QrFile 'C:\DuLieuRieng\qr.png'
```

Lần đầu cần mạng để tải các thành phần đóng gói chưa được lưu đệm. Ảnh QR cá nhân, trình biên dịch và các thành phần cài đặt được giữ ngoài mã nguồn. Nếu dùng tùy chọn mặc định, đặt ảnh ở `Pipe_Hub.UI/obj/PipeSetup/cache/demo-qr.png`. Sau khi dọn thư mục obj cần cung cấp lại ảnh. Bản cài chưa ký số.
