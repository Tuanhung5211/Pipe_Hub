# Phát hành và cài đặt game trong Pipe Hub

## Chuẩn bị

Dùng ba tài khoản Publisher, Admin và Player trên cùng cơ sở dữ liệu. Khi khởi động, ứng dụng áp dụng các migration `GamePackages` và `PackageReviewsAndSchedules`. Không cần chép bộ cài vào thư mục ảnh hay thư mục chạy ứng dụng.

Cấu hình mặc định dùng LocalDB của người dùng Windows. Khi trình diễn trên một máy, đăng xuất rồi đổi tài khoản bên trong Pipe Hub. Nếu chạy trên nhiều máy, các máy cần kết nối cùng cơ sở dữ liệu SQL Server đã được quản trị viên cấu hình. Mô hình đồ án truy cập SQL trực tiếp. Kiểm tra quyền trong ứng dụng không thay thế phân quyền phía máy chủ khi triển khai công khai.

## Nhà phát hành

1. Mở **Phát hành**, chọn game hoặc bấm **Thêm game**.
2. Chọn **Tạo bản nháp**, nhập phiên bản và ghi chú. Chọn **Stable** để phát hành chính thức hoặc **Beta** để giữ nội bộ.
3. Bấm **Chọn tệp** rồi **Lưu nháp**. Cột **Bộ cài** cho biết loại và dung lượng tệp đã lưu. Khi sửa bản nháp, giữ nguyên trường này để dùng tiếp tệp cũ hoặc chọn tệp khác để thay thế.
4. Nếu game chưa được duyệt, bấm **Gửi duyệt game**. Sau khi Admin duyệt game, bấm **Làm mới**, chọn bản Stable có tệp và bấm **Gửi duyệt bộ cài**. Admin mở **Bộ cài**, xem ghi chú, tên tệp, dung lượng và SHA-256. Khi duyệt, hệ thống đọc lại các khối để kiểm tra tính toàn vẹn. Nếu từ chối, Admin nhập lý do. Sửa bản đã duyệt sẽ yêu cầu duyệt lại.
5. Sau khi được duyệt, Publisher chọn **Phát hành** hoặc **Hẹn giờ** theo giờ máy. Có thể hủy lịch trước khi hệ thống xử lý. Pipe Hub kiểm tra lịch khi đăng nhập và mỗi phút trong phiên. Nếu đóng ứng dụng, lịch trễ sẽ chạy trong phiên tiếp theo. Với game trả phí, cần có mã trong kho để người chơi mới mua được.
6. Để cập nhật, tạo phiên bản mới với bộ cài đầy đủ. Bản chỉ đăng ghi chú không thay bộ cài đang cung cấp.

Mỗi bộ cài tối đa 1 GiB. ZIP cần chứa game chạy trực tiếp trên Windows, tối đa 30.000 mục và 4 GiB sau giải nén. Nếu có nhiều tệp EXE, đặt tệp chạy chính là `game.exe` tại thư mục gốc. Tránh đóng gói tệp lưu cá nhân, đường dẫn tuyệt đối, liên kết hoặc ZIP mã hóa. Bộ cài EXE và MSI chạy theo trình hướng dẫn của nhà phát hành.

## Người chơi

1. Mua hoặc nhận game miễn phí để có đơn hoàn tất. Vào **Thư viện** và chọn game.
2. Bấm **Tải về** để lưu riêng hoặc **Cài đặt** để tải và cài. Chỉ xác nhận bộ cài từ nhà phát hành đáng tin cậy. SHA-256 kiểm tra tính toàn vẹn dữ liệu, không đảm bảo phần mềm an toàn.
3. Với ZIP, Pipe Hub tự giải nén vào thư mục mới. Với EXE và MSI, hoàn thành trình cài đặt Windows rồi chọn tệp EXE dùng để chơi. Nút **Chơi** mở tệp đã đăng ký.
4. Sau khi có phiên bản mới, chọn lại game hoặc bấm **Làm mới**. Bấm **Cập nhật** để thay bản đang dùng hoặc **Chơi bản cũ** để cập nhật sau. Đóng game trước khi cài lại hoặc cập nhật.
5. **Mở thư mục** giúp xem các tệp trên máy. Nếu tệp tải về lỗi, chọn **Tải lại**. Nếu tệp chạy bị thay đổi, chọn **Cài lại**.

## Quản lý cài đặt

Mở **Thư viện → game → Quản lý cài đặt**. Chọn ổ hoặc thư mục trước khi cài ZIP. Đường dẫn này áp dụng cho lần cài tiếp theo. Bộ cài tải về vẫn dùng ổ chứa LocalAppData. Màn hình hiển thị dung lượng trống của ổ đích, tổng các tệp ZIP đã cài do Pipe Hub quản lý và dung lượng bộ cài đã tải.

- **Kiểm tra và sửa** đối chiếu mã băm từng tệp của phiên bản đang dùng. Tệp sai được sao lưu trước khi thay thế. Nếu đã dọn bộ cài, hệ thống lấy lại đúng gói từ cơ sở dữ liệu.
- **Dọn bộ cài** giải phóng các gói đã tải của game này. **Gỡ cài đặt** xóa các tệp ZIP đã đăng ký còn khớp bản gốc trong mọi phiên bản, giữ tệp cá nhân và tệp đã sửa. Với game cài qua Windows, dùng **Gỡ qua Windows** rồi xóa liên kết sau khi gỡ.
- **Tự động cập nhật** mặc định tắt. Với game ZIP đã cài bằng phiên bản Pipe Hub mới, bật tùy chọn để kiểm tra khi đăng nhập và mỗi phút. Hệ thống bỏ qua game đang chơi, lượt đang tạm dừng và bộ cài EXE/MSI. Gỡ game hoặc đăng ký bản cài Windows sẽ tắt tùy chọn này và giữ đường dẫn cài ZIP. Lỗi tải cần bấm **Thử lại**. Với game ZIP cài trước khi có chỉ mục tệp, cài lại để tạo chỉ mục.

## Hàng đợi tải xuống

- Mở **Tải xuống** ở thanh trạng thái hoặc nhấn **Ctrl+J**. Chọn một dòng để tạm dừng, tiếp tục, thử lại hoặc mở đúng game trong Thư viện. Các lượt tải chạy lần lượt. Tốc độ trung bình và thời gian còn lại là ước tính trong lúc tải, gói nhỏ có thể kết thúc trước khi xuất hiện số liệu.
- Khi chuyển trang, ứng dụng vẫn tải tệp trong phiên đăng nhập. Nếu đã rời game trước khi tải xong, quay lại Thư viện để bấm **Cài đặt** hoặc **Cập nhật**.
- Bấm **Tạm dừng** để nhường lượt cho game khác. Sau khi đăng nhập lại, bấm **Tiếp tục** để dùng lại các khối đã lưu của cùng phiên bản. Một khối đủ có kích thước 1 MiB, riêng khối cuối có thể nhỏ hơn.
- Để bỏ phần tải dở, tạm dừng rồi chọn **Hủy tải**. Tệp đang cài và bộ cài đã tải xong được giữ nguyên. Nếu kiểm tra SHA-256 thất bại, dữ liệu lỗi bị loại bỏ và **Thử lại** sẽ tải từ đầu.

## Kịch bản trình diễn Orbit Dash

1. Publisher tạo game miễn phí **Orbit Dash**. Dùng hai gói trong [thư mục demo](../tools/OrbitDemo). Có thể dựng lại bằng [Build.ps1](../tools/OrbitDemo/Build.ps1) trên Windows có trình biên dịch .NET Framework 4.x.
2. Duyệt game và bộ cài **1.0.0**, phát hành ngay. Player nhận game, chọn thư mục, cài đặt rồi bật tự động cập nhật. Bấm Space để bắt đầu, bấm trúng hai mục tiêu liên tiếp được 20 điểm.
3. Gửi gói **1.1.0** cho Admin duyệt rồi đặt lịch. Trở lại tài khoản Player, đóng game, đợi đến thời điểm phát hành và chu kỳ kiểm tra tiếp theo. Chế độ Combo thưởng 30 điểm sau hai lần bấm trúng liên tiếp. Trò chơi không yêu cầu mạng.
4. Thử dọn bộ cài, kiểm tra và sửa, sau đó gỡ trò chơi. Tệp được khôi phục từ bộ cài lúc kiểm tra chỉ khi bị thiếu hoặc khác bản gốc.

## Lưu trữ và giới hạn

- Dữ liệu tải và thông tin bản cài nằm trong `%LOCALAPPDATA%\PipeHub\Library`, tách theo cơ sở dữ liệu, tài khoản và game. Đóng ứng dụng sẽ dừng hàng đợi. Khi đang giải nén ZIP, hãy ở lại trang trò chơi đến khi cài xong. Nếu rời trang, ứng dụng dừng giải nén và giữ bộ cài.
- Cập nhật tải trọn gói. Với ZIP, ứng dụng giữ thư mục cũ và chỉ chuyển bản sau khi kiểm tra thành công. Không tự động chuyển dữ liệu lưu giữa hai thư mục. Cần tính cả dung lượng bản cũ, gói tải và bản mới.
- Với EXE và MSI, trình cài đặt của nhà phát hành quản lý vị trí cài, dữ liệu lưu và khả năng hoàn tác. Nếu trình cài đặt tự chuyển sang tiến trình khác, hãy chờ cài xong trước khi chọn tệp chơi.
- Game mẫu chưa có bộ cài vẫn giữ chức năng ghi thời gian chơi của đồ án. Pipe Hub không cung cấp sẵn bản cài các game thương mại.
