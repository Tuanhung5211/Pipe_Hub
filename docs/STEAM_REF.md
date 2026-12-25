# STEAM_REF.md — Tài liệu tham khảo giao diện Steam thật (chụp 18/12/2026)

Phương pháp: khách (không đăng nhập), `tools/steam-ref-capture.js` (Playwright/Chromium),
URL kèm `?l=vietnamese&cc=vn`, cookie `birthtime=631152001`. Mỗi trang chụp fullPage ở
1280 và 1920 và đã mở xem từng ảnh mới tick [x]. Ảnh toàn trang: `ref/web/{nn}-{ten}-{rong}.png`;
ảnh thành phần: `ref/parts/`; số đo DOM gốc: `ref/measurements.json`.
Tuân thủ luật chống lặp: trang chi tiết vào đúng 3 lần (730 miễn phí, 381210 giảm giá,
1245620 nhiều đánh giá), cách nhau >=3 giây, tổng 12 lượt trang (<=30).

## Danh sách A — Tiến độ

- [x] 01 Trang chủ — `ref/web/01-home-{1280,1920}.png`
- [x] 02 Khám phá — `ref/web/02-explore-{1280,1920}.png` (chuyển hướng trang Đăng nhập,
      khách không xem được Khám phá; ảnh chụp là trang đăng nhập)
- [x] 03 Ưu đãi đặc biệt — `ref/web/03-specials-{1280,1920}.png`
- [x] 04 Bán chạy nhất — `ref/web/04-topselling-{1280,1920}.png`
- [x] 05 Top Charts — `ref/web/05-charts-{1280,1920}.png`
- [x] 06 Tìm kiếm `term=rpg` — `ref/web/06-search-rpg-{1280,1920}.png`
      (lần 1 dính `?l=` vào term nên chụp lại lần 2 đúng; fullPage bị cắt còn 2600px/2000px
      vì danh sách cuộn vô hạn cao tới 94.376px)
- [x] 07 Danh mục Chiến thuật (lấy từ menu trang chủ) — `ref/web/07-category-{1280,1920}.png`
- [x] 08 Chi tiết game x3 — `08a-app-free-cs2`, `08b-app-sale-dbd`, `08c-app-popular-eldenring`
- [x] 09 Giỏ hàng trống — `ref/web/09-cart-empty-{1280,1920}.png`
- [x] 10 Hỗ trợ — `ref/web/10-support-{1280,1920}.png`

Thành phần (`ref/parts/`): `menu-global-header.png`, `the-uu-dai.png` (cắt từ fullPage vì
DOM specials không có class card chuẩn), `o-gia-chip-giam-gia.png`, `khung-mua-game.png`,
`nhan-danh-gia.png`, `hero-media.png`, `hang-ket-qua-tim-kiem.png`, `bo-loc-tim-kiem.png`
(cắt từ fullPage 1920 vì selector bộ lọc không khớp DOM hiện tại).

## Chi tiết từng trang (mỗi trang đúng 5 dòng)

### 01 — Trang chủ
1. Bố cục: cột giữa ~940px căn giữa (đo từ ảnh 1920: x≈490–1430); trên cùng là banner mùa tràn ngang, dưới là các hàng ngang thẻ, tab danh sách trái + panel spotlight phải, footer.
2. Thành phần: header toàn cục ~104px (logo + menu + store nav + ô tìm phải); carousel nổi bật 3 capsule lớn; hàng thẻ Ưu đãi 3–4 thẻ/hàng kèm mũi tên hai bên; khối giá dạng chip -% + giá gạch + giá mới.
3. Tương tác: carousel tự chuyển + mũi tên ‹ ›; tab (Mới ra mắt/Bán chạy/Ưu đãi/Miễn phí) đổi danh sách; rê chuột thẻ nhấc nhẹ.
4. Pipe_Hub: StorefrontForm (T3/T3b). Khác biệt lớn nhất: (a) Steam trang chủ rộng 940px trong khi ta dùng 1200px cho mọi khối; (b) Steam có panel spotlight bên phải của các tab danh sách, ta chỉ có lưới thẻ; (c) banner mùa là artwork tràn ngang, ta là gradient phẳng.
5. Task: T3b (đã xong phần cột/gradient), phần tab+spotlight để sau nếu làm giàu trang chủ.

### 02 — Khám phá (/explore/)
1. Bố cục: bị chuyển hướng sang trang Đăng nhập (khách không xem được); form đăng nhập căn giữa trên nền artwork mờ.
2. Thành phần: thẻ đăng nhập hai cột (tên tài khoản | QR), nút xanh dương "Đăng nhập", ô "Ghi nhớ tôi".
3. Tương tác: đăng nhập bằng tài khoản hoặc QR; khách chỉ xem được form.
4. Pipe_Hub: không có trang Khám phá tương ứng (chỉ có Đăng nhập `LoginForm`). Khác biệt: Steam chặn khách, Pipe_Hub hiện mọi chức năng sau đăng nhập; không cần mô phỏng trang này.
5. Task: không có (ghi nhận để khỏi lặp lại lần sau).

### 03 — Ưu đãi đặc biệt
1. Bố cục: cột giữa ~940px; banner mùa trên cùng, rồi hàng capsule lớn, các hàng thẻ cuộn ngang, một khối danh sách dài nền tím/hồng (mục "Ưu đãi đặc biệt" dạng list), cuối là các hàng thẻ nhỏ.
2. Thành phần: thẻ capsule kèm chip -% xanh lá + giá gạch ngang + giá mới; mũi tên ‹ › hai bên từng hàng; nút "Xem tất cả".
3. Tương tác: bấm mũi tên chuyển trang hàng thẻ; rê chuột thẻ có hiệu ứng; mục list lọc theo tag/thể loại bên trái khối list.
4. Pipe_Hub: dải Ưu đãi ở StorefrontForm (T3b đã có nút ‹ ›). Khác biệt: (a) Steam có nhiều hàng ngang theo chủ đề, ta chỉ một hàng; (b) Steam có khối list dài phía dưới, ta không; (c) chip trang chủ dùng nền xanh sáng #a1cd44 chữ đen (xem bảng số đo), ta dùng chip tối #4a6b22 chữ lime.
5. Task: T3c (PriceBlock dùng chung 2 biến thể chip).

### 04 — Bán chạy nhất (Top 100)
1. Bố cục: rail lọc trái ~210px + danh sách phải rộng ~940px; tiêu đề lớn "BÁN CHẠY NHẤT" kèm ảnh nền mờ.
2. Thành phần: mỗi hàng cao ~54px: số hạng, capsule 184x69 thu nhỏ, tên game, chip -% + giá phải, icon xu hướng/platform; đầu trang có bộ lọc thời gian/tag bên trái.
3. Tương tác: lọc theo thời gian/tag tải lại danh sách; rê chuột hàng đổi nền; bấm hàng mở chi tiết.
4. Pipe_Hub: chưa có trang xếp hạng (gần nhất là SearchForm sắp xếp theo đánh giá). Khác biệt: (a) Steam có số hạng + icon xu hướng (mũi tên lên/xuống, người chơi song song); (b) rail lọc trái dạng văn bản thu gọn; (c) hàng cao cố định, giá căn phải cùng cột.
5. Task: T4 (hàng danh sách + ReviewBadge/PriceBlock), xếp hạng để sau.

### 05 — Top Charts (tổng quan)
1. Bố cục: rail điều hướng trái ~210px; cột nội dung ~950px: biểu đồ người chơi online, 2 cột Top bán chạy/Chơi nhiều nhất (ảnh lớn + top 5), thẻ Hàng tuần/Tháng/Năm, khối thống kê.
2. Thành phần: biểu đồ cột xanh phát sáng; thẻ top có ảnh capsule lớn + danh sách 1–5; nút "Xem tất cả 100".
3. Tương tác: bấm rail trái đổi bảng (thực/thuần/tuần/tháng/năm); biểu đồ là ảnh vẽ (canvas).
4. Pipe_Hub: DashboardForm phía admin/publisher là biểu đồ quản trị, không tương ứng trang Store này. Khác biệt: đây là trang public marketing; nếu làm trang xếp hạng cho Player cần số liệu CCU thật.
5. Task: chưa xếp (tham khảo cho Dashboard T7/T8 nếu mở rộng).

### 06 — Tìm kiếm (term=rpg)
1. Bố cục: cột 1200px đo từ DOM (#page_content 1200); danh sách kết quả trái rộng 878px, cột bộ lọc phải ~300px; trên cùng ô term + nút Tìm kiếm + dropdown sắp xếp.
2. Thành phần: hàng kết quả cao 72px (đo DOM): capsule trái 184x69, tên, ngày phát hành, icon tả/nền tảng, khối giá phải (chip -% 48x32 + giá gốc gạch + giá mới). Bộ lọc phải: slider giá, checkbox, khối "Thu hẹp theo..." xếp chồng.
3. Tương tác: rê chuột hàng đổi nền rgba(0,0,0,.2); lọc/bấm checkbox tải lại; cuộn vô hạn nạp thêm (đã quan sát danh sách dài vô tận khi cuộn).
4. Pipe_Hub: SearchForm (T4). Khác biệt lớn nhất: (a) bộ lọc của Steam ở phải, bản cũ của ta chưa có lọc cột phải; (b) Steam cuộn vô hạn, T4 đã chốt phân trang ~20 hàng (cần ghi nhận là khác biệt có chủ ý); (c) hàng Steam cao 72px với giá phải căn theo cột, hàng của ta dự kiến 69px.
5. Task: T4 (GameRowControl + PriceBlock + bộ lọc phải).

### 07 — Danh mục Chiến thuật (/category/strategy)
1. Bố cục: banner danh mục tràn ngang + tiêu đề "CHIẾN THUẬT"; cột giữa ~940px gồm carousel nổi bật, hàng thẻ, rồi khối danh sách lớn (rail lọc trái hẹp + các hàng thẻ cao có mô tả và ảnh chụp phụ bên phải).
2. Thành phần: hàng danh sách cao (~180px): capsule dọc trái, mô tả ngắn giữa, 2 ảnh chụp phải, giá dưới-phải; tab con dưới banner (Tổng quan/Bán chạy nhất/Theo lượt...).
3. Tương tác: tab con chuyển sắp xếp; bấm hàng mở chi tiết; lọc trái thu gọn.
4. Pipe_Hub: Storefront sidebar lọc + lưới thẻ. Khác biệt: (a) hàng danh mục của Steam "giàu" hơn thẻ của ta (có mô tả + ảnh chụp phụ) — catalogue vừa có ảnh chụp nên làm được ở T4 nếu muốn; (b) Steam đặt lọc trái ở trang danh mục nhưng lọc phải ở trang tìm kiếm (không nhất quán sẵn); (c) banner danh mục artwork tràn ngang.
5. Task: T4 (hàng danh sách), T7 nếu thêm trang danh mục riêng.

### 08 — Chi tiết game (CS2 miễn phí / DbD giảm giá / Elden Ring nhiều đánh giá)
1. Bố cục: cột 1200px đo DOM; breadcrumb "Tất cả trò chơi > Thể loại > Tên game" rồi tên lớn; cột trái ~780px gồm media carousel 16:9 + dải thumbnail dưới; cột phải ~375px: capsule, mô tả ngắn, đánh giá gần đây/tổng thể, ngày phát hành, nhà phát triển/phát hành, tag. Dưới là các khung mua xếp chồng, mô tả dài có ảnh, cấu hình, demo/phần thưởng, sản phẩm tương tự, khối đánh giá người dùng.
2. Thành phần: khung mua cao 92px/phiên bản (đo DOM) gồm tên phiên bản, dòng ưu đãi, chip -% #4c6b22 chữ #beee11 18px, giá gốc gạch, giá mới trắng, nút xanh lá "Thêm vào giỏ hàng"; nhãn đánh giá 375x18 chữ 13px màu #798a95 + số lượng xanh #66c0f4.
3. Tương tác: bấm thumbnail đổi media lớn, mũi tên hai bên; bấm tag lọc theo tag; nút giỏ hàng xanh lá thêm vào giỏ (khách bấm sẽ bị mời đăng nhập); review có nút hữu ích/bình chọn và lọc.
4. Pipe_Hub: GameDetailForm (T5). Khác biệt lớn nhất: (a) Steam có khung mua riêng theo từng phiên bản (bản thường/Gold/Deluxe) còn ta một khung duy nhất; (b) cấu hình hệ thống hai cột Tối thiểu/Khuyến nghị còn ta một TextBox cuộn; (c) Steam có biểu đồ histogram đánh giá + nút "Hữu ích" trên từng review, ta chưa có.
5. Task: T5 (khung mua dùng PriceBlock T3c, badge T8), histogram thuộc T8.

### 09 — Giỏ hàng trống
1. Bố cục: cột trái ~620px thông báo trống + 2 nút; cột phải ~320px khung "Tổng ước tính"; dưới là hàng "Khuyến nghị cho bạn" 3 thẻ.
2. Thành phần: hộp trống nền tối chữ "Giỏ hàng của bạn đang trống."; nút "Tiếp tục mua sắm" (xám) và "Tiếp tục tới bước thanh toán" (xanh dương, mờ khi trống); khung tổng phải có nút thanh toán xanh dương.
3. Tương tác: bấm tiếp tục mua sắm về trang chủ; nút thanh toán khi trống không bấm được ý nghĩa.
4. Pipe_Hub: CartForm (T7). Khác biệt: (a) Steam có khung Tổng ước tính cố định bên phải, ta đặt tổng ở dưới trái; (b) Steam hiện gợi ý khi giỏ trống; (c) nút thanh toán của Steam giỏ hàng là xanh dương (khác nút xanh lá thêm vào giỏ ở trang chi tiết).
5. Task: T7.

### 10 — Hỗ trợ (help.steampowered.com)
1. Bố cục: cột giữa 950px đo DOM, nền gradient tối; tiêu đề + lời mời đăng nhập; danh sách sản phẩm phổ biến; các hàng chủ đề cao ~48px có mũi tên phải; ô tìm vấn đề ở cuối.
2. Thành phần: hàng chủ đề nền #2a475e-ish (đo gián tiếp qua ảnh), chữ trắng trái, chevron phải; nút đăng nhập xanh dương.
3. Tương tác: bấm hàng chủ đề mở cây hỗ trợ; ô tìm ở cuối lọc vấn đề.
4. Pipe_Hub: SupportForm là luồng ticket sau đăng nhập, không tương ứng trang khách này. Khác biệt: (a) Steam khách chỉ có chủ đề tĩnh + mời đăng nhập; (b) hàng chủ đề dạng nút dài toàn cột.
5. Task: không có (tham khảo trạng thái trống nếu cần trang trợ giúp khách).

## Số đo DOM (trích từ ref/measurements.json) và đối chiếu FrostyTheme

| Thành phần | Steam đo được | Tương ứng FrostyTheme |
|---|---|---|
| Cột nội dung app/search | 1200px (DOM `#page_content`) | Có sẵn: `ContentColumnWidth` (T3b) |
| Cột trang chủ/danh mục | ~940px (đo từ ảnh 1920: x≈490–1430) | Cần thêm: hằng `ContentColumnHome = 940` nếu muốn khớp trang chủ |
| Cột hỗ trợ | 950px (DOM) | Cần thêm: `ContentColumnSupport = 950` (chỉ dùng nếu làm trang trợ giúp khách) |
| Header toàn cục | selector đúng là `#global_header` (`.global_header` không tồn tại) | Có sẵn: renderer MenuStrip/ToolStrip của FrostyTheme |
| Chip giảm giá (khung mua) | 58x32, nền rgb(76,107,34) `#4c6b22`, chữ rgb(190,238,17) `#beee11`, Motiva Sans 18px/500, padding 0 6px | Chữ: `Lime` (#beee11) có sẵn khớp tuyệt đối; nền: cần thêm `DiscountBg = #4c6b22` (code hiện dùng rgb(74,107,34) lệch 2 đơn vị đỏ) |
| Chip giảm giá (hàng tìm kiếm) | 48x32, cùng hai màu, 14px/500 | Như trên (PriceBlock T3c dùng chung) |
| Chip trang chủ | 43x28, nền rgb(161,205,68) `#a1cd44`, chữ đen 14px/700 | Cần thêm: `DiscountBright = #a1cd44` cho thẻ ưu đãi trang chủ |
| Giá mới (khung mua) | trắng 14px (đo finalPrice) | Có sẵn: `Color.White` dùng trong FrostyButton/giá |
| Giá mới (hàng tìm kiếm) | rgb(198,212,223) 14px | Có sẵn: `Text` (#c7d5e0) khớp tuyệt đối |
| Nhãn đánh giá (hàng phải chi tiết) | 375x18, chữ 13px rgb(121,138,149), số lượng màu rgb(102,192,244) | Số lượng: `Accent` (#66c0f4) khớp; nhãn: gần `TextMuted` (#8f98a0) — đề xuất `ReviewMuted = #798a95` nếu muốn khớp tuyệt đối |
| Hàng kết quả tìm kiếm | 878x72, nền rgba(0,0,0,0.2), Motiva Sans 12px/300 | Cần thêm: `SearchRowBg = rgba(0,0,0,0.2)`, hằng chiều cao hàng 72 (T4 dự kiến 69 — lấy 72 theo đo) |
| Khung mua (một phiên bản) | rộng 780px cao 92px, chữ rgb(172,178,184) 14px | Cần thêm: `BuyBoxText = #acb2b8`; chiều rộng cột trái 780 suy từ khung mua |
| Ảnh media chính | thumbnail đo 375x175 (selector trúng thumb); khung media chiếm cột trái ~780px tỉ lệ 16:9 (từ ảnh chụp) | Có sẵn: cover-fit paint trong SteamGameCard/hero |
| Font chữ | "Motiva Sans" khắp nơi | Không có bản quyền — tương ứng hiện tại `UiFont` (Segoe UI) giữ nguyên |
| Màu nền tảng | Page #171a21 / Panel #1b2838 (FrostyTheme) | Đã khớp họ màu Steam theo đánh giá đợt 1 (8/10) |

## 10 chi tiết "làm app trông thật" quan trọng nhất

1. Cột nội dung căn giữa với nền gradient hai bên (940 trang chủ, 1200 chi tiết/tìm kiếm, 950 hỗ trợ) — nền tảng của cảm giác "Steam".
2. Chip giảm giá xanh đậm #4c6b22 chữ lime #beee11, giá gốc gạch ngang nhỏ nằm trên giá mới.
3. Hàng kết quả: capsule 184x69 bên trái, tên + ngày phát hành + icon nền tảng, khối giá phải, hàng cao 72px, hover nền rgba(0,0,0,.2).
4. Media carousel 16:9 với dải thumbnail dưới và mũi tên hai bên (bấm thumbnail đổi ảnh lớn).
5. Mỗi phiên bản một khung mua riêng, nút "Thêm vào giỏ hàng" xanh lá cùng hàng với giá.
6. Nhãn đánh giá tách hai hàng (gần đây / tổng thể), chữ số lượng màu xanh accent trong ngoặc.
7. Breadcrumb xám nhỏ "Tất cả trò chơi > Thể loại > Tên game" ngay trên tiêu đề lớn.
8. Cấu hình hệ thống hai cột Tối thiểu | Khuyến nghị đặt cạnh nhau.
9. Khối đánh giá người dùng có biểu đồ histogram + nút "Có/Không hữu ích" trên từng review.
10. Banner artwork theo mùa/danh mục tràn toàn chiều ngang phía trên cột nội dung (trang chủ, specials, danh mục) — thứ khiến Steam trông "sống" nhất.

## Ghi chú phát hiện ngoài phạm vi

- Lượt trước (chụp bằng trình duyệt tích hợp) phát hiện appId 596970 mà Steam phân giải
  thành Sunless Skies chứ không phải Sekiro; Sekiro trong dữ liệu seed của Pipe_Hub dùng
  appId 814380 (thư mục ảnh `814380` tồn tại) nên catalogue không bị ảnh hưởng — chỉ là
  appId tôi gõ sai khi chụp tay ở lượt trước. Không sửa code ở lượt này.
- Trang Khám phá (/explore/) ép đăng nhập với khách; trang chi tiết game vẫn xem được
  không cần đăng nhập (chỉ bấm mua/giỏ mới bị mời đăng nhập).
- Chưa làm (cần người dùng chụp tay bằng Steam client đã đăng nhập): Thư viện (của tôi),
  Hồ sơ, Ví, Giỏ hàng có hàng, Danh sách ước — bỏ vào `ref/client/` khi có.

## File liên quan

- Script chụp: `tools/steam-ref-capture.js` (chính), `tools/steam-ref-fixparts.js` (bổ sung phần thiếu).
- Ảnh toàn trang: `ref/web/` (24 file PNG hai cỡ 1280/1920; bản 06-search đã cắt còn phần đầu
  vì danh sách cuộn vô hạn).
- Ảnh thành phần: `ref/parts/` (8 file).
- Số đo gốc: `ref/measurements.json`; kết quả từng lượt: `ref/capture-results.json`.
