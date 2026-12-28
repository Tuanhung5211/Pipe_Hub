# Rắn săn mồi

Game WinForms độc lập cho Windows có .NET Framework 4.8. Không cần mạng khi chơi.

- Dùng phím mũi tên hoặc WASD để di chuyển. Ăn táo đỏ được 10 điểm. Tránh tường và thân rắn.
- Space bắt đầu, tạm dừng hoặc tiếp tục. R bắt đầu lại. Esc thoát.
- Rắn tự dừng khi chuyển sang cửa sổ khác. Kỷ lục lưu tại `%LocalAppData%\PipeHub\Snake\best.txt` và được giữ lại khi cập nhật.

## Thử trong Pipe Hub

Trong cửa hàng dùng PipeHubDb, tìm **Rắn săn mồi** rồi chọn **Nhận game**. Mở **Thư viện → Rắn săn mồi → Cài đặt → Chơi**. Phiên bản nằm ở góc trái trong game.

Để thử cập nhật, đóng game. Trong tài khoản `publisher1`, mở **Game của tôi → Rắn săn mồi → Phát hành**. Tạo phiên bản Stable `1.1.0` với tệp [Snake-1.1.0.zip](Snake-1.1.0.zip), ghi chú “Thêm táo vàng sau mỗi bốn quả táo đỏ” và gửi duyệt. Admin duyệt trong **Quản trị → Duyệt bộ cài**. Publisher phát hành rồi người chơi làm mới Thư viện và chọn **Cập nhật**. Ở bản 1.1.0 mỗi quả thứ năm là táo vàng, được 30 điểm.

## Build và kiểm thử

Mở PowerShell tại thư mục này và chạy `./Build.ps1`. Script dùng trình biên dịch .NET Framework của Windows, lấy màu và phông chữ từ FrostyTheme rồi kiểm thử logic của cả hai phiên bản. Mỗi tệp ZIP chứa một tệp Snake.exe tại thư mục gốc, có thể tải lên trực tiếp. Chạy lại script chỉ tạo tệp trên máy, không sửa dữ liệu trong cửa hàng.
