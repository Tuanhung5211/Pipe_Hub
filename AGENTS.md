# AGENTS.md — Quy tắc làm giao diện Pipe_Hub giống Steam client

Ghi chú cho AI agent (và người đọc code) khi sửa giao diện. Đọc kèm
`docs/STEAM_UI_GUIDE.md` (lộ trình T1–T8 và trạng thái từng task).

## Ràng buộc đồ án (bắt buộc giữ)

- Yêu cầu đồ án: WinForms, điều hướng bằng MenuStrip/ToolStrip/TabControl,
  Form con hoặc UserControl, tìm kiếm/lọc/sắp xếp bằng DataGridView,
  không dùng bố cục kiểu website (header/sidebar/footer).
- Vì vậy "giống Steam client" có giới hạn:
  - Giữ MenuStrip, chỉ làm cho nó chìm vào nền (cùng màu thanh điều hướng).
  - Không viết lại UI bằng HTML/WebView2. WebView2 chỉ dùng cho trailer.
  - Không xóa DataGridView. Trang Tìm kiếm có nút chuyển Danh sách ảnh / Bảng.
  - Admin và Publisher giữ kiểu quản trị, chỉ đồng bộ theme.
- Câu hỏi mở cần hỏi giảng viên: thanh nav kiểu Steam và bộ lọc bên trái
  (sidebar) có bị coi là "kiểu website" không? Chưa có câu trả lời thì giữ
  nguyên hiện trạng, không tự ý bỏ MenuStrip.

## Quy tắc làm việc

- Dự án: WinForms .NET 10. Mục tiêu: giao diện người chơi giống Steam client.
- Chỉ sửa Pipe_Hub.UI. Không đổi BLL/DAL nếu task không ghi rõ.
- Mỗi lần chỉ làm 1 task (T1–T8 trong docs/STEAM_UI_GUIDE.md). Đọc file liên
  quan trước khi sửa.
- Màu và font lấy từ FrostyTheme (Pipe_Hub.UI/Helpers/FrostyTheme.cs).
  Không hardcode màu mới trong Form.
- Ảnh không méo, không phóng quá 1.2 lần kích thước gốc. Ảnh tải thêm theo
  T1 nằm ở Pipe_Hub.UI/images/games/steam/{appId}/ (capsule_616x353.jpg,
  library_600x900.jpg, library_hero.jpg; thiếu thì fallback cover.jpg).
  Script tải: tools/download-steam-images.ps1, báo cáo:
  docs/SteamImageDownloadReport.txt.
- Không để control mặc định màu trắng (scrollbar, listbox, combobox).
  Hàng ngang dài dùng nút ‹ › chuyển trang thay thanh cuộn ngang.
- Không tạo Font/Brush/Pen mới trong Paint mà không dispose (bắt buộc
  `using var` trong các handler Paint).
- Bố cục dùng Dock/TableLayoutPanel; chạy đúng ở 1280x800, 1920x1080,
  DPI 100% và 150%.
- Xong task: build, chạy test, chụp lại màn hình ngầm
  (PIPEHUB_OFFSCREEN=1 + UIA/PrintWindow, không dùng chuột thật), tự so
  với tiêu chí trong STEAM_UI_GUIDE.md. Chưa đạt thì sửa tiếp, ghi rõ điểm
  chưa đạt — không được báo "xong" khi chưa xem ảnh.
- Không xóa chức năng hay test đang có.
- Chỉ chụp khi người dùng nói "chụp đi": không tự khởi chạy app để
  chụp khi chưa được phép rõ ràng trong lượt hiện tại. Khi được chụp
  thì vẫn cấm mọi dropdown MenuStrip hiện lên màn hình thật: khi
  PIPEHUB_OFFSCREEN=1 hoặc PIPEHUB_CAPTURE=1, MainForm hủy mọi sự
  kiện Opening của dropdown (mọi cấp, mọi vai trò) trong
  SuppressMenuDropdownsWhenCapturing. Script chụp không dùng
  ExpandCollapsePattern/InvokePattern trên MenuItem nữa; điều hướng
  bằng nút thanh điều hướng (CỬA HÀNG/THƯ VIỆN/CỘNG ĐỒNG/HỖ TRỢ, nút
  Ví trên nav) bằng InvokePattern, hoặc phím tắt đã khai báo trên
  menu item gửi bằng PostMessage, hoặc biến môi trường
  PIPEHUB_START_PAGE mở thẳng trang đích lúc khởi động.
- Dừng mọi tiến trình Pipe_Hub còn sót ngay khi người dùng yêu cầu
  dừng (ví dụ khi đang vẽ trong Krita) và không khởi chạy lại cho
  tới khi người dùng nói tiếp tục.

## Mẫu lệnh giao việc

Đọc AGENTS.md và mục T<n> trong docs/STEAM_UI_GUIDE.md. Ảnh hiện trạng:
pics/player/00-trang-chu-cua-hang.png. Ảnh mẫu: ref/steam-*.png (người dùng
tự chụp Steam client bỏ vào ref/; model cần đọc được ảnh, làm theo ảnh mẫu
chứ không theo trí nhớ). Trước khi code: liệt kê 5 khác biệt lớn nhất và
các file sẽ sửa. Sau khi code: build + test + chụp lại, so với ảnh mẫu, ghi
rõ điểm chưa đạt từng tiêu chí.
