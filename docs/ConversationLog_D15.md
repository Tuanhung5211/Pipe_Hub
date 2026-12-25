# LOG HỘI THOẠI — PIPE_HUB (D15)

> Bắt đầu: 2026-10-21
> Tiếp nối ConversationLog_D14.md.

## 1. Tóm tắt D15

| Task | Nội dung | Kết quả |
|------|----------|---------|
| D15.1 | ChatMessageDto + IChatService/FaqChatService (rule-based FAQ) | OK, chưa commit |
| D15.2 | Fix keyword "hi" + ChatForm UI (MDI child) | OK, chưa commit |
| D15.3 | Fix resize ChatForm + DI 2 dòng + wire menu "Trợ lý ảo" + commit D15 | OK — commit 04f9148 |

## 2. Ghi chú D15.1

- BLL: `DTOs/ChatMessageDto.cs` (mới, record 3 property: `IsUser`, `Message`, `Timestamp` — mặc định `DateTime.Now`).
- `Interfaces/IChatService.cs` (mới): `Task<string> GetResponseAsync(string userMessage)`.
- `Services/FaqChatService.cs` (mới, 61 dòng): chuẩn hóa input `Trim().ToLowerInvariant()`; input rỗng → câu fallback; chuỗi if-else `ContainsAny(...)` (helper `params string[]` + `StringComparison.Ordinal`) theo thứ tự: nạp tiền/nạp ví → mua game/thanh toán → đổi mật khẩu/mật khẩu → doanh thu/báo cáo → chào/hello/hi → cảm ơn/thanks → fallback "Xin lỗi, tôi chưa hiểu ý bạn...".
- Trả kết quả bằng `Task.FromResult(answer)` (không async/await vì không có I/O).
- Không dùng AI/LLM, không truy cập DB.
- Không đăng ký DI, không wire menu, không commit.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass.
- Ghi chú kỹ thuật: lúc verify, app `Pipe_Hub.UI` đang chạy (PID 21088) khóa `bin/Debug/net10.0-windows/*.dll` → build mặc định lỗi MSB3021/MSB3027 (không phải lỗi code). Đã build lại với `-p:BaseOutputPath` trỏ sang temp → PASS 14 warning / 0 error.
- Rủi ro đã biết: keyword `"hi"` khớp theo `Contains` nên có thể dương tính giả với các từ tiếng Việt chứa "hi" (VD: "thích", "hình", "nhiều"). Giữ đúng spec D15.1, chờ quyết định ở task sau nếu cần siết điều kiện.

## 3. Ghi chú D15.2

- Fix `Services/FaqChatService.cs`: nhánh chào thành `ContainsAny(message, "chào", "hello") || message == "hi" || message == "hi!"` — "hi" chỉ khớp khi cả câu đúng bằng "hi"/"hi!", hết dương tính giả.
- UI: `Forms/Shared/ChatForm.cs` (mới, 176 dòng, `Form` — không `BaseCrudForm`, inject `IChatService`), ClientSize 600×700, Text "Trợ lý ảo Pipe Hub".
- Layout: `_flowMessages` (FlowLayoutPanel, Dock Fill, AutoScroll, TopDown, WrapContents=false, nền trắng) + panel nhập (Dock Bottom, Height 60, Padding 10) chứa `_txtInput` (Dock Fill, Font 11) và `_btnSend` ("Gửi", Dock Right, Width 80, nền 0/120/215) + StatusStrip hiển thị trạng thái.
- `AppendMessage(text, isUser)`: Panel AutoSize/Margin 10 + Label AutoSize/MaximumSize (400,0)/Padding 10; User = LightBlue, Bot = LightGray; cuộn bằng `ScrollControlIntoView`.
- **Lệch spec có chủ đích:** trong `FlowLayoutPanel` (TopDown) `Dock = Right/Left` KHÔNG căn phải — FlowLayout xếp con theo Anchor/cellBounds (đã kiểm chứng trong `FlowLayout.cs` của .NET). Vẫn set `Dock` như spec nhưng căn phải thực tế bằng `bubble.Margin` trái = `flow.ClientSize.Width − bubble.PreferredSize.Width − 25`. Hệ quả: nếu resize form rộng ra sau khi đã chat, bong bóng User giữ margin cũ (không tự canh lại) — có thể bổ sung handler resize nếu cần.
- Gửi tin: `BtnSend_Click` và `TxtInput_KeyDown` (Enter + `SuppressKeyPress`) → `SendMessageAsync`: chặn rỗng, append User, clear input, disable nút + status "Đang trả lời...", `RunSafeAsync` gọi `GetResponseAsync`, `finally` bật nút + focus input.
- Không đăng ký DI, không wire menu, không commit.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass.

## 4. Ghi chú D15.3

- ChatForm: `bubble.Tag = isUser ? "user" : "bot"` trong `AppendMessage`; thêm `_flowMessages.Resize` (đặt ngay sau khối khởi tạo `_flowMessages`) duyệt `Controls`, với `Tag == "user"` tính lại `Margin` trái → bong bóng User dính phải cả khi resize.
- DI: `ServiceCollectionExtensions` thêm `AddTransient<IChatService, FaqChatService>()` (nhóm Reporting, ngay dưới `IReportService`); `Program.cs` thêm `AddTransient<Shared.ChatForm>()` sau `ReportForm`.
- Menu: `MainForm.BuildPlayerMenu` — menu "Trợ giúp" thay placeholder "Chatbot" (D18) bằng menu con "Trợ lý ảo" → `OpenMdiChild<ChatForm>()`; `using Pipe_Hub.UI.Forms.Shared;` đã có sẵn.
- Verify: build PASS 14 warning / 0 error; test 62/62 pass.
- Staging: `git add Pipe_Hub.BLL/ Pipe_Hub.UI/ Pipe_Hub.Tests/` → `ChangePasswordForm.resx` bị stage theo thư mục → `git reset --` loại bỏ; không add `opencode.json` và `docs/`.
- Commit `04f9148` "D15: Rule-based Chatbot UI (ChatForm) and keyword logic" — 7 file, +282/−1. Chưa push.
