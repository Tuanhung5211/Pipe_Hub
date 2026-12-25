# Cấu trúc giao diện Pipe_Hub theo ảnh chụp (pics/)

Mô tả dựa trên 36 ảnh chụp trong thư mục `pics/` (3 vai trò đăng nhập, chụp ngầm
offscreen). Mỗi chức năng mở theo cơ chế **một trang lớn duy nhất**: không thanh tab,
không cửa sổ con — form được chọn thay thế toàn bộ vùng nội dung dưới menu.

> **Cập nhật Dec 2026 — đợt đối chiếu Steam:** thêm thanh điều hướng kiểu Steam ngay
> dưới MenuStrip (CỬA HÀNG/THƯ VIỆN/CỘNG ĐỒNG/HỖ TRỢ theo vai trò; bên phải là tên
> người dùng, chuông 🔔 và nút Ví xanh lá — MenuStrip vẫn giữ cho rubric), title bar
> Windows tối màu, ComboBox/DateTimePicker tối màu. Trang chi tiết game mở dạng
> **trang đầy đủ** (media lớn + thumbnail + panel phải gồm bìa/thẻ/khung mua xanh lá),
> Thư viện hai cột kiểu Steam (danh sách + ô tìm | ảnh lớn, nút CHƠI, giờ chơi, thành
> tích), Ví sửa lỗi panel số dư đè lên lưới, giỏ hàng có ảnh bìa từng dòng, thông báo
> dạng thẻ, hồ sơ hai cột với avatar. Toàn bộ 36 ảnh đã chụp lại ngày 18/12/2026
> theo đúng quy ước cũ (đánh số 00…, xem `INDEX.txt`), chụp ngầm
> `PIPEHUB_OFFSCREEN=1` + UIA/PrintWindow, không ảnh hưởng màn hình người dùng.

## Khung chung của mọi trang

- **Thanh tiêu đề** (Windows): “Pipe Hub — Hệ thống quản lý phát hành game”.
- **MenuStrip ngang trên cùng**, khác nhau theo vai trò:
  - Player: `Hệ thống | Người chơi | Trợ giúp`
  - Admin: `Hệ thống | Quản trị | Báo cáo`
  - Publisher: `Hệ thống | Nhà phát hành | Báo cáo`
- **Thanh điều hướng kiểu Steam** ngay dưới MenuStrip: các tab lớn theo vai trò
  (Player: CỬA HÀNG/THƯ VIỆN/CỘNG ĐỒNG/HỖ TRỢ; Admin: TỔNG QUAN/DUYỆT GAME/NGƯỜI DÙNG/
  BÁO CÁO/HỖ TRỢ; Publisher: GAME CỦA TÔI/THỐNG KÊ/BÁO CÁO/HỖ TRỢ), tab đang mở sáng
  nền; bên phải là tên người dùng, chuông 🔔 (mở Thông báo) và nút Ví xanh lá
  (chỉ Player, đồng bộ số dư). MenuStrip phía trên vẫn giữ nguyên cho rubric.
- **Vùng nội dung**: nền tối (xanh than `#171a21` → `#1b2838`), chữ sáng, header cột màu
  xanh accent `#66c0f4`, dòng đang chọn nền xanh đậm, nút chính gradient xanh, số tiền
  sale/số dư màu lime `#beee11`. Toàn bộ control (kể cả ComboBox/DateTimePicker) đã
  tối màu theo theme; riêng nút xổ của ComboBox vẫn là khung sáng native của Windows.
- **StatusStrip dưới cùng**: bên trái “Xin chào, \<tên\>”, giữa là “Vai trò: …”;
  số dư ví hiển thị ở nút Ví trên thanh điều hướng.
- Trang mở mặc định sau đăng nhập: Player → Trang chủ cửa hàng; Admin → Dashboard;
  Publisher → Quản lý game.

## Vai trò Player (tài khoản player1)

1. **Trang chủ cửa hàng** (`player/00-trang-chu-cua-hang.png`)
   - Thanh phụ ngay dưới menu: 4 tab chữ (Cửa hàng, Ưu đãi đặc biệt, Bán chạy nhất,
     Top Charts) bên trái; ô “Tìm trong cửa hàng” rộng bên phải (tự focus khi mở trang,
     gõ sẽ hiện gợi ý xổ xuống).
   - Hero căn giữa rộng tối đa 1200px: ảnh capsule 616×353 đúng tỉ lệ bên trái
     (không méo, không phóng quá 1.2 lần; thiếu capsule thì dùng cover.jpg), panel
     thông tin bên phải gồm tên game, dòng ★ lượt đánh giá màu xanh, nhà phát
     hành/thể loại, lưới 4 thumbnail 2×2 phủ kín (rê chuột vào thumbnail thì ảnh
     lớn đổi theo), dòng “↗ Xếp hạng #N…”, nút Xem chi tiết và khối giá xếp dọc
     (giá gốc gạch ngang phía trên, badge -% + giá mới phía dưới). Hai bên có mũi
     tên ‹ ›, dưới hero có hàng dots — hero tự xoay 5 game qua thời gian. Di chuột
     lên thẻ game ở dưới sẽ phóng ảnh bìa nhẹ và phát trailer ngay trên thẻ.
   - Dải “ƯU ĐÃI ĐẶC BIỆT”: cùng cột giữa 1200px với hero; hàng thẻ chuyển trang
     bằng nút ‹ › ở đầu mục (không còn thanh cuộn ngang), badge %-giảm đè góc
     trái ảnh bìa. Hai bên cột nội dung là nền gradient dọc Panel → Page.
   - Toàn trang cuộn dọc một lần duy nhất (hero → ưu đãi → thân trang): thân dưới
     chia 2 cột gồm sidebar **BỘ LỌC** bên trái (danh sách Thể loại cao 228px,
     radio Khoảng giá, checkbox Đang giảm giá) và lưới thẻ **KHÁM PHÁ GAME (154)**
     bên phải (thẻ gồm ảnh bìa, tên, nhà phát hành, giá, ★ đánh giá).

2. **Cửa hàng game** (`player/01-cua-hang-game.png`)
   - Thanh công cụ trên cùng: nút “Chi tiết / Mua”, “Làm mới”, ô “Tìm:”.
   - Bảng dữ liệu chiếm toàn bộ trang: Tên game | Nhà phát hành | Giá | Giá sale |
     Lượt đánh giá | Thể loại (không còn cột Trạng thái cho người chơi). Thể loại lấy
     từ tối đa 4 tag đầu của game Steam khi chưa gắn quan hệ Genre; giá 0đ hiện
     “Miễn phí”; cột Lượt đánh giá căn phải, format số kiểu Việt Nam (VD 648.867).

3. **Tìm kiếm game** (`player/02-tim-kiem-game.png`)
   - Hàng 1: ô “Tìm:” + ghi chú tìm realtime không phân biệt dấu.
   - Hàng 2 (bộ lọc): combo Thể loại, combo Sắp xếp, combo Giá, checkbox “Đang giảm giá”
     (dropdown đã tối màu theo theme).
   - Bảng: Tên game | Thể loại | Giá gốc | Giá áp dụng | Lượt đánh giá (không còn cột
     Trạng thái); Thể loại dự phòng từ tags cho game Steam; giá 0đ hiện “Miễn phí”;
     mặc định sắp theo liên quan/lượt đánh giá giảm dần nên Counter-Strike 2 đứng đầu.
   - Cụm nút dưới cùng bên trái: “Chi tiết / Mua” (nút chính), “Thêm vào giỏ hàng”.

4. **Giỏ hàng** (`player/03-gio-hang.png`)
   - Thanh công cụ: combo chọn Game + “Thêm game đã chọn”, “Xóa khỏi giỏ”.
   - Bảng Ảnh (thumbnail bìa) | Tên game | Đơn giá | Thành tiền (đang trống trong ảnh);
     dưới cùng bên trái gồm “Tổng cộng: 0 đ” và “Số dư ví: 202.000 đ”.

5. **Thông báo của tôi** (`player/04-thong-bao.png`)
   - Thanh công cụ chỉ có “Làm mới”.
   - Danh sách thẻ dọc kiểu chuông thông báo: mỗi thẻ gồm chấm mốc thời gian (xanh
     accent nếu < 7 ngày), nội dung và nhãn thời gian tương đối (“5 phút trước”…).
     Tài khoản player1 chưa có thông báo nào nên trang hiện dòng “Chưa có thông báo nào.”

6. **Wishlist của tôi** (`player/05-wishlist.png`)
   - Thanh công cụ: “Làm mới”.
   - Bảng: Tên game | Nhà phát hành | Giá | Giá sale | Ngày lưu (2 dòng:
     Kingdom Builder, Cyber Racer — đều của Nhà phát hành Beta).
   - Cụm nút dưới cùng: “Chi tiết / Mua”, “Thêm vào giỏ hàng”, “Xóa khỏi wishlist”.

7. **Thư viện game** (`player/06-thu-vien.png`)
   - Bố cục hai cột kiểu Steam: cột trái gồm ô “Tìm trong thư viện…” + danh sách game
     đã sở hữu (Dungeon Master, Sky Adventure); cột phải là panel chi tiết gồm ảnh bìa
     lớn, tên game, dòng nhà phát hành · ngày mua · giá mua, “Đã chơi …” (format giờ/
     phút, VD 14 giờ), nút CHƠI xanh lá toàn chiều rộng và danh sách THÀNH TỰU của game.

8. **Ví của tôi** (`player/07-vi.png`)
   - Thanh công cụ: “Làm mới”, ô “Tìm:”.
   - Panel số dư cố định ngay dưới thanh công cụ: “Số dư hiện tại:” nhỏ + số dư lớn
     màu lime “202.000 đ” bên trái; nút “Nạp ví” (xanh lá) ở góc phải.
   - Phía dưới là bảng lịch sử nạp: Mã yêu cầu | Số tiền | Trạng thái (Pending tô vàng,
     Approved mặc định) | Phương thức | Ngày tạo | Lý do từ chối — hiển thị đầy đủ,
     không còn bị panel số dư che hàng đầu (đã sửa thứ tự docking).

9. **Lịch sử đơn hàng** (`player/08-lich-su-don-hang.png`)
   - Thanh công cụ: “Xem chi tiết”, “Làm mới”, ô “Tìm:”.
   - Bảng: Mã đơn | Ngày mua | Số game | Tổng tiền | Trạng thái | Ghi chú
     (2 đơn Completed, ghi chú dạng “Mua ‘Dungeon Master’ (sale)”).

10. **Hồ sơ cá nhân** (`player/09-ho-so.png`)
    - Bố cục hai cột: bên trái là khối avatar (chữ cái đầu tên trong ô vuông xanh,
      VD “H” của Hưng); bên phải là form nhập liệu: tiêu đề “HỒ SƠ CÁ NHÂN”, các dòng
      Tên đăng nhập / Email / Họ tên / Quốc gia (ô nhập nền tối), dòng Vai trò dạng
      chữ tĩnh “Player”, hàng nút Lưu | Tải lại (không còn nút Đóng dư thừa), và khối
      thống kê tài khoản: Số game đã sở hữu / Tổng thời gian chơi / Số thành tích.

11. **Thành tích của tôi** (`player/10-thanh-tich.png`)
    - Thanh công cụ: “Làm mới”, ô “Tìm:”.
    - Bảng: Tên thành tích | Game | Mô tả | Ngày đạt (2 thành tích của Sky Adventure).

12. **Bản đồ cộng đồng** (`player/11-ban-do.png`)
    - Thanh công cụ: “Làm mới”.
    - Bản đồ GMap chiếm toàn bộ trang; trong ảnh tile bản đồ chưa tải (chỉ thấy nền
      lưới tối) nhưng đã có 3 marker người chơi màu đỏ.

13. **Trung tâm hỗ trợ** (`player/12-ho-tro.png`)
    - Thanh công cụ: “Làm mới”, “Tạo ticket mới”, (combo Trạng thái chỉ hiện ở Admin).
    - Chia cột: trái là bảng ticket (Tiêu đề | Danh mục | Trạng thái | Ưu tiên |
      Ngày tạo — 2 ticket mẫu); phải là panel chi tiết gồm tiêu đề, dòng meta
      (danh mục · trạng thái · ưu tiên · người gửi · mã đơn), ô mô tả, bảng
      “Lịch sử trao đổi” (Thời gian | Người gửi | Nội dung), ô “Phản hồi” nhiều dòng
      và nút “Đính kèm ảnh”.

14. **Trợ lý ảo** (`player/13-tro-ly-ao.png`)
    - Lời chào “Xin chào! Tôi là trợ lý ảo. Bạn cần giúp gì?” ở góc trên-trái; dưới
      cùng là ô nhập tin nhắn + nút “Gửi”.
    - Trang đã tối màu toàn diện theo theme chung (nền, ô nhập); riêng các bong bóng
      tin nhắn (người dùng/AI) vẫn giữ màu vẽ riêng để phân biệt hai phía hội thoại.

15. **AI Check cấu hình PC** (`player/14-ai-check-cau-hinh.png`)
    - Form bên trái: các combo Game / CPU / GPU / RAM (dropdown đã tối màu theo theme;
      nút xổ vẫn là khung sáng native), nút “Tự động quét máy tôi” (nút chính gradient)
      và “Check ngay”, khối “Kết quả” dạng ô văn bản tối ở dưới. Phần còn lại của trang
      để trống.

## Vai trò Admin (tài khoản admin)

16. **Dashboard** (`admin/00-dashboard.png`, cũng là trang mở mặc định)
    - Thanh công cụ: “Làm mới” + nhãn “Cập nhật: …” (giờ hiện tại).
    - Hàng 4 ô KPI lớn ngay dưới thanh công cụ: DOANH THU ĐÃ THỐNG KÊ (VD 1.294.000đ) ·
      NGƯỜI CHƠI (CCU MỚI NHẤT) · THỂ LOẠI · GAME CHỜ DUYỆT.
    - Hai biểu đồ trên: “Doanh thu theo tháng” và “Số người chơi (CCU) 7 ngày” (trục
      chữ đã sáng màu trên nền tối) — trong ảnh chụp chúng chỉ hiện trục/lưới, đường dữ
      liệu chưa vẽ ở kỳ hiện tại. Dưới cùng là biểu đồ “Số game theo thể loại”.

17. **Quản lý người dùng** (`admin/01-quan-ly-nguoi-dung.png`)
    - Thanh công cụ đủ bộ CRUD: Thêm | Sửa | Khoá/Mở khoá | Làm mới | ô Tìm.
    - Bảng: Tên đăng nhập | Email | Họ tên | Vai trò | Trạng thái | Ngày tạo —
      26 dòng gồm admin, 2 publisher, 3 player và 20 tài khoản `steam_reviewer_xx`
      dùng để gắn 2.210 review Steam.

18. **Quản lý thể loại** (`admin/02-quan-ly-the-loai.png`)
    - Thanh công cụ: “Làm mới”.
    - TabControl con 3 tab (Thể loại | Thẻ | Ngôn ngữ — dải tab đã tối màu theo theme).
    - Mỗi tab gồm bảng dữ liệu + form nhập ở dưới (VD tab Thể loại: bảng Tên thể
      loại | Mô tả với 4 dòng Action/RPG/Sports/Strategy; form “Tên thể/Mô tả” +
      nút Thêm/Sửa/Xóa ở dưới cùng).

19. **Duyệt game** (`admin/03-duyet-game.png`)
    - Thanh công cụ: Duyệt | Từ chối | Làm mới | ô Tìm.
    - Bảng: Tên game | Nhà phát hành | Giá | Ngày tạo — 1 game chờ duyệt
      (Space Explorer).

20. **Duyệt nạp tiền** (`admin/04-duyet-nap-tien.png`)
    - Thanh công cụ: Duyệt | Từ chối | Làm mới | ô Tìm.
    - Bảng: Người dùng | Số tiền | Phương thức | Ngày tạo (3 yêu cầu;
      không có cột trạng thái vì trang chỉ liệt kê yêu cầu đang chờ).

21. **Hỗ trợ người dùng** (`admin/05-ho-tro.png`)
    - Cùng form Hỗ trợ ở mục 13 nhưng ở chế độ Admin: thêm combo lọc “Trạng thái”
      trên thanh công cụ, không có nút “Tạo ticket mới”, và panel chi tiết bên phải
      có thêm hàng thao tác admin (combo trạng thái + nút đổi trạng thái ở mép phải
      — trong ảnh nút này bị cắt một phần vì panel phải hẹp).

22. **Log hệ thống** (`admin/06-log-he-thong.png`)
    - Hàng lọc: Từ/Đến (date picker đã tối màu theo theme), ô Hành động, nút Lọc | Làm mới | ô Tìm.
    - Bảng: Thời gian | Người dùng | Hành động | Đối tượng | Chi tiết. Phần lớn
      dòng hiển thị là sự kiện “Login” của các lần đăng nhập gần đây.

23. **Lịch sử Email** (`admin/07-lich-su-email.png`)
    - Thanh công cụ: “Làm mới”, ô Tìm.
    - Bảng: Thời gian | Người dùng | Hành động | Chi tiết — trống trong ảnh
      (chưa có bản ghi email nào).

24. **Cấu hình hệ thống** (`admin/08-cau-hinh-he-thong.png`)
    - Thanh công cụ: “Sửa giá trị” | “Làm mới” | ô Tìm.
    - Bảng: Khóa | Giá trị | Mô tả | Cập nhật — 4 khóa: CommissionRate (0.3),
      MaxTopUpAmount (50000000), MinTopUpAmount (10000), SiteName (Pipe Hub).

25. **Báo cáo doanh thu** (`admin/09-bao-cao-doanh-thu.png`)
    - Hàng lọc: Từ/Đến (date picker), Giá từ/đến (ô số), nút Tìm kiếm.
    - Bảng: Mã đơn | Ngày tạo | Khách hàng | Tổng tiền | Trạng thái — trống vì
      khoảng 30 ngày mặc định không có đơn nào.
    - Cụm nút dưới cùng: Xuất Excel | Xuất PDF | In / Print | Đối chiếu EF vs …

## Vai trò Publisher (tài khoản publisher1)

26. **Quản lý game** (`publisher/00-quan-ly-game-mac-dinh.png` = `01-quan-ly-game.png`)
    - Thanh công cụ: Thêm game | Sửa | Xóa | Gửi duyệt | Làm mới | ô Tìm.
    - Bảng: Tên game | Giá (đ) | Trạng thái | Ngày tạo — toàn bộ catalogue Steam
      seed (publisher1 là chủ sở hữu) đều ở trạng thái Approved.

27. **Bản phát hành (Build)** (`publisher/02-ban-phat-hanh.png`)
    - Thanh công cụ: combo chọn Game + Thêm | Sửa | Xóa | Làm mới | ô Tìm.
    - Bảng: Phiên bản | Kênh | Phát hành | Ngày tạo — trống cho game được chọn
      (Ys IX chưa có bản build nào được seed).

28. **Cấu hình giá** (`publisher/03-cau-hinh-gia.png`)
    - Thanh công cụ: “Sửa giá” | “Làm mới” | ô Tìm.
    - Bảng: Tên game | Giá gốc (đ) | Giá sale (đ) | Sale từ | Sale đến | Trạng thái —
      các dòng đầu chưa có giá sale; game đang giảm giá nằm ở phần dưới danh sách.

29. **Sinh key** (`publisher/04-sinh-key.png`)
    - Thanh công cụ: combo Game + Sinh key ngẫu nhiên | Import CSV | Xem QR |
      Làm mới | ô Tìm | Export CSV (nằm cuối hàng, dễ bị bỏ qua).
    - Bảng: Key | Trạng thái | Kích hoạt lúc | Ngày tạo — trống cho Ys IX.

30. **Trang game** (`publisher/05-trang-game.png`)
    - Thanh công cụ: “Sửa trang game” | “Làm mới” | ô Tìm.
    - Bảng trạng thái hoàn thiện: Tên game | Có ảnh bìa (✓) | Có mô tả (✓) |
      Trạng thái | Cập nhật gần nhất — tất cả game đều đủ ✓.

31. **Thành tích** (`publisher/06-thanh-tich.png`)
    - Thanh công cụ: combo Game + Thêm | Sửa | Xóa | Làm mới | ô Tìm.
    - Bảng: Tên | Mô tả | IconPath | Ngày tạo — trống cho Ys IX.

32. **Thanh toán Marketing** (`publisher/07-marketing.png`)
    - Trang form tối giản: tiêu đề “THANH TOÁN DỊCH VỤ MARKETING”, combo chọn gói
      quảng cáo (dropdown đã tối màu, mặc định “Gói Cơ Bản - 500.000đ”), dòng giá lớn,
      nút “Thanh toán qua VNPay”, dòng trạng thái “Sẵn sàng”. Phần còn lại để trống.

33. **Bản đồ người chơi** (`publisher/08-ban-do.png`)
    - Thanh công cụ: “Làm mới”. Bản đồ GMap toàn trang giống mục 12 (tile chưa tải,
      còn marker người chơi).

34. **Dashboard** (`publisher/09-dashboard.png`)
    - Cùng form Dashboard như Admin (mục 16): hàng 4 ô KPI + biểu đồ doanh thu/CCU/thể loại.

35. **Báo cáo doanh thu** (`publisher/10-bao-cao-doanh-thu.png`)
    - Hàng lọc: Từ/Đến (date picker) + nút Tìm kiếm.
    - Bảng chi tiết theo dòng game: Mã đơn | Ngày tạo | Tên game | Khách hàng |
      SL | Đơn giá | Thành tiền — trống trong khoảng mặc định.
    - Cụm nút dưới cùng: Xuất Excel | Xuất PDF (không có In/Đối chiếu như Admin).

## Kích thước & mật độ
- Mọi ảnh đều chụp ở khung 1920×1040 với cửa sổ maximized; các trang bảng (grid)
  chiếm trọn chiều cao, hàng dữ liệu cao đều, header cột màu xanh accent, dòng đang
  chọn nền xanh đậm hơn các dòng còn lại.
- Các trang danh sách dài (Cửa hàng game, Quản lý người dùng, Quản lý game) có
  thanh cuộn dọc ở mép phải; trang Trang chủ cửa hàng cuộn theo chiều dọc ở lưới thẻ.

## Cập nhật T13 (24/12/2026) — tinh chỉnh theo ảnh chụp ngầm

- **Khung trên cùng**: MenuStrip giữ nguyên cho rubric nhưng nay dùng MenuFont 9pt (≈12px) không đậm, chữ `#8f98a0`, hover trắng, nền `#171a21` trùng thanh tiêu đề, cao ~24px. Thanh nav và sub-nav Trang chủ thống nhất một cỡ chữ (HeaderFont) cho cả tab chọn/chưa chọn — khác biệt duy nhất là nền AccentDark + chữ trắng của tab đang chọn. Ô tìm Trang chủ: nền `SearchBoxBg` (#316282 pha mờ), placeholder "tìm kiếm" hiện cả khi đang focus, icon kính lúp 🔍 trong vùng đệm trái 26px. Hạn chế: TextBox gốc không bo góc được nên ô tìm vẫn vuông góc (BorderStyle.None) — phần bo góc ghi Chưa đạt.
- **Hero/thẻ**: panel thông tin hero đồng nhất nền Panel (bỏ các ô PanelSoft/Page thừa quanh tên và giá); `PriceBlock` viết lại một dòng "-X% | giá gốc gạch | giá sale" (chip `#4c6b22`/`#a4d007`, giá sale `#beee11`, bề rộng tự đo theo nội dung); nút "Xem chi tiết" dùng biến thể phụ gradient `#417a9b→#2a475e` mới của FrostyButton. Thẻ game: thụt trái đồng nhất 8px, badge đánh giá tắt AutoSize để không lộ bóng thẻ thành ô tối cuối dòng. ListBox Thể loại: GIỮ ListBox OwnerDraw (thay hẳn bằng checkbox sẽ yếu minh chứng rubric Ch.3) và vẽ thêm ô ☐/☑ + hover — nhưng ảnh chụp cho thấy các dòng của list chủ yếu không vẽ (lỗi có từ T9, log DrawItem chỉ ghi nhận item 0; đã thử Invalidate/Refresh vẫn vậy) nên phần Thể loại ghi **Chưa đạt** ở mục 2 của báo cáo T13.
- **Trang chi tiết**: khung mua là `GradientPanel` gradient `#4b5a2f→#242f1f` bo góc 8 vẽ trong OnPaintBackground; hàng Wishlist/AI Check/Trailer cùng kiểu nút phụ, cùng bề rộng 186px một hàng; mô tả ngắn chừa 14px mép phải khi đo/vẽ.
- **Giỏ hàng**: hàng 72px, tên/giá/Xóa căn giữa theo chiều dọc; khung Tổng ước tính giữ 300px; nền vùng trống đổi sang màu Panel liền với vùng danh sách; nhãn cảnh báo số dư nâng chiều cao 36→46px.
- **Nền/font toàn cục**: PaintPageGradient (#1b2838→#171a21) cho Trang chủ/Chi tiết/Giỏ; hệ font dùng chung trong FrostyTheme (PageTitleFont/SectionTitleFont/BodyFont/CaptionFont/MenuFont). Dải đen ~8px mép trái trong ảnh toàn cửa sổ là **artifact chụp** (phần non-client 9px mỗi bên — ảnh client-only sạch, rect cửa sổ 1920 vs client 1902); đường trắng mảnh đáy cửa sổ là viền StatusStrip vẽ trắng **trong client-area** — đã sửa FrostyRenderer vẽ viền bằng màu Border (#2a475e), đo pixel sau sửa không còn hàng trắng.
- **Lỗi phát hiện khi chụp**: Trang chủ mở lần đầu bị trống trong môi trường offscreen vì form con còn WindowState=Maximized nên không dock-fill — EmbedForm nay ép WindowState=Normal trước khi nhúng.
- **Dashboard**: đã thử đặt Size tường minh, vẽ lại ở Shown/BeginInvoke và ép đổi kích thước ±1px (3 cách) — khung đầu 1920 chụp ngầm vẫn chỉ hiện trục mặc định 0–10, trong khi resize cửa sổ thật thì biểu đồ hiện đủ ngay (admin/11-t13-dashboard-1280.png). Ghi **Chưa đạt** cho khung đầu theo ảnh 10-t13-dashboard-1920.png (Admin) và 11/12-t13-dashboard-*.png (Publisher, điều hướng mở đúng trang Thống kê).
