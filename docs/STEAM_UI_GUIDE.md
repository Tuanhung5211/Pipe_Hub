# STEAM_UI_GUIDE.md — Lộ trình giao diện giống Steam client (T1–T8)

Đánh giá gốc (chưa build/chạy ở thời điểm đánh giá): màu sắc 8/10,
Trang chủ 5/10, Cửa hàng/Tìm kiếm/Wishlist/Lịch sử 2/10 (chỉ DataGridView),
Thư viện 3/10, Giỏ hàng 1/10, Cộng đồng/Hồ sơ 2/10. Ràng buộc và quy tắc
làm việc xem AGENTS.md. Ảnh hiện trạng trong pics/ (36 ảnh), ảnh mẫu Steam
do người dùng tự chụp bỏ vào ref/ khi có.

## Tiến độ

- [x] **T1. Dữ liệu ảnh** — `tools/download-steam-images.ps1` tải
  capsule_616x353.jpg, library_600x900.jpg, library_hero.jpg cho 149 appId
  vào `Pipe_Hub.UI/images/games/steam/{appId}/`.
  Kết quả 18/12/2026: **422/447** ảnh (capsule 142/149, library_600 139/149,
  library_hero 141/149), 25 file thiếu ghi trong
  `docs/SteamImageDownloadReport.txt` (UI fallback cover.jpg).
  Lưu ý: library_600x900 trên CDN thực tế là 300x450 (đúng tỉ lệ 2:3).
- [~] **T2. Sửa 6 lỗi nhìn thấy** — đã xong phần lớn, còn thiếu:
  - Hero dùng capsule_616x353 đúng tỉ lệ, không phóng quá 1.2 lần (khung
    ảnh rộng tối đa 616px). Tên game hero + nhãn trên thẻ không còn cắt
    chân chữ (tăng chiều cao label, thẻ cao 228px).
  - Hàng Ưu đãi chuyển trang bằng nút ‹ › (bỏ thanh cuộn ngang trắng);
    danh sách Thể loại cao 228px; ô tìm cách mép phải 20px; thanh điều
    hướng gộp cao 40px và MenuStrip cùng màu nền (vẫn giữ cho rubric).
  - Chưa đạt: chưa có custom scrollbar tối — thanh cuộn dọc toàn trang
    vẫn là scrollbar native của WinForms; chưa kiểm chứng ở DPI 150%
    (đã kiểm chứng 1280x800 ở T3b).
- [~] **T3. Trang chủ cửa hàng** — đã làm: khối nội dung căn giữa rộng tối
  đa 1200px; hero ảnh capsule bên trái (tối đa 616px), panel phải gồm tên,
  đánh giá, 4 thumbnail phủ kín (rê chuột đổi ảnh lớn), xếp hạng, nút Xem
  chi tiết và khối giá xếp dọc (giá gốc gạch ngang phía trên, badge -% +
  giá mới phía dưới); toàn trang cuộn dọc một lần (hero/ưu đãi/sidebar bộ
  lọc/lưới thẻ trong một vùng cuộn duy nhất).
  Chưa đạt: chiều cao lưới thẻ tính theo số hàng nên đổi resize cửa sổ
  cần dựng lại lưới mới khớp tuyệt đối.
- [x] **T3b. Hoàn thiện trang chủ** (đợt 2, xem STEAM_UI_GUIDE_2.md) —
  một hàm ContentColumnWidth/ContentColumnX dùng chung cho hero, Ưu đãi và
  Khám phá; chiều rộng theo STEAM_REF: ~940px, tối đa 1200px khi cửa sổ
  rộng >=1500px. Nền hai bên cột là gradient dọc Panel -> Page (các panel
  con trong suốt, ApplyAll tôn trọng Tag "frosty-transparent"); khối giá
  hero nằm ở hàng đáy panel, Dock phải thẳng mép thumbnail, nút ở trái;
  thẻ game cao 214px hết thanh rỗng đáy, chip thẻ dùng chip sáng #a1cd44
  chữ đen của trang chủ Steam, chip hero dùng #4c6b22 chữ #beee11 (đo DOM);
  sửa lỗi trang bị cuộn lệch ~112px lúc mở (reset AutoScrollPosition trong
  Shown); panel phải hero chuyển sang Dock dọc + định vị tuyệt đối theo
  handler Resize. Đã chụp kiểm chứng ở maximized ~1920 (cột 1200px) và
  khung 1280x800 (client 1262x753, cột 940px căn giữa): đủ thành phần,
  không chữ bị cắt, mép cột trùng nhau; Khám phá game thấy ở dưới cùng
  khung ảnh 1920, ở 1280 nằm dưới fold trong vùng cuộn một lần.
  Chưa đạt: DPI 150% chưa kiểm chứng được trong môi trường chụp ngầm
  (không đổi được DPI hệ thống); thẻ đầu hàng Ưu đãi thụt 14px so với mép
  ảnh hero do padding + margin của thẻ (chủ ý, như Steam); thẻ cuối hàng bị
  cắt ở mép viewport là chủ ý của phân trang ‹ ›.
- [~] **T3c. Control dùng chung** — đã tạo trong Controls/: ImageCache
  (async, LRU tối đa 200 ảnh gốc, Dispose khi bị đẩy ra, trả bản copy cho
  người gọi), ReviewBadge (mức theo tỉ lệ mẫu + (N), màu theo mức),
  PriceBlock (chip #4c6b22 + giá gốc gạch trên + giá mới lime), DarkScrollPanel
  (Phương án B: AutoScroll gốc + SetWindowTheme DarkMode_Explorer — xem ghi chú dưới).
  Form thử ControlsDemoForm chỉ chạy khi PIPEHUB_DEMO=1 (đăng ký DI trong
  Program.cs); hằng SearchRowHeight=72/SearchRowBg đã thêm vào FrostyTheme
  (chưa dùng). Đã chụp form demo xem trực tiếp: ImageCache tải 3 bìa,
  ReviewBadge hiện 5 mức đúng màu, PriceBlock đủ 3 trạng thái.
  Đã chuyển sang **Phương án B** ở T3e (xem dưới) sau khi thumb tự vẽ không
  hiện sau 3 lần sửa ở T3d + 2 lần chẩn đoán/sửa ở T3e.
- [x] **T4. Danh sách game dạng Steam** — GameRowControl 72px (capsule
  cover-crop qua ImageCache, ReviewBadge tải số review thật, PriceBlock)
  dùng cho Tìm kiếm (mặc định Danh sách ảnh, phân trang 20/trang, bộ lọc
  cột phải, chuyển đổi Danh sách/Bảng giữ nguyên DataGridView cũ, trạng
  thái trống + Xóa bộ lọc) và Wishlist (thêm nút Xóa từng hàng + ngày thêm,
  trống có nút Về cửa hàng). Đã chụp kiểm chứng 1920 + 1280 (kết quả/trống/
  Bảng/Wishlist) đặt cạnh ảnh Steam ref/web/06-search-rpg; bấm hàng mở đúng
  chi tiết CS2 trong đúng 1 lần kiểm chứng; đo 20 chu kỳ chuyển trang/lọc/
  đổi chế độ: hàng luôn 20 control, bộ nhớ chững ở ~230MB sau khi cache đầy.
  Chưa đạt còn lại: hover hàng chưa chụp kiểm chứng. Đã xử lý ở T4b (21/12):
  badge cắt chữ do nhãn tiêu đề chồng lên mép trái badge khi vẽ nền trong
  suốt — đã sửa bằng cách kết thúc phần giữa trước mép trái badge và đo/vẽ
  chữ bằng cùng TextRenderer/NoPadding trong ReviewBadge (đã chụp lại đủ
  chữ); entity Game không có ReleaseDate nên hàng Tìm kiếm bỏ dòng ngày
  (không hiển thị CreatedAt), dòng ngày chỉ còn dùng cho "Ngày thêm" ở
  Wishlist.
- [x] **T5. Trang chi tiết game** (21/12/2026) — cột 1200px căn giữa, cuộn
  dọc một lần bằng DarkScrollPanel (Phương án B): breadcrumb + tên lớn;
  media 16:9 có mũi tên ‹ › + dải thumbnail (bấm đổi ảnh, ô Trailer) bên
  trái, capsule/mô tả ngắn/ReviewBadge/nhà phát hành/tag bên phải; khung
  "Mua {game}" dùng PriceBlock + nút xanh Thêm vào giỏ hàng (+ Mua ngay
  giữ nguyên chức năng cũ), game đã sở hữu hiện "✓ Đã có trong thư viện";
  mô tả Label tự giãn thay TextBox; cấu hình hai cột Tối thiểu | Đề nghị;
  cuối trang là badge tổng đánh giá + ReviewPanel (bỏ chiều cao cố định
  440, cao theo số review). Đã chụp kiểm chứng CS2 (miễn phí), Cyberpunk
  2077 (giảm giá trong DB) và Dungeon Master (đã sở hữu) ở 1920 (đầu/cuối
  trang), thử Thêm vào giỏ/Wishlist/AI Check/Trailer không lỗi.
  Chưa đạt: chưa chụp được cuối trang CS2 ở 1920 (cuộn không tới đáy trong
  lượt kiểm chứng) và toàn bộ ảnh 1280 cho trang chi tiết (kịch bản điều
  hướng UIA không ổn định ở 1280, đã hết ngân sách 6 lần mở — thực tế dùng
  5 lần mở thành công: CS2 1, Cyberpunk 2, Dungeon Master 2); chip giảm
  giá trong khung mua chưa hiện được vì dữ liệu sale seed không có khoảng
  ngày hiệu lực (EffectivePrice của BLL coi như không giảm — PriceBlock
  hiển thị giảm giá đã kiểm chứng trên form demo); ngày phát hành không có
  trong entity/DTO nên không hiển thị (đúng nhánh "nếu có" của đặc tả).
  Cập nhật T5b (21/12/2026): seed đã bổ sung khoảng ngày sale (13 game có
  khoảng ngày hiệu lực sau backfill) và cấu hình tối thiểu/đề nghị cho game
  còn thiếu (149 game có Minimum trong DB) — Cyberpunk 2077 đã hiện chip
  -70% + giá gạch 990.000đ → 297.000đ ở cả 1920 và 1280, hai cột cấu hình
  đầy đủ ở 1280; bấm thumbnail đổi được ảnh lớn (đã chụp trước/sau), còn
  mũi tên ‹ › chưa kiểm chứng được bằng harness gửi chuột (cùng đường
  ShowMedia với thumbnail). Tổng số lần mở chi tiết thành công của cả hai
  lượt T5+T5b: 6 (CS2 1, Cyberpunk 2, Dungeon Master 2, Kingdom Builder 1
  lần mở nhầm khi điều hướng ở lượt kiểm chứng cuối).
- [x] **T6. Thư viện** — cột trái danh sách có icon + ô tìm; trang đầu lưới
  bìa dọc 600x900; trang game dùng library_hero, thanh nút CHƠI xanh,
  thời gian chơi, lần chơi cuối, thành tựu có thanh tiến độ. Nút CHƠI đổi
  thành "DỪNG" và ghi PlaySession giả lập thay MessageBox (task này được
  phép gọi BLL).
  Chặn (21/12/2026): thư mục `ref/client/` chưa tồn tại, chưa có ảnh Thư
  viện Steam client do người dùng chụp tay — chưa làm, không tự đoán mẫu.
  Kiểm tra lại đầu lượt T8b: vẫn thiếu 01-library-home.png và
  02-library-game.png nên T6 dừng, không sửa LibraryForm.
  Cập nhật T8e/T6 (22/12/2026): T6 làm theo mô tả bố cục viết sẵn,
  CHƯA đối chiếu ảnh thật (thư mục `ref/client/` vẫn trống) — đã viết
  lại LibraryForm: cột trái 250px với ô tìm, nút Trang chủ, danh sách
  icon 24px + tên và dòng chọn sáng nền (nhóm "GAME CỦA BẠN" thay cho
  "Đã cài đặt" vì app không có khái niệm cài đặt/chưa cài); trang chủ
  Thư viện với hàng Chơi gần đây (bìa dọc library_600x900 tối đa 150px
  theo đúng ảnh gốc, không phóng), lưới Tất cả game, khối Gợi ý cho
  bạn (game chưa sở hữu cùng thể loại, tối đa 4) và trạng thái trống
  cho tài khoản không có game; trang game với banner library_hero
  cover-crop cao 300px, nút CHƠI xanh lớn đổi thành DỪNG và bấm DỪNG
  ghi PlaySession thật qua `ILibraryService.RecordPlaySessionAsync`
  (bổ sung vào service có sẵn, không tạo bảng mới; lần chơi cuối lấy
  từ DTO `LastPlayedAt` mới), cập nhật thời gian chơi ngay, các ô
  LẦN CHƠI CUỐI / THỜI GIAN CHƠI / THÀNH TỰU, danh sách thành tựu có
  thanh tiến độ và khối THÔNG TIN GAME. Đã chụp ngầm 1920 + 1280:
  trang chủ, trang game, đang chơi (đồng hồ đếm), sau khi DỪNG (lần
  chơi cuối cập nhật ngay, SQL xác nhận bản ghi PlaySession mới),
  tài khoản trống (playerempty, đã dọn sau kiểm chứng). Chưa đạt:
  thanh tiến độ trong hàng thành tựu vẫn tràn và đè lên dòng mô tả
  sau 2 lần sửa (TableLayoutPanel rồi định vị tuyệt đối) — cần sửa
  tiếp ở lượt sau; icon 24px và banner/bìa dọc chỉ hiện được với game
  Steam có ảnh thật (2 game seed của player1 có CoverImagePath NULL
  nên chỉ hiện placeholder chữ cái — đúng dữ liệu). T8e (tên hero):
  nhãn đã cao 80px và thu gọn thumbnail xuống 110px, tên tự xuống
  dòng tường minh vẫn chỉ hiện dòng đầu cho Rainbow Six Siege sau 2
  lần sửa — ghi Chưa đạt, chi tiết ở STEAM_UI_GUIDE_2.md.
  Cập nhật T8f (22/12/2026): tên hero Đạt bằng control tự vẽ
  `HeroTitleLabel` + phương án dự phòng (một dòng, >24 ký tự dùng
  16pt, cắt … bằng phép đo) — Rainbow Six Siege, HELLDIVERS™ 2,
  Counter-Strike 2 đều hiện đủ hoặc có … rõ ở 1280; thanh tiến độ
  thành tựu ở Thư viện Đạt bằng hàng tự vẽ `AchievementRow` (thanh
  160px + % ở phải, không còn chữ bị đè ở 1280/1920). Chi tiết ở
  STEAM_UI_GUIDE_2.md mục T8f.
  Cập nhật T9 (22/12/2026, chi tiết ở STEAM_UI_GUIDE_2.md mục T9):
  Bước 1 mã hóa — DB đã sạch 0 marker sau backfill, file seed còn sót
  trong trường `about` (Chưa đạt phần file); Bước 2 trang chi tiết —
  code đã sửa (AutoSize=false + MaximumSize, bỏ trùng tiền tố nhà
  phát hành), chưa kiểm chứng được bằng ảnh vì harness không mở được
  chi tiết (0/4 lần); Bước 3 hero 1920 Đạt (PriceBlock dùng chung,
  ảnh 70); Bước 4 ô tìm Trang chủ Đạt (placeholder + Enter mở Tìm
  kiếm kèm từ khóa); Bước 5 Thể loại Đạt (OwnerDraw tối + Accent);
  Bước 6 badge tự ẩn khi chưa có dữ liệu (Đạt một phần); Bước 7 Thư
  viện Đạt (bìa/banner sinh tự động + thanh tiến độ sát chữ, ảnh
  75–78); Bước 8 hàng nút đáy Tìm kiếm/Wishlist Chưa đạt (vẫn cắt ở
  mép dưới khung chụp ngầm cả 1280/1920, nghi giới hạn harness).
  Cập nhật T9b (22/12/2026, chi tiết ở STEAM_UI_GUIDE_2.md mục T9b):
  Bước 1 hàng nút đáy Đạt — nguyên nhân hồi quy sau T4 là thứ tự
  Controls.Add (Dock=Fill thêm trước Dock=Bottom) ở cả hai form, đã
  sửa thứ tự + ClientRectangle; Bước 2 trang chi tiết Đạt bằng ảnh
  thật (mở 4 lần: Cyberpunk + CS2 ở 1920 đầu/cuối trang và 1280 đầu
  trang — mô tả xuống dòng đúng, gạch dài đúng, chip -70% đúng,
  không lặp tiền tố nhà phát hành); Bước 3 trường `about` Chưa đạt
  phần file seed (DB vẫn sạch, `about` không hiển thị trực tiếp).
- [x] **T7. Giỏ hàng, Hồ sơ, Ví** — Giỏ hàng: hàng có ảnh, nút Xóa, khối
  tổng tiền, nút Thanh toán; bỏ ComboBox chọn game. Hồ sơ: avatar, cấp độ,
  game chơi gần đây, thành tích; sửa thông tin chuyển sang hộp thoại riêng.
  Ví: mệnh giá nạp dạng thẻ, lịch sử giữ DataGridView.
  Chặn cùng T6: chờ ảnh Steam client trong `ref/client/` (phần trạng
  thái trống Giỏ hàng đã làm ở T8).
  Cập nhật T7 + T9c (22/12/2026): T7 làm theo mô tả, CHƯA đối chiếu
  ảnh thật (`ref/client/` vẫn trống, thiếu 04-cart.png/05-wallet.png/
  06-profile.png) — Giỏ hàng Đạt (hàng 72px + Tổng ước tính + Thanh
  toán/Nạp ví khi thiếu số dư, ảnh 86/87), Ví Đạt (số dư lớn + thẻ
  mệnh giá + DataGridView lịch sử, ảnh 88), Hồ sơ Đạt một phần
  (trang hai cột + hộp thoại sửa riêng, ảnh 89; chưa chụp được ảnh
  hộp thoại và chưa bấm Lưu thật). T9c: Wishlist/bìa sinh/banner/
  chi tiết 1280 đều Đạt (ảnh 90–92), placeholder ô tìm Trang chủ
  đạt ở mức code (ảnh Trang chủ lượt này bị trống do chụp lúc đang
  tải). Chi tiết ở STEAM_UI_GUIDE_2.md mục T7/T9c.
  Cập nhật T10 (22/12/2026, chi tiết ở STEAM_UI_GUIDE_2.md mục T10):
  Bước 1 chi tiết 1280 Đạt (log layout + ảnh cắt 100); Bước 2 giỏ
  hàng Chưa đạt (tên game 1280 vẫn cắt sau 2 vòng sửa thu
  PriceBlock, ảnh cắt 101; thanh toán/không đủ số dư Chưa kiểm bằng
  thao tác thật để giữ dữ liệu mẫu); Bước 3 Ví Đạt (số dư không cắt,
  ảnh cắt 102; tạo Pending mới Chưa kiểm); Bước 4 Hồ sơ Đạt một
  phần (căn giữa đạt, thành tích gần đây chưa hiện trong khung
  chụp, hộp thoại sửa Chưa kiểm bằng ảnh modal).
  Cập nhật T11 (22/12/2026, KHÔNG khởi chạy app): Mục 0 đã báo cáo
  đầy đủ (đã chặn menu khi chạy ngầm + đã ghi quy tắc "chỉ chụp khi
  tôi nói 'chụp đi'" vào AGENTS.md); Bước 1 giỏ hàng tự vẽ
  CartRowControl và Bước 2 hồ sơ (Thành tựu lên trên Chơi gần đây)
  ghi Chưa kiểm bằng ảnh cho đến khi được phép chụp; Bước 3 test
  DB tạm đạt (CheckoutProfileWalletTests, 71/71 test).
  Kiểm chứng ảnh T11 (22/12/2026, theo lệnh "chụp đi" trên bản sao
  DB): Bước 1 Giỏ hàng Đạt (3 game có giá, tên đủ ở 1280, nút Nạp
  ví khi thiếu số dư — ảnh 103/104); Bước 2 Hồ sơ Đạt (Thành tựu
  gần đây ở trên Chơi gần đây — ảnh 105/106).
  Cập nhật T12 (22/12/2026, KHÔNG khởi chạy app): Bước 1 Dashboard
  — nguyên nhân biểu đồ trống là MinLimit cứng khóa trục [0,10]
  (dữ liệu/truy vấn đúng, đã có test mới cho cả ba truy vấn; đã bỏ
  MinLimit ở trục doanh thu và CCU); Bước 2 đã lập bảng đối chiếu
  đầy đủ ở docs/DoiChieuYeuCauDoAn.md (thiếu trước khi nộp:
  publish self-contained, báo cáo Word/PDF, video demo); Bước 3
  đã áp FrostyTheme.ApplyAll cho 14 form Admin/Publisher/Shared
  độc lập chưa theme. Toàn bộ 75/75 test đạt. Giao diện ghi
  Chưa kiểm cho đến khi người dùng nói "chụp đi".
- [x] **T8. Hoàn thiện** — đổi "★ N lượt đánh giá" thành mức đánh giá tính
  từ Review.IsRecommended, ví dụ "Rất tích cực (N)" (DB seed tối đa 20
  review/game nên số này khác SteamReviewCount — cần ghi chú khi hiển thị).
  Seed tên nhà phát hành thật vào trường hiển thị thay "Nhà phát hành
  Alpha/Beta". Thêm trạng thái trống có hướng dẫn (giỏ, thông báo) và
  khung chờ khi tải ảnh.
  Cập nhật T8 (21/12/2026): Đạt — huy hiệu/nhãn đánh giá ở Trang chủ, thẻ
  game, hàng Tìm kiếm/Wishlist dùng `ReviewBadge` (mức theo tỉ lệ mẫu
  review trong DB, số hiển thị ưu tiên `SteamReviewCount`); cột lưới Tìm
  kiếm đổi tên "Đánh giá". Nhà phát hành thật cho 30 game phổ biến nhất
  qua `SeedData/steam-publishers.json` + backfill `PublisherId` (kiểm
  chứng SQL: 30 game đã map, hero hiện "Valve"); game chưa map đi qua
  `FrostyTheme.DisplayPublisher` nên không còn "Alpha/Beta". Trạng thái
  trống có nút "Về cửa hàng": Giỏ hàng, Thông báo, Wishlist (đã chụp
  1920 + 1280). Hàng Tìm kiếm không còn hiển thị ngày lấy từ CreatedAt
  (entity không có ReleaseDate thật). Khung chờ ảnh: nền panel giữ
  nguyên khi cache rỗng (không trắng). Chưa đạt nhỏ: nút "Làm mới" dạng
  ToolStripButton ở Thông báo vẫn hiện dạng chữ trơn (có từ trước lượt
  này); hero ở 1280 còn cắt nhẹ mép phải hàng thumbnail. T5c: nút mũi
  tên ‹ › ở trang chi tiết đã đặt `Name` = MediaPrevButton/
  MediaNextButton (Button WinForms không có AutomationId) để kiểm chứng
  bằng UIA InvokePattern — lượt này không mở trang chi tiết lần nào nên
  chưa có ảnh bấm mũi tên thật.
  Cập nhật T8b (21/12/2026): nút "Làm mới" ở Thông báo đã thành
  FrostyButton của theme; dòng nhà phát hành trống được ẩn ở hàng game
  lẫn trang chi tiết; mức đánh giá của 30 game phổ biến dùng
  `positiveRatio` trong `SeedData/steam-meta.json` (thay
  steam-publishers.json) vì mẫu tối đa 20 review/game lệch nhãn Steam
  (PUBG, Apex, R6 Siege, HELLDIVERS 2, Garry's Mod, Elden Ring). Hero ở
  1280 vẫn cắt mép phải sau 2 lần sửa — ghi Chưa đạt, nguyên nhân và
  hướng xử lý tiếp ở STEAM_UI_GUIDE_2.md.
  Cập nhật T8c (21/12/2026): đã thử thêm 3 lần sửa trong
  StorefrontForm.cs (LayoutPageContent đặt rộng trước + SizeChanged;
  DockTop tự co; Left/Width trực tiếp + PerformLayout) — vẫn chưa đạt
  kịch bản thu/phóng cửa sổ: log đo cho thấy không sự kiện layout nào
  chạy tới form trang chủ sau khi cửa sổ đổi kích thước trong harness
  (mở thẳng ở đúng kích thước thì đạt). Chi tiết nguyên nhân đã loại
  trừ ở STEAM_UI_GUIDE_2.md mục T8c.
  Cập nhật T8d (21/12/2026): thanh cuộn tối đã áp cho mọi panel cuộn
  trong player UI qua hàm chung của DarkScrollPanel (Trang chủ đã chụp
  xác nhận hết thanh cuộn trắng); tên hero HELLDIVERS™ 2 ở 1280 hiện
  đủ, tên dài hơn (Rainbow Six Siege) vẫn mất phần sau dòng đầu sau 2
  lần sửa — ghi Chưa đạt một phần; Bước 3 (kích thước cửa sổ) bỏ qua
  vì chưa xác nhận lỗi trên máy thật — ghi "giới hạn công cụ chụp" ở
  STEAM_UI_GUIDE_2.md mục T8d.

## Cách kiểm chứng ngầm (không ảnh hưởng màn hình người dùng)

Đặt `PIPEHUB_OFFSCREEN=1` trước khi khởi động Pipe_Hub.UI (Login/Main tự
đặt ở (-3200,-200)), điều hướng bằng UIAutomation (InvokePattern trên
MenuItem/Button), chụp bằng PrintWindow (PW_RENDERFULLCONTENT). Không dùng
SetCursorPos/SetForegroundWindow/thu nhỏ cửa sổ khác. Script chụp hàng loạt
đã dùng cho pics/: xem cấu trúc trong pics/STRUCTURE.md.

## Cập nhật T13 (23/12/2026) — tinh chỉnh khung trên cùng, hero/thẻ, chi tiết, giỏ, nền, font, Dashboard

Đã sửa code (chỉ Pipe_Hub.UI), build 0 lỗi, test 75/75 đạt. **Chưa chụp kiểm chứng trong lượt này** vì AGENTS.md quy định chỉ chụp khi người dùng nói "chụp đi" trong lượt hiện tại — mọi tiêu chí hiển thị dưới đây ghi "chờ chụp", không ghi Đạt:

1. Khung trên cùng: MenuStrip giữ nguyên (rubric) nhưng thu về chữ 9pt (≈12px) không đậm, màu #8f98a0, hover trắng (FrostyRenderer theo Selected), nền #171a21 trùng thanh tiêu đề, padding 0; thanh nav + sub-nav Trang chủ thống nhất một cỡ chữ (HeaderFont) cho cả tab chọn/chưa chọn, chỉ đổi màu nền khi chọn. Ô tìm Trang chủ: nền SearchBoxBg (#316282 pha mờ), BorderStyle.None, placeholder "tìm kiếm", icon kính lúp 🔍 trong vùng đệm trái 26px (TextBox gốc không bo góc/bán trong suốt được — điểm này chưa đạt trọn vẹn).
2. Hero/thẻ: bỏ nền PanelSoft thừa quanh tên/giá (đồng nhất nền Panel), PriceBlock một dòng "-X% | giá gốc gạch | giá sale" ở góc dưới-phải hero, chip #4c6b22/#a4d007, giá sale #beee11, nút "Xem chi tiết" kiểu phụ #417a9b→#2a475e; thẻ căn thẳng thụt trái 8px, badge rỗng thu chiều cao thẻ 214→192. Thể loại: GIỮ ListBox OwnerDraw (thay hẳn bằng checkbox sẽ giảm minh chứng ListBox phục vụ rubric Ch.3) nhưng vẽ thêm ô ☐/☑, hover đổi nền, bỏ focus rectangle — scrollbar qua ApplyDarkScrollTheme như cũ.
3. Trang chi tiết: khung mua là GradientPanel gradient #4b5a2f→#242f1f bo góc 8 (vẽ trong OnPaintBackground để nhãn trong suốt lấy đúng nền), giá/badge bên phải, Thêm vào giỏ xanh lá trong khung, số dư ví nhỏ trong khung; hàng Wishlist/AI Check/Trailer cùng kiểu nút phụ, cùng bề rộng 186, một hàng khoảng cách đều 8px; chữ mô tả/mô tả ngắn đo trừ 6px mép phải và cộng 6px chiều cao.
4. Giỏ hàng: hàng 72px (~70px), tên căn giữa dọc, giá căn phải + giữa dọc (đã có), Xóa nhỏ; khung Tổng ước tính giữ nguyên 300px; nền vùng trống/trạng thái 1–2 món dùng màu Panel liền với vùng danh sách thay cho Page đặc.
5. Nền toàn cục: PaintPageGradient (#1b2838→#171a21) gắn cho Trang chủ/Chi tiết/Giỏ để hai bên cột nội dung (940/1200px) không còn mảng đen trơn do BackColor Page đặc che gradient của MainForm. Dải đen ~8px mép trái và đường trắng mảnh đáy cửa sổ: không tìm thấy Border/Padding tương ứng trong code (StatusStrip viền dùng màu Border) — nhiều khả năng là artifact của PrintWindow/offscreen; kết luận cuối cần ảnh chụp lượt sau.
6. Font: thêm hệ cỡ dùng chung trong FrostyTheme (PageTitleFont 18B, SectionTitleFont 11B, BodyFont 9.5, CaptionFont 8.5, MenuFont 9) và thay các Font lẻ ở các form đã chạm (MainForm, Storefront, GameDetail, Cart).
7. Dashboard: đặt Size tường minh 560x300/1100x300 cho 3 biểu đồ lúc tạo; thêm RefreshChartsAfterLayout (ép Size theo panel + Update/Invalidate) gọi từ Shown qua BeginInvoke và sau khi gán dữ liệu. **Chưa kiểm chứng bằng ảnh** — nếu chụp lại vẫn trống ở khung đầu 1920 thì ghi "Chưa đạt" kèm tên ảnh theo yêu cầu.

### T13 — Kết quả chụp kiểm chứng ngầm (24/12/2026)

Chụp ngầm PIPEHUB_OFFSCREEN=1 + UIA/PrintWindow ở 1920 và 1280 (107–124 player, 10–11 admin, 11–12 publisher; xem pics/INDEX.txt). Tự xem từng ảnh, đối chiếu từng mục — kết quả:

1. **Khung trên cùng — Đạt** (trừ bo góc ô tìm): MenuStrip chữ xám nhỏ trên nền trùng thanh tiêu đề, nav một hàng thống nhất kiểu tab chọn ở mọi trang (107/108 CỬA HÀNG, 113 THƯ VIỆN, admin TỔNG QUAN, publisher THỐNG KÊ), ô tìm nền #316282 mờ + 🔍 + placeholder "tìm kiếm" (107, 108). Ô tìm vẫn vuông góc do TextBox gốc không bo được — ghi Chưa đạt riêng ý bo góc.
2. **Hero/thẻ — Đạt phần hero/thẻ, Chưa đạt phần Thể loại**: hero không còn ô tối thừa, giá một dòng góc dưới-phải, "Xem chi tiết" nút phụ xanh dương, thẻ không còn ô tối cuối dòng đánh giá (107, 108 — đã sửa AutoSize badge). Riêng ListBox Thể loại: các dòng chủ yếu không vẽ trong ảnh chụp (chỉ thấy một dòng có ô checkbox ở đáy hộp) — lỗi có từ trước T9 (ảnh 70-t9 cùng hiện tượng), log DrawItem chỉ ghi item 0; đã thử Invalidate/Refresh không khắc phục. Hover của ListBox không kiểm được bằng ảnh tĩnh — Chưa kiểm.
3. **Trang chi tiết — Đạt**: khung mua một khối gradient thống nhất, chip giảm giá có nền, giá "297.000đ" đủ chữ, mô tả ngắn/mô tả không còn cắt mép phải ở cả 1920 (111) và 1280 (112); hàng Wishlist/AI Check/Trailer cùng kiểu nút phụ (1920 thấy đủ một hàng; 1280 nằm dưới fold, cuộn mới thấy hết).
4. **Giỏ hàng — Đạt**: hàng ~72px, giá căn phải và giữa dọc, nút Xóa nhỏ; khung Tổng ước tính cố định 300px; giỏ 1 món (115, 116) nền dưới liền mạch gradient, không mảng đen trơn; giỏ 3 món (123, 124) tên đủ không cắt, cảnh báo số dư xuống dòng đủ sau khi nâng chiều cao nhãn.
5. **Nền toàn cục + dải đen/trắng — Đạt sau sửa**: nav trải hết chiều ngang, nền trang gradient #1b2838→#171a21 ở các trang đã gắn PaintPageGradient, cột nội dung căn giữa. Dải đen ~8px mép trái là **artifact chụp toàn cửa sổ** (phần non-client 9px vẽ đen; ảnh client-only 107-t13-store-1920-clientonly.png sạch, cửa sổ 1920 vs client 1902). Đường trắng mảnh đáy cửa sổ nằm **trong client-area** (pixel #FFFFFF tại hàng viền StatusStrip) — đã sửa FrostyRenderer.OnRenderToolStripBorder vẽ bằng màu Border; đo lại: không còn hàng trắng, viền thành #2A475E.
6. **Font — Đạt**: hệ cỡ Segoe UI dùng chung trong FrostyTheme đã áp ở các form đã chạm (nav/sub-nav không còn đổi cỡ khi chuyển tab).
7. **Dashboard — Chưa đạt (khung đầu)**: Admin 1920 khung đầu vẫn chỉ hiện trục mặc định 0–10 dù KPI đúng (admin/10-t13-dashboard-1920.png) sau 3 cách sửa (Size tường minh, Shown/BeginInvoke, ép đổi cỡ ±1px hai nhịp/tháo Dock); resize cửa sổ thật thì biểu đồ hiện đủ ngay trong cùng phiên (admin/11-t13-dashboard-1280.png) — dữ liệu/trục đã đúng từ T12, lỗi còn lại là LiveCharts không đo lại ở khung đầu khi cửa sổ offscreen không được kích hoạt. Publisher: điều hướng **Đạt** — mở đúng trang Thống kê, tab THỐNG KÊ sáng đúng kiểu (publisher/11-t13-dashboard-1920.png, 12-t13-dashboard-1280.png), không còn kẹt ở Game của tôi; biểu đồ khung đầu trống như Admin — **Chưa đạt** phần biểu đồ.

Lỗi phát hiện thêm khi chụp: Trang chủ mở lần đầu trống trong offscreen do form con WindowState=Maximized không dock-fill — đã sửa EmbedForm ép Normal (ảnh 107 bản đầu chụp toàn gradient trống, sau sửa hiện đúng). Build 0 lỗi, test 75/75. Đã tắt toàn bộ tiến trình Pipe_Hub sau khi chụp và kiểm tra không còn tiến trình sót; appsettings.json trong thư mục bin đã khôi phục về Database=PipeHubDb.

### T14 — Sửa 5 lỗi (24/12/2026)

1. **Một StatusStrip**: ẩn (Visible=false) StatusStrip riêng của mọi form trang nhúng (Storefront, Cart, Search, Library, Wishlist, Thông báo, Thành tích, Dashboard, Support, Chat, Map, Báo cáo, BaseCrudForm...); chỉ còn StatusStrip của MainForm: SizingGrip=false, chữ CaptionFont màu #8f98a0. Kiểm chứng ảnh 125–131: đáy cửa sổ chỉ còn một thanh mỏng.
2. **Thư viện**: DbSeeder.SeedPlayer1DemoLibraryAsync (chạy mỗi khởi động, idempotent) thêm 5 game Steam có đủ ảnh (ELDEN RING, Cyberpunk 2077, HELLDIVERS 2, Terraria, Portal 2) cho player1 kèm PlaySession mẫu — không xóa dữ liệu cũ, thư viện nay có 7 game (ảnh 128/129). Dải "Làm mới" thay bằng nút nhỏ "↻ Làm mới"; F5 đã có từ trước (RegisterShortcut) giữ nguyên.
3. **ListBox Thể loại**: log tạm ghi Items.Count=194, ItemHeight=24 (managed) nhưng LB_GETITEMHEIGHT native=0, TopIndex=0, ClientSize=163x226, IntegralHeight=True lúc chạy (initializer không đặt), DrawMode=OwnerDrawFixed; trong mọi lần vẽ chỉ item 0 được gọi DrawItem. Đã thử IntegralHeight=false, Invalidate/Refresh, đặt lại ItemHeight, gửi LB_SETITEMHEIGHT, tái tạo handle, OwnerDrawVariable+MeasureItem — đều chỉ vẽ item 0, handler không ném ngoại lệ. Sửa bằng DrawMode.Normal (vẫn giữ ListBox): Windows tự vẽ toàn bộ items, scrollbar tối qua DarkMode_Explorer; đánh đổi mất glyph checkbox/hover tự vẽ của T13. Đã gỡ toàn bộ log tạm. Ảnh 125/126.
4. **Tab đang chọn**: bỏ cách tự vẽ NavButton (làm vỡ AutoSize, chữ chồng lấp — đã thử và hoàn nguyên); dùng Button thường với TabStop=false + chuyển focus về vùng nội dung sau khi bấm/đổi trang. Ảnh 127: tab CỬA HÀNG ở trang chi tiết không còn viền, giống hệt trạng thái chọn ở trang chủ (125).
5. **Hero/Giỏ**: nút Xem chi tiết và khối giá hero cùng tâm chiều dọc hàng đáy 52px (125/126). Giỏ hàng: ẩn StatusStrip riêng cũng xóa luôn hai mảng lệch màu ở góc dưới (130/131); ba nút phải giãn đều 8px.
Build 0 lỗi, test 75/75. Đã tắt hết tiến trình Pipe_Hub sau khi chụp.

### FINAL — Kiểm tra chốt trước khi nộp (24/12/2026)

1. **ListBox Thể loại 194 mục**: GetAllGenres hợp nhất GenreNames (game Steam không có dòng GameGenres nào — bảng chỉ có 4 thể loại gốc và 5 dòng liên kết của game cơ sở) với toàn bộ thẻ trong CapsuleTagsJson → 193 thẻ phân biệt (193 = đếm trực tiếp bằng OPENJSON trên 149 game Steam) + "Tất cả" = 194. Đây là tag Steam (FPS, PvP, Difficulty...) chứ không phải thể loại. **Chưa sửa dữ liệu/code** — đề xuất chờ duyệt: Phương án A (khuyến nghị, chỉ sửa StorefrontForm): thêm từ điển ánh xạ tag→thể loại chuẩn (FPS/Shooter→Action, RPG→RPG, Strategy→Strategy, Sports/Racing→Sports...), mỗi game lấy tối đa 2 thể loại chuẩn, danh sách còn "Tất cả" + khoảng 6–10 mục; Phương án B: backfill GameGenres cho game Steam theo cùng ánh xạ rồi UI chỉ dùng GenreNames (đúng lâu dài nhưng đụng dữ liệu, cần script backfill + kiểm thử lại lọc).
2. **5 game seed của player1**: đủ 5 đơn Completed ORD-DEMO-{appid} (Elden Ring 990.000đ, Cyberpunk 297.000đ giá sale, HELLDIVERS 2 1.000.000đ, Terraria 142.000đ, Portal 2 140.000đ), 10 PlaySession (2/game). **Không có giao dịch ví tương ứng** (0 dòng Transactions ORD-DEMO) — theo thiết kế lúc seed ở T14 (chỉ tạo Order/OrderItem/PlaySession). Doanh thu báo cáo từ Orders = 3.863.000đ khớp KPI Dashboard; sổ ví vẫn cân bằng (202.000đ = tổng giao dịch) vì đơn demo không qua ví — lệch khái niệm đúng bằng tổng 5 đơn demo (2.569.000đ). Chạy ứng dụng 2 lần: số đơn demo cố định 5, tổng đơn player1 cố định 7 — seed idempotent, không trùng.
3. **Dashboard khung đầu**: kiểm tra cả khi maximize (ShowWindow SW_MAXIMIZE trong harness chụp ngầm — cửa sổ được khôi phục và đưa về (-3200,-200) ngay sau khi chụp). Trước sửa: trống ở cả Normal lẫn maximize. Đã sửa: tắt AutoUpdateEnabled lúc tạo chart, chỉ bật lại sau khi gán dữ liệu, đồng thời tạo lại toàn bộ control biểu đồ một lần sau bind (mang nguyên Series/Axes) để lần vẽ đầu đo với dữ liệu thật. Sau sửa: Admin và Publisher hiện đủ 3 biểu đồ ngay khung đầu khi maximize (admin/12-final-dashboard-max.png, publisher/13-final-dashboard-max.png) và cả ở cửa sổ thường 1920 (admin/10-t13-dashboard-1920.png chụp lại).
Build 0 lỗi, test 75/75, không còn tiến trình Pipe_Hub sau khi chụp.

### FINAL-B — Phương án B thể loại + giao dịch demo + chú thích biểu đồ tròn (24/12/2026)

- **Backup trước khi sửa dữ liệu**: `PipeHubDb-backup-final-b1.bak` (14,1MB) tại `C:\Users\admin\AppData\Local\Temp\opencode\`.
- **Mục 1**: DbSeeder.BackfillSteamGenresAsync (idempotent, chạy mỗi khởi động ở cả nhánh DB cũ và DB mới) tạo mới 4 Genre chuẩn còn thiếu (Adventure, Simulation, Horror, Puzzle — cùng 4 sẵn có Action/RPG/Strategy/Sports thành 8) và backfill GameGenres cho game Steam theo từ điển tag→thể loại, tối đa 2 thể loại/game theo thứ tự thẻ. Kết quả trên PipeHubDb: 253 dòng liên kết, 148/149 game Steam được gắn (Action 75, Adventure 69, Simulation 33, Strategy 25, RPG 25, Horror 25, Puzzle 1, Sports 0), tối đa 2/game. **Game không ánh xạ được duy nhất: Among Us** (thẻ chỉ gồm Casual/Multi-player/PvP/Co-op — không có thẻ thể loại nào trong từ điển). GameMapping.GetGenreNames bỏ fallback thẻ capsule; StorefrontForm.GetAllGenres, SearchService (bộ lọc thể loại, SearchText, GenresText) chỉ dùng GenreNames; breadcrumb chi tiết dùng GenreNames. Biểu đồ tròn đã dùng GameGenres từ trước nên tự nhận dữ liệu mới.
- **Mục 2**: DbSeeder.EnsureDemoWalletTransactionsAsync (gọi cuối SeedPlayer1DemoLibraryAsync, idempotent theo mô tả chứa ORD-DEMO-) thêm 1 giao dịch nạp 2.569.000đ (trước đơn sớm nhất) + 5 giao dịch mua trừ dần đúng giá từng đơn, mô tả theo mẫu app "Mua game {tên} - đơn {mã}". Số dư player1 giữ nguyên 202.000đ và tổng sổ giao dịch Success vẫn bằng 202.000đ; doanh thu từ Orders không đổi 3.863.000đ. Chạy seed 2 lần: đơn demo 5, giao dịch demo 6, dòng GameGenres 253 — không tạo trùng.
- **Mục 3**: PieChart đặt LegendPosition=Right + LegendTextPaint sáng (#c7d5e0), truyền tiếp sang control tạo lại trong RecreateCharts. Ảnh 12/13-final-dashboard-max.png: chú thích đủ 7 thể loại có game kèm số liệu trên lát cắt.
Build 0 lỗi, test 75/75, không còn tiến trình Pipe_Hub sau khi chụp.

### Đợt A+B — Làm lại Trang chủ theo PipeWeb (25/12/2026)

- **Đợt A (mục 1–4)**: MainForm có logo ● PIPE HUB, nav gạch chân kiểu PipeWeb (NavButton tự vẽ, bề rộng đo tường minh), tab THÔNG TIN + LIBRARY, avatar chữ đầu; thêm OpenExplorePage/OpenWishlistPage/OpenInfoPage/OpenChatPage/OpenSupportPage. Bộ lọc + lưới thẻ chuyển sang trang riêng ExploreForm (giữ ListBox Thể loại cho rubric, phân trang 30 + Xem thêm, hover trailer/hộp thông tin). Trang Thông tin tối giản InfoForm. Lưới Ưu đãi 4x2 tự vẽ DealsGridControl; hero tuyển chọn spotlight→special→discount→tên, khối giá xếp chồng phải; thanh phụ 4 tab có tác dụng thật + nút Yêu thích/Giỏ hàng kèm số đếm; cột nội dung 1400px.
- **Đợt B — migration**: thêm cột ReleaseDate + Platform vào Games (migration 20261225071805_AddGameReleaseDatePlatform, backup PipeHubDb-backup-dot-b.bak trước khi áp), DbSeeder.BackfillReleasePlatformAsync điền từ steam-samples.json theo FrostyKey (idempotent, chỉ điền ô trống). Kết quả trên PipeHubDb: 149/149 game Steam có cả hai trường.
- **Đợt B — mục 5/7/8** (bỏ mục 6 Lịch cá nhân vì web tự chế lịch luân phiên, không có dữ liệu thật): rail “Gợi ý dựa trên các game bạn chơi” chấm điểm theo thể loại + thẻ capsule của game đã sở hữu/yêu thích (fallback giảm giá/spotlight như GetRecommendedGamesAsync của PipeWeb); rail “Bạn đã chơi {game chơi nhiều nhất}” cùng thể loại, tối đa 5, ẩn khi chưa sở hữu game nào; cụm 3 tab (Mới phát hành phổ biến/Bán chạy nhất/Ưu đãi Giáng sinh theo ListGroup new/hot/sale, tối đa 10/tab) + ô xem trước 35% (mô tả bỏ HTML, đánh giá Steam thật từ steam-meta, thể loại, ảnh chụp) — hàng hiện nền tảng · Ngày phát hành (ẩn phần thiếu), tối đa 3 pill thể loại.
- Chưa publish/đóng gói lại sau Đợt A+B; lỗi cuộn/hover trên màn hình thật chờ người dùng tự kiểm (không dùng ảnh PrintWindow làm bằng chứng).
Build 0 lỗi, test 75/75.

### Nâng cấp quyền Publisher trên tài khoản Player (28/12/2026)

- Backup trước migration: `PipeHubDb-backup-partner.bak`; migration `20261228015309_AddUserCanPublish` thêm cột `Users.CanPublish` (bit, mặc định false) — **không đổi Roles** (vẫn Admin/Publisher/Player).
- Admin → Quản lý người dùng: thêm cột "Quyền phát hành" + nút "Cấp quyền phát hành" (`IUserManagementService.SetPublishAccessAsync`), chỉ áp dụng cho Role Player, idempotent, không tạo thêm ví, ghi log `GrantPublishAccess`/`RevokePublishAccess`.
- `CurrentUserContext`: thêm `CanPublish` + `HasPublisherAccess = IsPublisher || CanPublish`; `LoginForm` truyền `user.CanPublish` vào `SetUser(..., bool canPublish = false)` (giữ tương thích mọi test cũ).
- BLL: luồng mua/chơi (CartService/OrderService.CreateOrder/GamePackageService) **giữ nguyên `IsPlayer`** nên tài khoản nâng cấp không mất quyền Player; các kiểm tra Publisher đổi sang `HasPublisherAccess` kèm ownership `game.PublisherId == UserId`. Tách riêng: `GameService.GetAllVisibleAsync`/`GetByIdAsync` và `SearchService` chỉ hiện `Approved` với tài khoản nâng cấp (không lộ Draft của chính mình ở cửa hàng), `OrderService.GetByIdAsync` không cắt đơn mình mua của hãng khác.
- UI: `MainForm` dựng cộng dồn menu Player + "Nhà phát hành", nav có thêm `│ GAME CỦA TÔI`, mặc định vẫn vào Cửa hàng; Publisher thuần giữ nguyên nav/menu cũ.
- Test mới `PublisherCapabilityTests` (4 test) → tổng 124/124 đạt. Đã cấp thử `CanPublish=1` cho `player1` để kiểm chứng đăng nhập (`pics/player/150-dual-account-store-1920.png`, `151-dual-account-publisher-1920.png`); có thể thu hồi từ giao diện Admin.

### Sở hữu game kiểu Steam — GameKey chỉ là tuỳ chọn (28/12/2026)

- Backup trước thay đổi: `PipeHubDb-backup-steam.bak`. **Không cần migration DB.**
- Bằng chứng sở hữu duy nhất: `OrderItems` thuộc `Order.Status = Completed` của user (đã là nền tảng của `LibraryService` và `GamePackageService`). Thêm `Ownership.OwnsAsync` (loại trừ `excludeOrderId` khi gọi trong `OrderKeys.AssignAsync` để không tự coi đơn hiện tại là đã sở hữu).
- `OrderKeys.AssignAsync`: game trả phí **không còn bắt buộc `GameKey.Available`**; nếu còn mã thì gắn 1 mã vào đơn (xem/xuất trong Lịch sử đơn), nếu hết mã thì bỏ qua, đơn vẫn `Completed`. Game miễn phí vẫn sinh mã nội bộ `PIPE-FREE-…`.
- `CartService` / `OrderService.PurchaseAsync` / `ReviewService`: kiểm tra đã sở hữu bằng `OrderItems + Completed` thay vì `GameKeys.Activated`; bỏ chặn trước checkout theo tồn kho mã.
- UI: bỏ thông báo "Hết mã / Tạm hết mã kích hoạt" ở Trang chi tiết, Giỏ hàng, Wishlist, Checkout, Duyệt game, Phát hành; cột "Kho mã" thành "Mã key (tuỳ chọn)". `KeyService`/`KeyGeneratorForm` vẫn giữ để sinh/nhập/xuất key làm kênh phụ.
- Test: cập nhật 8 test cũ theo hợp đồng mới + thêm `SteamOwnershipTests` (mua game 0 mã → vào Thư viện, đánh giá được, chặn mua trùng). Tổng **125/125 đạt**.
- Kiểm chứng trên bản sao DB `PipeHubDbSteamCheck`: `player1` mua `Garry's Mod` (120.000đ, 0 mã key) thành công — đơn `ORD-20261228023850-5642` `Completed`, ví 202.000đ → 82.000đ, không sinh `GameKey` (`pics/player/152-steam-ownership-buy-1920.png`). Bản sao đã xoá, DB chính không bị thay đổi bởi lượt test này.

### Bổ sung thông tin game seed mẫu (28/12/2026)

- Backup: PipeHubDb-backup-coremeta.bak. DbSeeder.BackfillCoreGameMetadataAsync (idempotent, chạy cả hai nhánh DB) điền SystemRequirementsJson bằng lại BuildSyntheticRequirementsJson có sẵn và CapsuleTagsJson từ Tags+Genres đã gắn trong DB cho game không có FrostyKey.
- Kết quả: 156/156 game có cấu hình hệ thống; 154/156 có capsule tags (2 game không có Tag/Genre trong DB giữ trống: Space Explorer đang Pending và game test b). **Không bịa** ReleaseDate, Platform, CoverImagePath, ScreenshotsJson, TrailerUrl cho 7 game hư cấu này — UI tự ẩn dòng thông tin thiếu. Chạy seed 2 lần không đổi dữ liệu; test 125/125 đạt.

### Đổi thiết kế nâng cấp: cấp quyền phát hành = đổi Role lên Publisher (28/12/2026)

- Theo yêu cầu: **chỉ Role Publisher mới được phát hành game**; Admin → "Cấp quyền phát hành" giờ đổi `Users.RoleId` sang `Publisher` (và giữ `CanPublish=1` để đánh dấu tài khoản nâng cấp), không tạo/add ví mới. Thu hồi trả về `Player` (chỉ áp dụng cho tài khoản đã nâng cấp).
- Để không mất chức năng người chơi sau khi đổi Role: thêm `CurrentUserContext.HasPlayerAccess = IsPlayer || IsPublisher`, thay cho `IsPlayer` ở `CartService`, `OrderService`, `OrderService.VietQr`, `GamePackageService`, `GameService`, `KeyService`, `MainForm`, `SupportForm`. `HasPublisherAccess = IsPublisher` (không còn cấp quyền phát hành chỉ bằng cờ).
- `MainForm`: mọi tài khoản không phải Admin đều có menu + nav Player (Cửa hàng/Thư viện/Hồ sơ/Ví/Thông tin), Role Publisher có thêm menu "Nhà phát hành" + nav `│ GAME CỦA TÔI`. **Bỏ tab "BỘ CÀI" khỏi nav Admin** (mục "Duyệt bộ cài" vẫn còn trong MenuStrip → Quản trị).
- Hộp xác nhận cấp/thu hồi quyền rút gọn còn 1 dòng. Backup `PipeHubDb-backup-rolepub.bak`; đồng bộ `CanPublish=1` → `Role=Publisher` cho `player1`, `Hung521`. Kiểm chứng: `pics/admin/153-admin-no-bocai-1920.png`, `pics/player/154-publisher-role-1920.png` (status `Vai trò: Publisher`, ví 202.000đ, đủ cả hai nhóm chức năng). Test 125/125 đạt.

### Quản lý game, doanh thu và giao dịch vật phẩm

- Admin mở **Tổng quan** để xem doanh thu bán game và vật phẩm, số người chơi đồng thời, lọc giao dịch, xuất Excel/PDF và đối chiếu EF với ADO. Biểu đồ tháng và CCU có kỳ riêng. Các thẻ doanh thu và tệp xuất tính theo bộ lọc hiện tại.
- **Quản lý game** có biểu đồ thể loại, số game chờ duyệt, số mã còn lại và quản lý vật phẩm. Admin vẫn duyệt bộ cài trong menu Quản trị. Publisher mở **Game của tôi**, chỉ quản lý sản phẩm được giao và có thể xem báo cáo riêng trong menu Báo cáo.
- Người chơi chọn **Thư viện → Game → Vật phẩm**. Mỗi xác nhận mua một đơn vị theo giá hiện hành. Kiểm tra đơn game đã hoàn tất, tài khoản, giá và ví trong cùng giao dịch. Vật phẩm đã ngừng bán vẫn còn trong danh sách của người đã mua.
- Ảnh cửa sổ thử lưu tại [pics/checks/revenue-items](../pics/checks/revenue-items/). Thẻ giới thiệu là ảnh kiểm tra bố cục. Chưa xác nhận tương tác rê chuột, cuộn hoặc phát video trực tiếp.
- Hướng dẫn cài và chạy thử trong [Setup/README.md](../Pipe_Hub.UI/Setup/README.md).
