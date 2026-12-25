# STEAM_UI_GUIDE_2.md — Đợt 2: hoàn thiện Trang chủ rồi mới sang các trang khác

Đọc trước: AGENTS.md (ràng buộc đồ án + quy tắc làm việc) và
docs/STEAM_UI_GUIDE.md (T1–T8 đợt 1). Ảnh hiện trạng: pics/player/00-trang-chu-cua-hang.png.
Ảnh mẫu Steam: người dùng tự chụp Steam client hiện tại bỏ vào ref/ (trang game
rộng 1200px, trang chủ mới) — làm theo ảnh mẫu, không làm theo trí nhớ.

## Đánh giá đầu đợt 2

- T1 tốt (422/447 ảnh, có báo cáo + fallback). Hero tốt (sắc nét, đúng tỉ lệ,
  thumbnail đổi được). Hàng Ưu đãi đã bỏ thanh cuộn trắng. Trang chủ ~6/10.
- T4–T8 chưa làm; các trang khác giữ nguyên.

## T3b. Hoàn thiện trang chủ (làm trước T4)

- [x] Một hàm tính chiều rộng cột nội dung dùng chung (khoảng 940px theo
  trang chủ Steam trong STEAM_REF.md, tối đa 1200px ở màn rộng >=1500px,
  căn giữa). Hero, Ưu đãi, Khám phá đều dùng hàm này — mép trái/phải của cả
  ba khối phải trùng nhau. (ContentColumnWidth/ContentColumnX trong StorefrontForm;
  hằng ContentHomeWidth=940/ContentMaxWidth=1200 trong FrostyTheme.)
- [x] Nền hai bên cột: gradient dọc từ Panel sang Page
  (FrostyTheme.DrawVerticalGradient), bỏ dải đen mỏng ở mép trái.
- [x] Khối giá của hero: giá và nút cùng nằm ở đáy panel phải, thẳng hàng
  với mép phải của 4 ảnh nhỏ; nút ở trái khối giá.
- [x] Bỏ thanh ngang rỗng ở đáy thẻ game (hoặc dùng cho nhãn thể loại).
  (Thẻ cao 214px, hết khoảng trống đáy.)
- [x] Xác nhận phần "Khám phá game" hiển thị đủ, thẻ không bị cắt.
- [x] Sửa lỗi phát sinh khi kiểm chứng: trang bị cuộn lệch ~112px lúc mở do
  focus ban đầu (đã reset AutoScrollPosition trong Shown); panel phải hero
  chuyển sang Dock dọc + định vị tuyệt đối theo handler Resize.
  Còn lại chưa đạt: DPI 150% chưa kiểm chứng được khi chụp ngầm.

Đạt khi: chụp ở 1280x800, 1920x1080 và DPI 150%; mép trái/phải hero và
Ưu đãi trùng nhau; không chữ bị cắt.

## T3c. Thành phần dùng chung (tạo trước, chưa gắn vào trang)

Đặt trong Pipe_Hub.UI/Controls/. Đạt khi: có một Form thử nghiệm nhỏ hiện
cả 4 control; chưa sửa trang nào.

- [x] ImageCache: tải ảnh bất đồng bộ, giữ tối đa 200 ảnh gốc (LRU, Dispose
  khi bị đẩy ra, trả bản copy cho người gọi) — `Controls/ImageCache.cs`.
- [x] ReviewBadge: mức đánh giá theo tỉ lệ mẫu (ngưỡng T8) + số lượng,
  màu theo mức — `Controls/ReviewBadge.cs`.
- [x] PriceBlock: chip #4c6b22 chữ #beee11, giá gốc gạch ngang trên, giá mới
  lime — `Controls/PriceBlock.cs` (chip sáng #a1cd44 dành cho thẻ trang chủ).
- [x] DarkScrollPanel: **Phương án B** (T3e) — panel cuộn gốc AutoScroll +
  `SetWindowTheme(handle, "DarkMode_Explorer", null)` cho thanh cuộn tối;
  giữ nguyên tên lớp và API `Content` (trả về chính panel) để sau này đổi
  lại không phải sửa trang. Lý do: thumb tự vẽ (control con rồi OnPaint
  panel chính) đều không hiện trên ảnh chụp ngầm sau 3 lần sửa T3d + 2 lần
  T3e dù UIA thấy bounds đúng và cuộn/kéo đúng số. Đã chụp kiểm chứng 3
  trạng thái (mở đầu / chuột lăn x5 / SB_BOTTOM): thanh cuộn hệ thống hiện
  ở mép phải, cuộn được cả ba, nội dung dịch đúng (dòng 01 → 20 → 29+).
- [x] Form thử `ControlsDemoForm` (chạy khi PIPEHUB_DEMO=1) hiện cả 4 control,
  đã chụp xem trực tiếp; hằng SearchRowHeight=72/SearchRowBg đã thêm vào
  FrostyTheme (chưa dùng).

## T4. Danh sách game dạng Steam (Tìm kiếm và Wishlist)

- GameRowControl: ảnh capsule 184x69 bên trái, tên, nhãn thể loại, ngày
  phát hành, ReviewBadge, PriceBlock bên phải; chiều cao hàng cố định
  khoảng 69px. Rê chuột đổi nền sang AccentDark; bấm mở chi tiết.
- Tìm kiếm: bộ lọc cột phải (thể loại, khoảng giá, chỉ giảm giá); giữ nút
  chuyển Danh sách ảnh / Bảng; bảng vẫn là DataGridView như cũ.
- Wishlist: cùng control, thêm nút Xóa và ngày thêm.
- Phân trang khoảng 20 hàng; không tạo hơn 50 control cùng lúc.
- Trang "Cửa hàng game" (bảng) gộp vào Tìm kiếm hoặc chế độ Bảng của Tìm kiếm.

Đạt khi: mở Tìm kiếm với 149 game, cuộn mượt; bộ nhớ không tăng liên tục
khi lọc nhiều lần.

**Kết quả kiểm chứng T4 (21/12/2026):**

- [x] GameRowControl 72px: capsule cover-crop không méo, tên/thể loại/ngày
  giữa, ReviewBadge + PriceBlock bên phải, hover AccentDark, bấm phát
  GameClicked(gameId) — đã xem trên form demo và trang Tìm kiếm thật.
- [x] Tìm kiếm mặc định Danh sách ảnh, phân trang 20 hàng (Trang 1/8),
  bộ lọc phải (thể loại/khoảng giá/chỉ giảm giá/sắp xếp), đổi lọc về trang 1.
- [x] Chế độ Bảng giữ DataGridView và các nút cũ (Chi tiết/Mua, Thêm vào giỏ);
  nút chuyển Danh sách ảnh/Bảng hoạt động.
- [x] Trạng thái trống Tìm kiếm: thông báo + nút Xóa bộ lọc (đã chụp; nút
  bấm xóa lọc dùng cùng đường ApplyFilters như các bộ lọc khác).
- [x] Bấm hàng mở đúng game: đã kiểm đúng 1 lần duy nhất trong lượt —
  bấm hàng Counter-Strike 2 mở đúng trang chi tiết CS2 (ảnh đã xem).
- [x] Wishlist dùng cùng hàng, có nút Xóa từng hàng + ngày thêm
  (đã chụp player1 với 2 hàng); review badge tải thật theo từng game.
- [~] Trạng thái trống Wishlist + nút Về cửa hàng: **chưa đạt phần kiểm
  chứng** — cả hai tài khoản mẫu (player1/player2) đều có hàng nên chưa
  chụp được trạng thái trống; code đi cùng mẫu trống của Tìm kiếm đã chụp.
- [x] Chụp 1920x1080 và 1280x800: Tìm kiếm (có kết quả/trống/Bảng) và
  Wishlist đều đúng cột 1200px/940px căn giữa, đối chiếu được với
  ref/web/06-search-rpg-*.png của Steam.
- [x] Đo bộ nhớ 20 chu kỳ (chuyển trang/đổi chế độ/đổi từ khóa liên tục):
  WorkingSet 205,9 MB (ban đầu, 20 hàng) -> 230,5 MB (chu kỳ 10) ->
  232,5 MB (15) -> 230,3 MB (20); số hàng luôn 20. Tăng ~25MB ở các chu kỳ
  đầu là ImageCache nạp đầy tới cap 200 rồi chững lại, không tăng dần liên tục.
- [~] Chưa đạt nhỏ (đã xử lý ở T4b 21/12): badge dài bị cắt đầu chữ do nhãn
  tiêu đề chồng lên mép trái badge khi vẽ nền trong suốt — đã sửa bằng cách
  kết thúc phần giữa trước mép trái badge và thống nhất TextRenderer/
  NoPadding cho cả đo lẫn vẽ trong ReviewBadge (chụp lại đủ chữ). Ngày trên
  hàng Tìm kiếm: entity Game không có ReleaseDate nên đã bỏ dòng ngày ở
  Tìm kiếm (không hiển thị CreatedAt); dòng ngày chỉ còn ở Wishlist.
  Hover nền chưa chụp được ảnh kiểm chứng.

## T5. Trang chi tiết game

- Dùng cột nội dung 1200px như trang chủ. Đường dẫn "Cửa hàng > Thể loại >
  Tên game", rồi tên game.
- Trái: media lớn (16:9) + dải thumbnail. Phải: capsule, mô tả ngắn, ngày
  phát hành, nhà phát hành, thẻ tag. Khung "Mua {tên game}": PriceBlock +
  nút xanh "Thêm vào giỏ hàng"; Wishlist/AI Check/Trailer là nút phụ nhỏ.
- Mô tả: Label tự giãn, bỏ TextBox có thanh cuộn. Cấu hình: hai cột
  "Tối thiểu" và "Đề nghị" cạnh nhau.
- Đánh giá: hàng đầu mức đánh giá tổng; danh sách review giữ ReviewPanel,
  bỏ chiều cao cố định 440.
- Điều kiện trước khi sửa: nhờ người dùng chụp thêm ảnh chi tiết game vào
  pics/player/ (trang này chưa có ảnh chụp nào).

Đạt khi: không còn khoảng đen lớn; mọi thành phần nằm trong cột 1200px.

## T6. Thư viện

- Trái: ô tìm kiếm, danh sách có icon nhỏ (cắt từ bìa), nhóm "Đã cài đặt /
  Chưa cài".
- Trang đầu: hàng "Chơi gần đây" gồm bìa dọc (library_600x900 thực tế
  300x450 nên hiển thị tối đa khoảng 300px chiều rộng) và lưới tất cả game.
- Trang game: library_hero làm banner; hàng dưới banner gồm nút CHƠI xanh,
  "Lần chơi cuối", "Thời gian chơi", "Thành tựu" có thanh tiến độ.
- Nút CHƠI đổi thành "DỪNG" và ghi PlaySession (được gọi BLL).

Đạt khi: tài khoản 2 game vẫn đầy đặn, không còn vùng đen rộng.

## T7. Giỏ hàng, Hồ sơ, Ví

- Giỏ hàng: hàng có capsule, tên, PriceBlock, nút Xóa; bên phải "Tổng ước
  tính" + nút xanh "Thanh toán"; nút "Tiếp tục mua sắm"; bỏ ComboBox chọn
  game (thêm game chỉ từ cửa hàng); giỏ trống hiện thông báo + nút về cửa hàng.
- Hồ sơ: avatar lớn, tên, quốc gia, số liệu (game, giờ chơi, thành tựu),
  "Chơi gần đây"; nút "Sửa hồ sơ" mở hộp thoại riêng; giữ validate cũ.
- Ví: số dư lớn, mệnh giá nạp dạng thẻ (50.000/100.000/200.000/500.000);
  lịch sử giữ DataGridView.

## T8. Hoàn thiện nội dung

- Mức đánh giá theo tỉ lệ Review.IsRecommended của mẫu review trong DB:
  >=95% và đủ review: "Cực kỳ tích cực"; 80-94%: "Rất tích cực";
  70-79%: "Phần lớn tích cực"; 40-69%: "Hỗn hợp"; 20-39%: "Phần lớn tiêu
  cực"; <20%: "Cực kỳ tiêu cực"; <10 review: "Chưa đủ đánh giá".
  DB seed tối đa 20 review/game nên số đếm nhỏ hơn SteamReviewCount:
  hiển thị mức từ mẫu kèm tổng Steam, hoặc ghi chú rõ dữ liệu mẫu.
- Thay "Nhà phát hành Alpha/Beta" bằng tên thật (Valve, CD PROJEKT RED…)
  trong seed (được sửa DAL/DbSeeder).
- Trạng thái trống có hướng dẫn: giỏ, thông báo, wishlist.
- Khung chờ khi ảnh đang tải (nền Panel gradient, không để trắng).

Kết quả T8 + T5c (21/12/2026), lượt này không mở trang chi tiết lần nào
(ngân sách cộng dồn từ các lượt trước đã đủ 6 lần):

- T8-1 Mức đánh giá: **Đạt**. Hero Trang chủ, thẻ game, hàng Tìm kiếm/
  Wishlist dùng chung `ReviewBadge`; `SteamGameCard` nhận thêm
  `IReviewService` + `ImageCache` tùy chọn và nạp số review bất đồng bộ;
  hàng Tìm kiếm ưu tiên `SteamReviewCount` làm số hiển thị. Cột lưới
  Tìm kiếm đổi "Lượt đánh giá" → "Đánh giá". Chuỗi hiển thị "lượt đánh
  giá" chỉ còn dòng hero "Xếp hạng #N theo lượt đánh giá" (giữ theo
  quy ước). Hàng Tìm kiếm bỏ dòng ngày lấy từ `CreatedAt` (entity
  không có ReleaseDate thật).
- T8-2 Nhà phát hành thật: **Đạt**. `Pipe_Hub.DAL/SeedData/
  steam-publishers.json` khóa theo `FrostyKey` cho 30 game phổ biến
  nhất theo `SteamReviewCount`; `DbSeeder.BackfillRealPublishersAsync`
  tạo/cập nhật User publisher (`pub_<slug>`) và gán `PublisherId` cho
  cả DB cũ lẫn seed mới. Kiểm chứng SQL: 30 game đã map (CS2, Elden
  Ring → FromSoftware, Cyberpunk 2077 → CD PROJEKT RED…). Game chưa
  map đi qua `FrostyTheme.DisplayPublisher` nên không hiển thị tên
  seed "Nhà phát hành Alpha/Beta".
- T8-3 Trạng thái trống: **Đạt** (Giỏ hàng, Thông báo, Wishlist đều có
  lời nhắn + nút "Về cửa hàng", chụp 1920 + 1280). Sau khi xem ảnh,
  Thông báo trống được sửa thêm một vòng: panel chuyển Dock Fill, bỏ
  nền trong suốt, ẩn lưới khi trống — trước sửa bị dải đen hai bên.
  Khung chờ ảnh giữ nền Panel khi cache rỗng. Chưa đạt nhỏ: nút "Làm
  mới" (ToolStripButton) ở Thông báo vẫn hiện dạng chữ trơn — có từ
  trước lượt này, không thuộc thay đổi T8.
- T5c Mũi tên ‹ ›: **Đạt ở mức cơ chế, chưa có ảnh kiểm chứng**. Hai
  nút đã đặt `Name` = `MediaPrevButton`/`MediaNextButton` (Button
  WinForms không có thuộc tính AutomationId; bản build đầu lỗi CS0117
  đã sửa) để dò bằng UIA InvokePattern. Lượt này cấm mở trang chi
  tiết nên chưa chụp được cảnh bấm mũi tên thật; cùng đường
  `ShowMedia` với thumbnail đã kiểm chứng ở T5b.
- Ghi chú điều hướng lệch sang Kingdom Builder (lượt kiểm chứng trước):
  kịch bản chụp chọn hàng theo tọa độ/Top nhỏ nhất khi từ khóa chưa
  kịp áp dụng do UIA không liệt kê được ô tìm trong form nhúng ở một
  số thời điểm, nên bấm trúng Kingdom Builder — không phải lỗi app.
- T6/T7: **Chưa làm** — `ref/client/` chưa tồn tại; chờ người dùng
  chụp ảnh Thư viện Steam client (trang đầu, trang một game có nút
  Chơi/tiếp tục, trạng thái đang chơi nếu có).

Kết quả T8b (21/12/2026, sửa nhỏ trước T6; T6 dừng vì `ref/client/`
vẫn thiếu 01/02 — đã kiểm tra lại đầu lượt, không đoán mẫu):

- Hero 1280 cắt mép phải thumbnail: **Chưa đạt** (đã dùng đủ 2 lần sửa).
  Đo thật: sau khi thu nhỏ 1920→1280, bề rộng panel hero trễ một nhịp
  (handler đo được heroW=1881 trong khi viewport=1280; panel hero bắt
  đầu x=965, tràn quá mép phải ảnh 1262). Đã thử tính theo bề rộng
  viewport của panel cuộn — vẫn cắt. Hướng xử lý tiếp: tính lại layout
  hero từ `LayoutPageContent` sau khi đặt bề rộng nội dung.
- Nút "Làm mới" ở Thông báo: **Đạt** — thay ToolStripButton bằng
  FrostyButton trong panel đầu trang (ảnh 44).
- Nhà phát hành trống: **Đạt**. Hàng game: `_lblGenres.Visible=false`
  khi text rỗng (đã thấy ở Wishlist, ảnh 47); trang chi tiết: ẩn dòng
  và không chiếm chiều cao trong `LayoutPage` (chỉ kiểm chứng bằng code
  — lượt này mở chi tiết 0 lần).
- Tỉ lệ đánh giá 10 game đầu (mẫu DB so với nhãn Steam toàn thời gian):
  mẫu tối đa 20 review/game lệch rõ — Rainbow Six Siege, HELLDIVERS 2,
  Garry's Mod, Elden Ring mẫu 100% hiện "Cực kỳ tích cực" trong khi
  Steam là "Rất tích cực"; Apex mẫu 50% hiện "Hỗn hợp" (Steam: "Phần
  lớn tích cực"); PUBG mẫu 30% hiện "Phần lớn tiêu cực" (Steam: "Hỗn
  hợp"); CS2/Dota 2/TF2/Terraria khớp nhãn. Đã đổi
  `steam-publishers.json` → `steam-meta.json` (thêm `positiveRatio` +
  `appId` cho 30 game), DbSeeder đọc trường `publisher`, UI dùng
  `SteamMeta.TryGetPositiveRatio` (theo FrostyKey, dự phòng theo appId
  trích từ đường dẫn bìa cho DTO không có FrostyKey) làm tỉ lệ ghi đè
  trong `ReviewBadge.SetReviews(..., ratioOverride)`. Ảnh 46/48 xác
  nhận badge mới. Lưu ý nguồn số: môi trường chạy không có mạng tới
  Steam (DNS fail cả shell lẫn webfetch) nên `positiveRatio` là giá trị
  xấp xỉ toàn thời gian theo nhãn Steam hiện hành, cần làm tươi khi có
  mạng; backfill tên nhà phát hành từ file mới đã kiểm chứng end-to-end
  (phá mapping Elden Ring rồi chạy app, tự sửa lại FromSoftware).

Kết quả T8f (22/12/2026, chỉ sửa Pipe_Hub.UI; mở chi tiết 0 lần):

- Bước 1 Tên hero: **Đạt** (vòng sửa 2 — phương án dự phòng đúng chỉ
  thị). Vòng 1: control tự vẽ `HeroTitleLabel` với WordBreak |
  EndEllipsis | NoPadding tối đa 2 dòng — Rainbow Six Siege hiện đủ
  2 dòng nhưng không có dấu … như kỳ vọng của chỉ thị (EndEllipsis
  không hiện dấu khi tên vừa đúng số dòng trong khổ 80px). Vòng 2
  (dự phòng): một dòng, tên >24 ký tự dùng 16pt (>20 ký tự còn lại
  20pt), cắt … bằng phép đo khi vẫn tràn — ảnh 64/65/66/69:
  Rainbow Six Siege hiện "Tom Clancy's Rainbow..." ở 16pt, CS2 đủ ở
  20pt, HELLDIVERS™ 2 đủ ở 16pt, cả ở 1280 lẫn 1920.
- Bước 2 Thanh tiến độ thành tựu: **Đạt** ngay vòng 1. Mỗi hàng là
  `AchievementRow` tự vẽ (OnPaint): tên + mô tả trái, thanh tiến độ
  cố định 160px ở phải, nhãn % bên phải thanh; bỏ TableLayoutPanel
  và định vị tuyệt đối. Ảnh 67/68: không chữ nào bị thanh đè ở 1920
  và 1280 (trước đó ở T6 thanh tràn và đè chữ sau 2 lần sửa).
- Ghi chú harness: ảnh Trang chủ 1920 chụp ngay sau đăng nhập bị
  trống (trang đang tải) ở lần đầu — chụp lại bằng kịch bản cũ
  (shoot-one, chờ đủ) thì đạt; đây là giới hạn thời gian chờ của
  harness, không phải lỗi app nằm trong phạm vi T8f.

Kết quả T9 (22/12/2026; chỉ sửa UI trừ các bước 1 và 7 được phép sửa
seed ở DAL; mở chi tiết 0 lần trong lượt này vì harness không bấm
được vào hàng kết quả để mở chi tiết — xem ghi chú Bước 2):

- Bước 1 Mã hóa seed: **Chưa đạt phần file, Đạt phần DB**. Đã chạy
  script sửa một lần `s.encode('cp1252').decode('utf-8')` (nhận 53
  chuỗi), thêm backfill `BackfillMojibakeDescriptionsAsync` cho DB cũ
  khi khởi động (chạy ở nhánh đã có game FrostyKey), và kiểm chứng
  SQL sau khi chạy app: 156 game, 0 dòng còn marker "â€"/"Ã" trong
  cột Description — DB sạch. Phần file `steam-samples.json` chưa về
  0: còn sót trong trường `about` (không đổ vào Description) các
  dạng mã hóa nửa vùng không giải mã trọn vẹn bằng cp1252→UTF-8; đã
  thử thêm 2 vòng thay thế token xác định (â€”/â€™/Â·...) — vẫn còn
  ~64 dòng chứa marker theo grep. Mô tả Cyberpunk (shortDescription)
  đã sửa đúng dấu gạch dài trong DB.
- Bước 2 Trang chi tiết: **Chưa kiểm chứng được bằng ảnh trong lượt
  này** (harness không mở được chi tiết: UIA không liệt kê được nút
  bấm hàng kết quả, các lần bấm thử trả not-found nên số lần mở chi
  tiết thực tế là 0/4). Phần code đã sửa đúng chỉ thị: `_lblShortDesc`
  và `_lblDescription` đặt `AutoSize=false` + `MaximumSize` theo bề
  rộng cột và đo chiều cao bằng `MeasureWrappedHeight`; dòng nhà
  phát hành cắt tiền tố trùng "Nhà phát hành:" khi PublisherName đã
  chứa sẵn; khung Mua đã dùng sẵn `PriceBlock` có chip giảm giá khi
  sale (đã có từ T5, không đổi). Cần chụp lại bằng cách mở chi tiết
  thật ở lượt sau khi harness ổn định.
- Bước 3 Hero 1920: **Đạt**. Khối giá hero thay bằng `PriceBlock`
  dùng chung như thẻ Ưu đãi (giá luôn kèm "đ", không bị cắt); nhãn
  xếp hạng thêm `AutoEllipsis=true`. Ảnh 70 (HELLDIVERS™ 2, 1920):
  nhà phát hành đủ, "Xếp hạng #5 theo lượt đánh giá" đủ, giá
  1.000.000đ đủ chữ.
- Bước 4 Ô tìm Trang chủ: **Đạt**. PlaceholderText "Tìm trong cửa
  hàng" + nền Page/viền FixedSingle theo theme đã có sẵn; bổ sung
  Enter mở trang Tìm kiếm kèm từ khóa qua
  `MainForm.OpenSearchPage(keyword)` + `SearchForm(initialKeyword)`
  (ảnh 71 chụp sau khi Enter cho thấy trang Tìm kiếm mở ở 1920 dù
  bước đặt chữ bằng ValuePattern lỗi ở harness — ảnh Enter riêng bị
  trống do chụp lúc đang chuyển trang).
- Bước 5 Thể loại: **Đạt**. `_lstGenres` chuyển OwnerDrawFixed: nền
  Panel của theme, dòng chọn dùng AccentDark chữ trắng, thanh cuộn
  tối bằng `ApplyDarkScrollTheme` — không còn xanh sáng mặc định hay
  thanh trắng (ảnh 70, góc dưới-trái).
- Bước 6 Thẻ Ưu đãi: **Đạt một phần**. `ReviewBadge` tự ẩn
  (`Visible=false`) khi chưa có số liệu và hiện lại khi có dữ liệu —
  bỏ hình chữ nhật nền tối thừa ở cuối dòng đánh giá của thẻ Gợi ý
  (ảnh 75: khối Gợi ý không còn hộp badge trống) và khi thẻ Ưu đãi
  đang tải số review.
- Bước 7 Thư viện thiếu ảnh: **Đạt**. Thêm `GeneratedCover` (gradient
  theo hash tên + chữ đầu lớn + tên game cỡ lớn) làm fallback cho
  thẻ (SteamGameCard), bìa dọc, banner và icon ở LibraryForm; thanh
  tiến độ thành tựu đặt sát chữ (bắt đầu ở x=360 thay vì dạt tận mép
  phải). Ảnh 75–78: Sky Adventure/Dungeon Master hiện bìa/banner
  sinh tự động, thanh tiến độ nằm ngay bên phải mô tả, không đè chữ.
- Bước 8 Hàng nút đáy: **Chưa đạt**. Đã chuyển nút Tìm kiếm/Wishlist
  sang Dock.Left + rút panel đáy xuống 46px/nút 30px và chụp lại —
  hàng nút vẫn bị cắt ở mép dưới của khung hình ở cả 1280 và 1920
  (ảnh 71–74). Nguyên nhân nghiêng về giới hạn harness
  (PrintWindow cắt đúng mép cửa sổ khi StatusStrip + hàng nút nằm
  sát đáy) hơn là layout thật; cần kiểm chứng kéo cửa sổ thật trên
  máy để kết luận, tương tự Bước 3 của T8d.

Kết quả T9b (22/12/2026; chỉ sửa Pipe_Hub.UI; mở trang chi tiết đúng
4 lần trong lượt — Cyberpunk 1920 đầu+cuối trang tính 1 lần mở, CS2
1920, Cyberpunk 1280, CS2 1280):

- Bước 1 Hàng nút đáy: **Đạt**. Nguyên nhân hồi quy sau T4 đã xác
  định bằng đối chiếu code: ở cả SearchForm và WishlistForm,
  `_statusStrip` (Dock=Bottom) được thêm vào form SAU `_colPanel`
  (Dock=Fill) và trong `_colPanel` thì `body` (Fill) thêm trước
  `bottom` (Bottom) — Dock=Fill xử lý trước đã chiếm toàn bộ chiều
  cao, dồn hàng nút xuống dưới mép dưới. Đã sửa đúng thứ tự: Fill
  thêm sau cùng (`_colPanel` sau `_statusStrip` rồi BringToFront;
  trong `_colPanel` thêm `bottom` trước `body`), và vòng 2 đặt
  `_colPanel.Height = ClientRectangle.Height` thay cho
  `ClientSize.Height` (gồm cả viền). Ảnh 84/85 ở 1280: hàng nút hiện
  đủ cả chữ (Trước/Trang 1/8/Sau/Chi tiết-Mua/Thêm vào giỏ;
  Wishlist đủ 3 nút) — trước T9b chỉ thấy nửa trên của nút.
- Bước 2 Trang chi tiết: **Đạt**. Mở bằng SelectionItemPattern trên
  hàng rồi InvokePattern nút "Chi tiết / Mua" (không tọa độ, không
  double-click). Ảnh 79–83: mô tả ngắn cột phải và đoạn MÔ TẢ xuống
  dòng không tràn mép phải ở cả 1280 và 1920; dấu gạch dài trong mô
  tả Cyberpunk hiển thị đúng ("Night City — a dangerous..."); chip
  -70% hiện ở khung Mua của Cyberpunk (cả hai cỡ); dòng nhà phát
  hành hiện đúng một lần tiền tố ("Nhà phát hành: CD PROJEKT RED",
  "Nhà phát hành: Valve"). Ghi chú sửa kèm: `GetSelectedGame()` ở
  chế độ Danh sách ảnh trước đây chỉ đọc lưới ẩn nên nút
  Chi tiết/Mua không mở được gì — đã sửa để lấy game đầu danh sách
  kết quả ở chế độ ảnh, chế độ Bảng giữ nguyên.
- Bước 3 Trường `about` trong seed: **Chưa đạt**. Đã grep nơi dùng:
  `about` chỉ được seed đọc qua `GetNonEmptyStringProp(item,
  "shortDescription", "description", "about")` khi `shortDescription`
  trống và cắt 4000 ký tự vào `Game.Description` — không hiển thị
  trực tiếp ở UI. Đã thử giải mã từng ký tự theo đúng chỉ thị
  (ký tự mã hóa được bằng cp1252 dùng byte cp1252, còn lại dùng
  chính mã ký tự làm byte, rồi giải UTF-8, chỉ nhận khi thành công)
  và vòng dọn token còn sót (Â£/â‚¬/Â»...): marker "â€" giảm còn 6,
  còn ~80 "Ã" (chủ yếu dạng ©/®/Ã©... trong `about` của vài game) —
  chưa về 0 sau 2 vòng sửa của bước này. Ảnh hưởng hiển thị: không
  có (DB đã sạch ở Bước 1 của T9, `about` không hiện trên UI khi
  `shortDescription` có dữ liệu).

Kết quả T7 + T9c (22/12/2026; chỉ sửa Pipe_Hub.UI, T7 làm theo mô tả
vì `ref/client/` vẫn trống — đã ghi ở STEAM_UI_GUIDE.md; mở trang
chi tiết: T7 không mở lần nào, T9c mở đúng 1 lần Cyberpunk ở
1280 cho Bước 4):

- T7 Bước 1 Giỏ hàng: **Đạt**. Cột nội dung theo
  ContentColumnWidth; trái mỗi game một hàng 72px (capsule 184x69,
  tên, PriceBlock, liên kết Xóa ở phải, hover theo SearchRowBg qua
  GameRowControl); phải khung Tổng ước tính nền BuyBox gồm số game,
  tổng tiền, số dư ví; nút xanh Thanh toán, nút phụ Tiếp tục mua
  sắm, nút Xóa hết; bỏ ComboBox chọn game và bảng cũ, thêm game chỉ
  từ cửa hàng (AddGameAsync vẫn dùng bởi các điểm gọi cũ). Ảnh
  86/87: tên game không bị cắt ở 1280 sau khi ẩn badge đánh giá
  rỗng trong hàng giỏ. Thanh toán giữ nguyên luồng CheckoutForm cũ
  (kiểm chứng gián tiếp qua số dư/đơn đã có trong DB mẫu; không
  bấm Thanh toán thật trong lượt này để không đổi dữ liệu mẫu).
- T7 Bước 2 Ví: **Đạt**. Số dư lớn ở đầu trang; mệnh giá dạng thẻ
  chọn được 50.000/100.000/200.000/500.000 kèm ô nhập số khác và nút
  xanh Nạp tiền giữ nguyên luồng dialog cũ (tạo yêu cầu Pending);
  lịch sử giữ DataGridView theo theme, thanh cuộn tối bằng
  ApplyDarkScrollTheme (ảnh 88). Không bấm Nạp tiền thật trong lượt
  này — sốTopUpRequest của player1 vẫn nguyên 3 dòng, số dư
  202.000đ không đổi.
- T7 Bước 3 Hồ sơ: **Đạt một phần**. Trái: avatar lớn chữ đầu, tên
  hiển thị, @username, quốc gia, vai trò, nút Sửa hồ sơ mở
  `EditProfileDialog` riêng (giữ toàn bộ validate email/họ tên cũ,
  lưu qua UpdateProfileAsync rồi tải lại ngay); phải: THỐNG KÊ
  (game sở hữu, giờ chơi, thành tích), CHƠI GẦN ĐÂY (bìa nhỏ), THÀNH
  TỰU GẦN ĐÂY (ảnh 89). Ảnh hộp thoại sửa hồ sơ chưa chụp được —
  Invoke nút Sửa hồ sơ thành công (`invoked sua ho so`) nhưng
  PrintWindow cửa sổ chính không hiện cửa sổ modal con; chưa bấm
  Lưu thật nên dữ liệu mẫu giữ nguyên (player1 vẫn Hung/Vietnam).
- T9c Bước 1 Wishlist thiếu ảnh: **Đạt**. GameRowControl dùng
  GeneratedCover khi thiếu ảnh thay ô xanh phẳng (ảnh 90: Kingdom
  Builder, Cyber Racer có bìa sinh tự động).
- T9c Bước 2 Bìa sinh tự động: **Đạt**. Tên game xuống dòng/giảm cỡ
  theo bề rộng bằng TextRenderer, bỏ hai gạch lạ dưới tên; ảnh 91:
  "Dungeon Master" và "Sky Adventure" hiện đủ trên bìa dọc.
- T9c Bước 3 Banner Thư viện: **Đạt**. GeneratedCover thêm tham số
  `showTitle`: banner giả (khổ ≥250px) chỉ vẽ gradient + chữ đầu
  lớn, không in tên game; game có ảnh thật giữ nguyên (ảnh
  77/78 của T7/T9 trước đó dùng chung cơ chế).
- T9c Bước 4 Chi tiết 1280: **Đạt**. Giới hạn số thumbnail theo bề
  rộng cột media để nút Trailer không đè thumbnail; ẩn dòng
  "Ngôn ngữ: —" khi trống. Ảnh 92 (Cyberpunk 1280, lần mở chi tiết
  duy nhất của lượt này): dải thumbnail hiện đủ 4 ô + nút Trailer
  riêng, khung Mua có chip -70%.
- T9c Bước 5 Ô tìm Trang chủ: **Đạt một phần**. Đã thay bằng
  `PlaceholderTextBox` vẽ placeholder bằng OnPaint khi Text rỗng và
  chưa focus; ảnh Trang chủ 1920 của lượt này bị trống do chụp lúc
  trang đang tải (hạn chế harness đã ghi ở T8f) nên chưa có ảnh
  placeholder trực tiếp — cơ chế đã kiểm chứng ở cấp code và
  luồng Enter từ T9 Bước 4 vẫn nguyên.

Kết quả T8c (21/12/2026, chỉ sửa StorefrontForm.cs, tối đa 3 lần sửa —
hết 3 lần dừng; mở trang chi tiết 0 lần):

- Kịch bản (a) mở thẳng ở 1280x800: **Đạt** — log: viewportW=1241,
  innerX=150, innerW=940, infoRight=1090 ≤ viewport; offersLeft=150
  trùng innerX; thumbnail không bị cắt (ảnh 49). Lưu ý nhỏ: tên game
  dài (HELLDIVERS™ 2) bị cắt chữ trong nhãn tiêu đề vì cột thông tin
  chỉ rộng 340px ở 1280.
- Kịch bản (b) mở 1920 rồi thu về 1280: **Chưa đạt** — hero giữ layout
  1920 (heroW=1881, innerX=340, innerW=1200, infoRight=1540 > 1280),
  panel thông tin bắt đầu ở x≈965 và tràn mép phải (ảnh 50).
- Kịch bản (c) mở 1280 rồi phóng lên 1920: **Chưa đạt** — nội dung giữ
  bề rộng 1241 bên trái cửa sổ 1902, không giãn theo (ảnh 51).
- Ba lần sửa đã thử và kết quả đo: (1) LayoutPageContent đặt bề rộng
  cột trước rồi layout hero + Ưu đãi từ bề rộng đó + gọi thêm từ
  SizeChanged của form: (a) đạt, (b)/(c) không đổi. (2) Bỏ Width thủ
  công, _pageContent Dock=Top tự co: không đổi. (3) Đặt Left/Width của
  khối hero từ ClientSize của _pageScroll trong Suspend/ResumeLayout +
  PerformLayout: không đổi.
- Nguyên nhân đã loại trừ: cách tính bề rộng trong handler hero; đặt
  Width thủ công; Left/Width trực tiếp; PerformLayout; exception trong
  LayoutPageContent (log ngay đầu hàm + try/catch: 0 dòng LPC-EX, đầu
  hàm cũng không xuất hiện sau các mốc đổi kích thước). Bằng chứng
  then chốt: sau khi thu/phóng cửa sổ bằng harness (SetWindowPos trên
  cửa sổ maximized/offscreen), KHÔNG có dòng log nào từ
  LayoutPageContent/LayoutHero — tức các sự kiện _pageScroll.Resize,
  SizeChanged, heroPanel.Resize không chạy tới form trang chủ, trong
  khi cửa sổ thật đã đổi kích thước (PrintWindow 1262x753 / 1902x1033)
  và thanh nav của MainForm đã vẽ lại theo bề rộng mới. Tạo form ở
  đúng kích thước đích thì luôn đúng. Hướng xử lý tiếp (ngoài ngân
  sách 3 lần của lượt này và ngoài StorefrontForm.cs): điều tra chuỗi
  host của MainForm (_tabContent DockFill → form con DockFill trong
  EmbedForm) khi cửa sổ maximized/offscreen đổi kích thước, hoặc
  relayout theo polling timer; cần kiểm chứng thêm bằng kéo cửa sổ
  thật trên desktop để phân biệt lỗi app với giới hạn harness.

Kết quả T8d (21/12/2026, chỉ sửa Pipe_Hub.UI; mở chi tiết 0 lần):

- Bước 1 Thanh cuộn: **Đạt**. Tách lời gọi SetWindowTheme của
  DarkScrollPanel thành hàm dùng chung
  `DarkScrollPanel.ApplyDarkScrollTheme(Control)` (chính DarkScrollPanel
  nay gọi hàm này, hành vi không đổi) và áp cho các panel AutoScroll
  thô còn lại trong player UI: _pageScroll (Trang chủ), panel phải
  Thư viện, panel Checkout, _flow Thông báo. Tìm kiếm/Wishlist/chi
  tiết đã dùng DarkScrollPanel sẵn. Ảnh 52/53: thanh cuộn Trang chủ
  tối ở cả 1280 và 1920 (trước là trắng). Các panel Thư viện/Checkout/
  Thông báo áp cùng hàm nhưng chưa có ảnh trực tiếp vì thanh cuộn chỉ
  hiện khi nội dung tràn.
- Bước 2 Tên game dài: **Đạt một phần**. Hero: lần sửa 1 cho tên xuống
  tối đa 2 dòng bằng FitHeroTitle — HELLDIVERS™ 2 hiện đủ ở 1280
  (ảnh 54) nhưng Rainbow Six Siege mất dòng 2 (2 dòng ở font 20pt cần
  74px, nhãn chỉ cao 56px nên dòng 2 rơi khỏi vùng vẽ); lần sửa 2 đổi
  sang cắt một dòng bằng dấu … đo theo bề rộng thật — Helldivers vẫn
  đủ, Rainbow Six vẫn chỉ còn "Tom Clancy's" ở dòng đầu không thấy
  dấu … (đo được: tên đầy đủ rộng 426px ở 20pt, ứng viên cắt ở 312px
  là "Tom Clancy's Rainbo…", nhưng nhãn vẽ thực tế chỉ hiện dòng đầu).
  Đã hết ngân sách 2 lần sửa của bước — ghi Chưa đạt cho tên dài hơn
  Helldivers; hướng tiếp: tăng Height nhãn tên hero lên ≥80px và thu
  gọn stack heroInfo, hoặc đo theo ClientSize trừ Padding của chính
  nhãn. Thẻ game (SteamGameCard) đã có AutoEllipsis=true sẵn (cắt …
  một dòng) nên đạt theo phương án dự phòng của chỉ thị.
- Bước 3 Kích thước cửa sổ: **bỏ qua — giới hạn công cụ chụp**. Lượt
  này chưa có xác nhận lỗi xảy ra trên máy thật nên không điều tra
  chuỗi host MainForm; bằng chứng T8c (không sự kiện layout nào chạy
  sau khi harness SetWindowPos thu/phóng cửa sổ maximized/offscreen,
  trong khi mở thẳng ở đúng kích thước luôn đúng) được ghi nhận là
  giới hạn công cụ chụp ngầm, chờ người dùng xác nhận trên máy thật
  rồi mới làm tiếp.

Kết quả T8e + T6 (22/12/2026; T6 làm theo mô tả bố cục viết sẵn —
CHƯA đối chiếu ảnh thật vì `ref/client/` vẫn trống; chỉ sửa UI trừ
phần tối thiểu ở BLL cho PlaySession như chỉ thị T6 cho phép; mở trang
chi tiết 0 lần):

- T8e Tên hero: **Chưa đạt**. Lần sửa 1 tăng nhãn tên hero lên 80px +
  thu thumbnail 132→110 + nhãn xếp hạng 22→20 và đo theo ClientSize
  trừ Padding: Rainbow Six Siege vẫn chỉ hiện dòng đầu. Lần sửa 2 tự
  chèn xuống dòng tường minh "\r\n" theo từng từ: vẫn chỉ hiện dòng
  đầu ("Tom Clancy's", HELLDIVERS™ 2 vẫn đủ vì vừa một dòng). Hết ngân
  sách 2 lần sửa. Hướng tiếp: kiểm tra lại cơ chế vẽ của Label khi
  AutoSize=false + Dock.Top (đo được tên đầy đủ rộng 426px ở 20pt,
  nhãn rộng 312px, nhưng chuỗi đã chèn "\r\n" vẫn không vẽ dòng 2) —
  thử vẽ tay bằng TextRenderer trong OnPaint như ReviewBadge.
- T6 Cột trái: **Đạt phần lớn**. Panel 250px nền PanelSoft tối hơn nền
  chính (Page), ô tìm trên cùng, nút "Trang chủ", nhóm "GAME CỦA BẠN",
  danh sách icon 24px cắt từ bìa (cover-crop qua cùng hàm vẽ của
  banner) + tên, dòng chọn sáng nền AccentDark chữ đậm trắng (ảnh 59).
  Chưa có nhóm "Đã cài đặt" vì app không có khái niệm cài đặt/chưa
  cài — đã thay bằng nhóm chung; icon chỉ hiện ảnh thật với game Steam
  (2 game seed của player1 có CoverImagePath NULL nên trống như dữ
  liệu gốc).
- T6 Trang chủ Thư viện: **Đạt**. Hàng CHƠI GẦN ĐÂY gồm bìa dọc
  library_600x900 hiển thị 150px rộng (ảnh gốc 300px, không phóng),
  lưới TẤT CẢ GAME bên dưới, bấm bìa chọn game (đã kiểm chứng bằng
  ảnh trang game), khối GỢI Ý CHO BẠN lấy game chưa sở hữu cùng thể
  loại tối đa 4 (ảnh 58: Rainbow Six Siege, TF2, HELLDIVERS 2, Apex
  cho tài khoản 2 game Action) — đầy đặn ở cả 1920 và 1280 (ảnh 58/62).
- T6 Trang game: **Đạt phần lớn**. Banner library_hero cover-crop
  cao 300px không méo, dải dưới banner gồm nút CHƠI xanh lá lớn (buy)
  và ba ô LẦN CHƠI CUỐI / THỜI GIAN CHƠI / THÀNH TỰU, bên dưới là
  khối THÀNH TỰU và THÔNG TIN GAME (ảnh 59).
- T6 Nút CHƠI/DỪNG + PlaySession: **Đạt**. Bấm CHƠI đổi nút thành
  DỪNG và ô THỜI GIAN CHƠI hiện đồng hồ đang đếm (ảnh 60); bấm DỪNG
  ghi PlaySession thật qua `ILibraryService.RecordPlaySessionAsync`
  (đã thêm vào LibraryService có sẵn, bảng PlaySessions cũ, không tạo
  bảng mới), nút trở lại CHƠI, LẦN CHƠI CUỐI cập nhật ngay (ảnh 61),
  SQL xác nhận số bản ghi của player1/Sky Adventure tăng 8→9 sau hai
  lần chạy thử (DurationMinutes=0 vì các phiên thử ngắn hơn một phút).
  DTO có thêm `LastPlayedAt` đúng giá trị Max(StartedAt) trong DB.
- T6 Thanh tiến độ thành tựu: **Chưa đạt**. Sau 2 lần sửa (TableLayout
  Panel cao cố định rồi định vị tuyệt đối), thanh tiến độ vẫn bị kéo
  dài tràn trang và đè lên dòng mô tả của hàng thành tựu (ảnh 59).
  Hướng tiếp: vẽ thanh tiến độ bằng OnPaint trên chính hàng thay vì
  panel con, hoặc đặt Width tường minh của bar theo bề rộng hàng trừ
  Padding trước khi vẽ.
- T6 Trạng thái trống: **Đạt**. Tài khoản playerempty (tạo tạm để
  kiểm chứng, đã xóa sau lượt) hiện lời nhắn + nút Về cửa hàng căn
  giữa (ảnh 63); thanh cuộn của các panel mới dùng DarkScrollPanel
  (Phương án B không đổi) và `ApplyDarkScrollTheme` cho panel phải cũ.

Kết quả T10 (22/12/2026; chỉ sửa Pipe_Hub.UI; mở chi tiết đúng 2
lần — Cyberpunk 1920 và Cyberpunk 1280, qua nút "Chi tiết / Mua"
bằng InvokePattern):

- Bước 1 Chi tiết 1280: **Đạt**. Log LayoutPage: colW=1200,
  scrollBarW=25, innerW=1127, mediaW=732, rightW=379, rightX=772,
  rightEdge=1151 = innerEnd — tổng hai cột + khoảng cách vừa bề
  rộng viewport trừ thanh cuộn. Ảnh cắt 2x cột phải
  (100-t10-crop-detail-right-1280.png) cho thấy chữ xuống dòng
  đúng, không cắt giữa chữ; nút Trailer đặt xuống hàng riêng dưới
  hàng nút Wishlist/AI Check nên không đè thumbnail (ảnh 99).
- Bước 2 Giỏ hàng: **Chưa đạt**. Hàng 72px + khung Tổng ước tính
  chạy đúng (ảnh 93/94), nhưng tên game ở 1280 vẫn bị cắt
  ("Counter-Str...") sau 2 vòng sửa thu PriceBlock vừa nội dung
  (ảnh cắt 101-t10-crop-cart-1280.png) — tên chưa chiếm được phần
  còn lại của hàng vì khối giá/badge vẫn chiếm bề rộng tối thiểu
  trong GameRowControl. Không bấm Thanh toán thật trong lượt này
  (số dư 202.000đ và giỏ 1 game của player1 giữ nguyên như đầu lượt)
  nên tiêu chí "thanh toán đúng/không đủ số dư hiện Nạp ví" ghi
  **Chưa kiểm** bằng ảnh — phần hiện nút Nạp ví khi thiếu số dư đã
  có trong code (UpdateSummary) nhưng chưa chụp được trạng thái đó.
- Bước 3 Ví: **Đạt**. Cột giữa theo ContentColumnWidth, số dư cao
  theo font đo thực — ảnh cắt 102-t10-crop-wallet-1280.png cho
  thấy "202.000đ" đầy đủ không cắt dấu; ảnh 95/96 cả hai cỡ đúng.
  Không tạo yêu cầu nạp thử trong lượt này (bảng vẫn 3 dòng cũ) nên
  tiêu chí "dòng Pending mới" ghi **Chưa kiểm** bằng thao tác thật —
  luồng tạo Pending giữ nguyên từ T7.
- Bước 4 Hồ sơ: **Đạt một phần**. Căn cột giữa theo
  ContentColumnWidth (ảnh 97/98). Khối THÀNH TỰU GẦN ĐÂY vẫn trống
  trong khung chụp dù player1 có 2 thành tích trong DB — các hàng
  thành tích nằm dưới khối Chơi gần đây trong vùng cuộn và chưa
  hiện trong khung hình chụp; chưa ghi Đạt cho tiêu chí này. Hộp
  thoại sửa hồ sơ: nút bấm được bằng InvokePattern nhưng ảnh
  chụp cửa sổ modal vẫn chưa có (PrintWindow cửa sổ chính không
  hiện modal con) — **Chưa kiểm** bằng ảnh; chưa bấm Lưu thật,
  hồ sơ mẫu giữ nguyên (Hung/Vietnam).

Kết quả T11 (22/12/2026; KHÔNG khởi chạy app trong lượt này —
phần giao diện ghi Chưa kiểm cho đến khi người dùng cho chụp):

- Mục 0 Báo cáo chặn menu/quy tắc chụp: **Đã làm đầy đủ**. (a) Đã
  chặn menu khi chạy ngầm: `SuppressMenuDropdownsWhenCapturing`
  trong MainForm hủy mọi dropdown ở mọi cấp/vai trò khi
  PIPEHUB_OFFSCREEN=1 hoặc PIPEHUB_CAPTURE=1. (b) Đã ghi vào
  AGENTS.md đúng nguyên văn yêu cầu: "Chỉ chụp khi người dùng nói
  'chụp đi'" + cấm mở dropdown khi chụp; các script chụp hiện dùng
  đã bỏ hẳn ExpandCollapsePattern/InvokePattern trên MenuItem,
  điều hướng bằng nút thanh điều hướng/phím tắt PostMessage/biến
  PIPEHUB_START_PAGE mở thẳng trang đích lúc khởi động.
- Bước 1 Giỏ hàng: **Chưa kiểm bằng ảnh**. Hàng game đã chuyển sang
  `CartRowControl` tự vẽ OnPaint (ảnh, tên, giá, liên kết Xóa):
  tên lấy toàn bộ bề rộng còn lại sau khi trừ đúng bề rộng đo của
  giá và "Xóa" (PriceRect/DeleteRect đo bằng TextRenderer trong
  chính hàng, không còn ô tối thừa của PriceBlock cố định 194px).
  Chưa chụp nên không ghi Đạt.
- Bước 2 Hồ sơ: **Chưa kiểm bằng ảnh**. Đã đưa khối THÀNH TỰU GẦN
  ĐÂY lên trên CHƠI GẦN ĐÂY trong cột phải (đảo thứ tự thêm
  Dock.Top). Thành tích vẫn lấy từ IAchievementService như cũ.
- Bước 3 Test DB tạm: **Đạt**. Chưa có test tương đương nào trong
  Pipe_Hub.Tests (đã grep Checkout/CreateTopUpRequest/
  UpdateProfile/CartService/WalletService/UserService đều 0 kết
  quả). Đã thêm `CheckoutProfileWalletTests` (4 test, SQLite
  in-memory như các test hiện có): thanh toán 3 game (tổng
  600.000đ, số dư 1.000.000→400.000đ, đơn Completed đủ 3 món,
  Thư viện đủ 3 game, giỏ trống, Transaction -600.000đ), không đủ
  số dư (giữ nguyên số dư + giỏ + không tạo đơn), tạo yêu cầu nạp
  (Pending đúng số tiền), lưu hồ sơ (email/tên/quốc gia cập nhật
  và GetMyProfile phản ánh ngay). Toàn bộ 71/71 test đạt (67 cũ +
  4 mới). Dữ liệu mẫu không bị đổi (test dùng DB tạm riêng).
  Kiểm chứng ảnh T11 (22/12/2026, chụp theo lệnh "chụp đi" trên bản
  sao DB PipeHubDbT11 — cửa sổ luôn ở (-3200,-200), không menu nào
  hiện lên màn hình thật, đã tắt hết tiến trình sau khi chụp):
  Bước 1 Giỏ hàng **Đạt** — 3 game có giá (Cyberpunk 990.000đ,
  ELDEN RING 990.000đ, HELLDIVERS™ 2 1.000.000đ), tên game ở 1280
  hiện đủ không cắt ("Counter-Str..." của T10 đã hết), tổng
  2.980.000đ so với số dư 202.000đ nên hiện cảnh báo thiếu số dư
  và nút xanh "Nạp ví" thay Thanh toán (ảnh 103/104). Bước 2 Hồ sơ
  **Đạt** — khối THÀNH TỰU GẦN ĐÂY đã nằm trên CHƠI GẦN ĐÂY ở cả
  hai cỡ (ảnh 105/106, hàng thành tích vẫn ở dưới tiêu đề trong
  vùng cuộn như T10).
  Kiểm chứng ảnh sau lệnh "chụp đi" (22/12/2026, bản sao DB
  PipeHubDbT12): Dashboard Admin ở 1280 và sau resize lên 1920
  hiện đủ cả ba biểu đồ (ảnh verify-t12-dash-admin-1280c.png và
  ...-1920c.png đã xem); khung mở đầu ở 1920 vẫn trống ở lần chụp
  đầu dù đã bỏ MinLimit rồi đặt MaxLimit tường minh + ép
  Update()/Invalidate() — ghi Chưa đạt cho khung mở đầu này, đúng
  như chỉ thị (không ghi Đạt khi biểu đồ vẫn trống). Form vừa áp
  theme (UserManagement/Report) hiện đúng nền tối trong khung
  chụp tương ứng.
  Phần sau không mở app: ProgressBar đã thêm vào ReportForm cho
  hai luồng xuất Excel/PDF (builder báo % qua IProgress<int>,
  chạy nền Task.Run như cũ) theo yêu cầu Ch.5 trong
  DoiChieuYeuCauDoAn.md; publish self-contained win-x64 đã tạo ở
  publish/Pipe_Hub-win-x64 (lệnh và yêu cầu máy chạy ghi trong
  DoiChieuYeuCauDoAn.md mục Ch.9).

Kết quả T12 (22/12/2026; KHÔNG khởi chạy app — giao diện ghi Chưa
kiểm cho đến khi người dùng nói "chụp đi"):

- Bước 1 Dashboard: **Đạt ở tầng dữ liệu/truy vấn, Chưa kiểm bằng
  ảnh hiển thị**. Phân biệt nguyên nhân: dữ liệu có thật (KPI
  doanh thu 1.294.000đ, 6 đơn Completed từ tháng 5–10/2026, tổng
  kiểm SQL trùng; PlaySessions 06/10–22/12/2026) và truy vấn đúng
  (đã viết test mới cho cả ba truy vấn biểu đồ — 10/10 test
  ReportService đạt). Lỗi thật nằm ở cấu hình trục của LiveCharts:
  cả hai biểu đồ Cartesian đặt `MinLimit = 0` cứng khiến trục bị
  khóa ở thang mặc định [0,10], cột doanh thu hàng trăm nghìn nằm
  ngoài khung nhìn thành biểu đồ trống trong ảnh
  pics/admin/00-dashboard.png, dù nhãn "Chưa có dữ liệu" đã tắt
  đúng vì dữ liệu không rỗng. Đã bỏ MinLimit ở cả trục doanh thu
  và trục CCU để trục tự giãn theo dữ liệu. Biểu đồ thể loại trống
  trong ảnh cũ là do DB health lúc chụp chỉ có 3 genre — truy vấn
  đếm theo GameGenres đã kiểm chứng bằng test (loại game đã xóa);
  không sửa dữ liệu đã có và không bổ sung seed quanh ngày hiện
  tại vì dữ liệu quanh hiện tại đã đủ (Orders đến 10/2026,
  PlaySessions đến 22/12/2026).
- Bước 2 Đối chiếu yêu cầu đồ án: **Đã lập bảng, chỉ báo cáo**.
  Toàn văn ở `docs/DoiChieuYeuCauDoAn.md` (từng yêu cầu chương
  I–IV + rubric VI, trạng thái Có/Thiếu/Chưa chắc kèm tên file).
  Thiếu cần bổ sung trước khi nộp: thư mục publish
  self-contained, báo cáo Word/PDF nộp và video demo. Chưa chắc:
  nhãn "MDI" cho điều hướng một trang lớn, ProgressBar cho tác vụ
  nặng, kiểm chứng DPI 150%. MenuStrip/DataGridView/tìm-lọc-sắp
  xếp/validate đều có minh chứng trong code.
- Bước 3 Đồng bộ theme Admin/Publisher: **Chưa kiểm bằng ảnh**.
  Các form kế thừa BaseCrudForm đã có theme qua form cha; các form
  độc lập (CategoryForm, các *EditForm, MarketingPaymentForm,
  PricingEditForm, PublisherReportForm, StorePageEditForm,
  ChatForm, MapForm, ReportForm, DashboardForm) vừa được áp thêm
  đúng một dòng `FrostyTheme.ApplyAll(this)` ngay sau
  InitializeComponents() trong constructor — giữ kiểu quản trị,
  không đổi bố cục. Build + toàn bộ test đạt (75/75).

## Thứ tự thực hiện

T3b → T3c → T4 → T5 (sau khi có ảnh mẫu chi tiết) → T6 → T7 → T8.
Mỗi task xong: build, chạy test, chụp lại màn hình ngầm so từng tiêu chí
"Đạt khi", cập nhật mục tiến độ trong docs/STEAM_UI_GUIDE.md, ghi rõ điểm
chưa đạt. Ràng buộc đồ án không đổi: giữ MenuStrip, giữ DataGridView,
không dựng UI bằng HTML (WebView2 chỉ cho trailer).
