# LOG HỘI THOẠI — PIPE_HUB (D19)

> Bắt đầu: 2026-10-22
> Tiếp nối ConversationLog_D18.md.

## 1. Tóm tắt D19

| Task | Nội dung | Kết quả |
|------|----------|---------|
| D19.1 | IEmailService + EmailService (MailKit/MimeKit) | OK, chưa commit |
| D19.2 | Tích hợp email vào OrderService.PurchaseAsync + NotificationForm | OK, chưa commit |
| D19.3 | DI + wire menu Admin + commit D19 | OK — commit 0865ef7 |
| D19.5 | Fix 5 lỗi IDOR / Library / CSV export / duyệt lại game | OK, chưa commit |
| D19.6 | Commit D19.5 | OK — commit ccf7907 |
| D19.7 | UX form Auth (IME off, chặn dấu cách, hiện mật khẩu, auto-focus) | OK, chưa commit |
| D19.8 | Chặn triệt để tiếng Việt có dấu bằng Regex (TextBoxHelper) | OK, chưa commit |
| D19.9 | Fix vị trí caret trong TextBoxHelper | OK, chưa commit |
| D19.10 | Chặn ký tự có dấu ngay ở KeyPress (bỏ BlockSpaceKeyPress) | OK, chưa commit |
| D19.11 | Chặn dấu cách ngay ở KeyPress cho ô Mật khẩu | OK, chưa commit |
| D19.12 | TextChanged + cờ chống đệ quy (chặn EVKey/VNI) | OK, chưa commit |
| D19.13 | Tắt IME bằng ImmAssociateContext cho 8 ô nhập Auth | OK, chưa commit |
| D19.14 | SafeTextBox override WndProc chặn WM_CHAR (8 ô Auth) | OK, chưa commit |
| D19.15 | SafeTextBox rollback ký tự bị Backspace xóa oan (EVKey/VNI) | OK, chưa commit |
| D19.16 | Dọn dẹp code Auth (bỏ Win32/rollback/KeyPress, giữ chặn space) | OK, chưa commit |
| D19.17 | Fix caret trong Sanitize + xóa ImeMode khỏi 8 ô Auth | OK, chưa commit |

## 2. Ghi chú D19.1

- `BLL/Interfaces/IEmailService.cs` (mới): `Task<bool> SendEmailAsync(string toEmail, string subject, string htmlBody)` kèm XML doc.
- `BLL/Services/EmailService.cs` (mới): inject `ILogService`; hằng `SmtpHost = "localhost"`, `SmtpPort = 1025`, `SenderEmail = "no-reply@pipehub.local"`, `SenderName = "Pipe Hub System"`.
- Luồng gửi: `MimeMessage` → `BodyBuilder { HtmlBody = htmlBody }` → `SmtpClient` (`Timeout = 3000`) → `ConnectAsync(SecureSocketOptions.None)` → `SendAsync` → `DisconnectAsync(true)`.
- Thành công: ghi log `"SendEmail"`; lỗi: bắt `Exception`, ghi log `"SendEmailFailed"`, vẫn `return true` để không làm sập luồng chính.
- Package: repo đã có `MailKit 4.18.1` từ D1 (chưa dùng); user chọn giữ 4.18.1 thay vì hạ 4.8.0, thêm `MimeKit 4.18.1` vào `Pipe_Hub.BLL.csproj`. Lệnh `dotnet add` bị chặn bởi quyền shell của repo nên thêm `PackageReference` trực tiếp.
- Không DI, không UI, không sửa `OrderService`, không commit.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass.

## 3. Ghi chú D19.2

- `BLL/Services/OrderService.cs`: thêm field `IEmailService _emailService` + tham số thứ 4 trong constructor.
- Trong `PurchaseAsync`: lấy `userEmail` bằng `context.Users.Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync()` **trước** `transaction.CommitAsync()` (tránh dùng context đã disposed).
- Sau commit: `_ = _emailService.SendEmailAsync(userEmail, "Xác nhận mua game thành công - Pipe Hub", emailBody)` (fire-and-forget), có guard `!string.IsNullOrWhiteSpace(userEmail)`; `emailBody` HTML gồm Mã đơn, Tên game, Tổng tiền (`N0`).
- Đánh số lại comment: 11 = Gửi email, 12 = Log, 13 = Load lại DTO.
- `UI/Forms/Admin/NotificationForm.cs` (mới): kế thừa `BaseCrudForm`, inject `ILogService`; `Text = "Lịch sử gửi Email"`; ẩn `_btnAdd/_btnEdit/_btnDelete`; `OnRefreshClickedAsync` gọi `GetLogsByFilterAsync(null, null, "SendEmail", null)`; grid ẩn `Id`, cột Thời gian/Người dùng/Hành động/Chi tiết; `OnSearchChanged` lọc client-side theo `Details` hoặc `Username`.
- `Tests/Services/OrderServiceTests.cs`: thêm `_emailService = Substitute.For<IEmailService>()`, truyền vào 4 chỗ khởi tạo `OrderService` (bắt buộc để build pass).
- Không DI, không wire menu, không commit.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass.

## 4. Ghi chú D19.3

- `BLL/Extensions/ServiceCollectionExtensions.cs`: thêm block `// ===== Email Service (MailKit — Chương 9) =====` + `services.AddTransient<IEmailService, EmailService>();` ngay dưới Payment Gateway.
- UI `Program.cs`: thêm `services.AddTransient<Pipe_Hub.UI.Forms.Admin.NotificationForm>();` sau `SystemConfigForm`.
- `MainForm.BuildAdminMenu`: chèn `menuNotification` ("Lịch sử Email") → `OpenMdiChild<NotificationForm>()` ngay dưới `menuLog` ("Xem log hệ thống").
- Không còn placeholder D19; chỉ còn method `AddPlaceholderItem` chưa dùng (giữ nguyên từ D18).
- Verify: build PASS 14 warning / 0 error; test 62/62 pass.
- Staging: `git add Pipe_Hub.BLL/ Pipe_Hub.UI/ Pipe_Hub.Tests/` → `ChangePasswordForm.resx` bị stage theo thư mục → `git reset --` loại bỏ; không add `opencode.json` và `docs/`.
- Commit `0865ef7` "D19: Notification history UI & Email integration in OrderService" — 9 file, +241/−7. Chưa push.

## 5. Ghi chú D19.5 — Fix review Critical/High

- A. `BLL/Services/KeyService.cs` (`GenerateQrCodeAsync`): `if (_currentUser.IsPlayer && ...)` → `if (!_currentUser.IsAdmin && !_currentUser.IsPublisher && key.Order?.UserId != _currentUser.UserId)`.
- B. `BLL/Services/OrderService.cs` (`GetByIdAsync`): tương tự với `order.UserId` — chặn IDOR, Admin/Publisher không bị chặn nhầm.
- C. `BLL/Services/LibraryService.cs` (`GetMyLibraryAsync`): bỏ `&& !g.IsDeleted` để game đã mua luôn hiển thị dù publisher xóa mềm.
- D. `BLL/Services/CsvKeyExporter.cs` (`ExportAsync`): thêm nhánh `else` mặc định `k.Status == KeyStatus.Available` khi không truyền `statusFilter`.
- E. `BLL/Services/GameService.cs` (`UpdateAsync`, `UpdatePricingAsync`, `UpdateStorePageAsync`): trước `SaveChangesAsync()` thêm `if (game.Status == GameStatus.Approved) game.Status = GameStatus.Pending;`.
- Test: `CsvKeyExporterTests.ExportAsync_WhenHasKeys_WritesAllRows` khẳng định hành vi cũ → đổi thành `ExportAsync_WhenNoStatusFilter_ExportsOnlyAvailable` (2 dòng Available, `DoesNotContain("Activated")`), theo xác nhận của user.
- Verify: build PASS 14 warning / 0 error; test 62/62 pass.
- Không commit.

## 6. Ghi chú D19.6

- Staging: `git add Pipe_Hub.BLL/ Pipe_Hub.UI/ Pipe_Hub.Tests/` → `ChangePasswordForm.resx` bị stage theo thư mục → `git reset --` loại bỏ; không add `opencode.json` và `docs/`.
- Commit `ccf7907` "D19.5: Fix critical security (IDOR) and logic bugs (Library, CSV Export, Game Approval)" — 6 file, +21/−7.
- Chưa push.

## 7. Ghi chú D19.7 — UX form Auth

- Dùng chung handler `BlockSpaceKeyPress` (private static, mỗi form): `if (e.KeyChar == ' ') e.Handled = true;`.
- `LoginForm`: `_txtUsername`, `_txtPassword` có `ImeMode = ImeMode.Disable` + chặn dấu cách; checkbox `_chkShowPassword` ("Hiện mật khẩu") tại (170, 157) size 180×20, toggle `_txtPassword.UseSystemPasswordChar`; `Load += (s,e) => _txtUsername.Focus()`; password `.Trim()` khi gửi Service.
- `RegisterForm`: IME + chặn dấu cách cho `_txtUsername`, `_txtPassword`, `_txtConfirmPassword`; checkbox chèn sau hàng ConfirmPassword (`y += 26`), toggle cả 2 ô mật khẩu; `Load` focus `_txtUsername`; trim password + confirm.
- `ChangePasswordForm`: IME + chặn dấu cách cho 3 ô mật khẩu; checkbox chèn giữa hàng Confirm và nút (`y += 32` rồi `y += 30` thay cho `y += 42`), toggle cả 3 ô; `Load` focus `_txtOldPassword`; trim cả 3.
- Không đổi logic gọi Service, không đổi màu sắc, không commit.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass.

## 8. Ghi chú D19.8 — Regex chặn tiếng Việt (Unikey)

- `UI/Helpers/TextBoxHelper.cs` (mới): extension `SanitizeUsername` (cho phép `a-z A-Z 0-9 _ @ . -`) và `SanitizePassword` (cho phép chữ/số + `!@#$%^&*()_+=[]{};':"\|,.<>/?-`), dùng `Regex.Replace`, chỉ set lại `Text` khi có ký tự bị loại và cố giữ `SelectionStart`.
- Gắn `TextChanged` (đăng ký ngay sau `KeyPress`, trước `Validating`):
  - `LoginForm`: `_txtUsername`, `_txtPassword`.
  - `RegisterForm`: `_txtUsername`, `_txtPassword`, `_txtConfirmPassword`.
  - `ChangePasswordForm`: `_txtOldPassword`, `_txtNewPassword`, `_txtConfirmNewPassword`.
- Giữ nguyên `ImeMode.Disable` + `BlockSpaceKeyPress` của D19.7 (3 lớp bảo vệ).
- Lưu ý: công thức đặt lại caret trong helper là `pos - (txt.Text.Length - cleanText.Length)` tính **sau** khi gán `Text` nên hiệu số luôn 0 → caret giữ nguyên vị trí cũ (chỉ lệch khi ký tự lỗi bị xóa ở giữa chuỗi). Giữ đúng code theo prompt, chưa sửa.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass.

## 9. Ghi chú D19.9 — Fix caret

- `UI/Helpers/TextBoxHelper.cs`: cả `SanitizeUsername` và `SanitizePassword` đổi thứ tự — tính `deletedCount = txt.Text.Length - cleanText.Length` và `pos = txt.SelectionStart` **trước** khi gán `txt.Text = cleanText`, sau đó `txt.SelectionStart = Math.Max(0, pos - deletedCount)`.
- Không đổi regex, không đổi event ở 3 form.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass. Không commit.

## 10. Ghi chú D19.10 — Chặn dấu ngay ở KeyPress

- `UI/Helpers/TextBoxHelper.cs` viết lại: `BlockInvalidUsernameKey` (bỏ qua `char.IsControl`; chặn `KeyChar > 127` và ký tự không thuộc letter/digit/`_@.-`), `BlockInvalidPasswordKey` (chỉ chặn `KeyChar > 127`); 2 hàm `Sanitize*` rút gọn còn gán `txt.Text = cleanText` khi khác nhau (chống Paste).
- 3 form bỏ hẳn method `BlockSpaceKeyPress`; `KeyPress` đổi sang `TextBoxHelper.BlockInvalidUsernameKey` (Username) và `BlockInvalidPasswordKey` (các ô mật khẩu). Giữ `TextChanged` Sanitize + `ImeMode.Disable`.
- Lưu ý: `BlockInvalidPasswordKey` không chặn dấu cách (chỉ chặn >127) nên dấu cách trong mật khẩu do `SanitizePassword` loại ở `TextChanged` (vẫn không gõ được, nhưng có thể nháy 1 ký tự).
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass. Không commit.

## 11. Ghi chú D19.11 — Chặn dấu cách ở KeyPress

- `UI/Helpers/TextBoxHelper.cs`: `BlockInvalidPasswordKey` đổi điều kiện thành `if (e.KeyChar > 127 || e.KeyChar == ' ')` → dấu cách bị chặn ngay, không còn nháy.
- Không đổi `BlockInvalidUsernameKey`, không đổi `Sanitize*`, không đổi 3 form.
- Build lần đầu FAIL do app Pipe_Hub.UI đang chạy khóa `Pipe_Hub.UI.exe` (MSB3027/MSB3021); sau khi user đóng app, build PASS 14 warning 0 error, test 62/62 pass. Không commit.

## 12. Ghi chú D19.12 — TextChanged + cờ chống đệ quy

- `UI/Helpers/TextBoxHelper.cs` viết lại: thêm `private static bool _isSanitizing`; `BlockInvalidUsernameKey` ghi rõ `e.KeyChar > 127 || e.KeyChar == ' ' || !letter/digit/_@.-`; `BlockInvalidPasswordKey` gọn 1 dòng `if (e.KeyChar > 127 || e.KeyChar == ' ') e.Handled = true;`.
- `SanitizeUsername`/`SanitizePassword` đổi từ extension method (this TextBox) sang handler `(object? sender, EventArgs e)`: guard `sender is not TextBox txt || _isSanitizing`, bọc phần gán `txt.Text = cleanText` trong `try/finally` bật/tắt cờ, vẫn giữ caret theo `deletedCount`.
- 3 form: `TextChanged += TextBoxHelper.SanitizeUsername` (Username) / `TextBoxHelper.SanitizePassword` (5 ô mật khẩu); các handler validation cũ (`_txtPassword.TextChanged`, `_txtNewPassword.TextChanged`) vẫn đăng ký sau nên chạy trên text đã lọc.
- Cờ chỉ chống đệ quy/tính lại Regex khi `Text` bị gán lại; ký tự do bộ gõ hook chèn thẳng vẫn có thể hiện 1 frame trước khi bị xóa (bản chất của TextChanged).
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass. Không commit.

## 13. Ghi chú D19.13 — Tắt IME bằng ImmAssociateContext

- `UI/Helpers/TextBoxHelper.cs`: thêm `using System.Runtime.InteropServices;`, `[DllImport("imm32.dll", CharSet = CharSet.Auto)] private static extern IntPtr ImmAssociateContext(IntPtr hWnd, IntPtr hIMC);` và extension `DisableIme(this TextBox txt)` — trong `txt.HandleCreated` gọi `ImmAssociateContext(txt.Handle, IntPtr.Zero)` để gỡ IME context.
- Gọi `DisableIme()` ngay sau khởi tạo control (trước `KeyPress`): LoginForm 2 ô, RegisterForm 3 ô, ChangePasswordForm 3 ô (tổng 8).
- Vẫn giữ 3 lớp bảo vệ cũ: `ImeMode.Disable`, `KeyPress` chặn ký tự >127/dấu cách, `TextChanged` lọc Regex.
- Giới hạn: `ImmAssociateContext` chỉ tắt IME của HWND; nếu EVKey/Unikey dùng low-level hook chèn ký tự trực tiếp (không qua IME) thì `TextChanged` vẫn là lớp chặn cuối.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass. Không commit.

## 14. Ghi chú D19.14 — SafeTextBox (WndProc / WM_CHAR)

- `UI/Controls/SafeTextBox.cs` (mới): `SafeTextBox : TextBox`, `WM_CHAR = 0x0102`, `[DefaultValue(false)] bool AllowSpace`, override `WndProc` — với `WM_CHAR`: cho qua `\b \r \n \t`, `return` (không gọi base) khi `c > 127 || (!AllowSpace && c == ' ')`, còn lại gọi `base.WndProc`.
- 8 ô nhập Auth đổi sang `SafeTextBox` (khai báo field + khởi tạo): LoginForm 2, RegisterForm 3 (`_txtUsername`, `_txtPassword`, `_txtConfirmPassword` — `_txtEmail`/`_txtFullName`/`_txtCountry` vẫn `TextBox`), ChangePasswordForm 3. Thêm `using Pipe_Hub.UI.Controls;`.
- Giữ nguyên `DisableIme()`, `KeyPress` và `TextChanged` (Regex lọc Paste) của D19.12/D19.13.
- Build lần đầu FAIL `error WFO1000` ở property `AllowSpace` (WinForms analyzer bắt buộc cấu hình serialize) → thêm `using System.ComponentModel;` + `[DefaultValue(false)]`; build lại PASS.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass. Không commit.

## 15. Ghi chú D19.15 — Rollback ký tự bị xóa oan

- `UI/Controls/SafeTextBox.cs`: thêm `WM_KEYDOWN/WM_KEYUP`, `Stack<(int cursorPos, char deletedChar)> _deletedHistory`, `_isRecovering`.
- `WM_KEYDOWN` + `Keys.Back` + `SelectionLength == 0` + `SelectionStart > 0` → lưu `(pos, charToDelete)` khi ký tự `<= 127`; stack giới hạn 5 (cắt còn 4 mục mới nhất theo đúng code prompt).
- `WM_CHAR` là ký tự `> 127` (hoặc space khi `!AllowSpace`) → nếu stack có dữ liệu thì `Pop()` và `Text.Insert(pos, deletedChar)` (bọc `_isRecovering` + `try/finally`, đặt caret `pos + 1`), sau đó `return` để chặn ký tự có dấu.
- Không sửa 3 form (đã dùng `SafeTextBox` từ D19.14).
- Hệ quả cần biết: heuristic "Backspace rồi tới ký tự lỗi" cũng đúng với người dùng bấm Backspace thật rồi gõ ký tự có dấu → ký tự vừa xóa bị chèn lại; lịch sử không bị xóa khi gõ ký tự hợp lệ nên có thể còn mục cũ.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass. Không commit.

## 16. Ghi chú D19.16 — Dọn dẹp code Auth sau khi dùng EVKey Exclude

- `UI/Controls/SafeTextBox.cs`: bỏ toàn bộ rollback (`WM_KEYDOWN`/`WM_KEYUP`, `Stack _deletedHistory`, `_isRecovering`); chỉ còn `WM_CHAR` — cho qua `\b \r \n \t`, `return` khi `c > 127 || (!AllowSpace && c == ' ')` (mặc định `AllowSpace = false` nên vẫn chặn dấu cách cho Username/Password).
- `UI/Helpers/TextBoxHelper.cs`: chỉ còn `SanitizeUsername`/`SanitizePassword(object?, EventArgs)` để lọc khi Paste; đã xóa `ImmAssociateContext`, `DisableIme`, `BlockInvalidUsernameKey`, `BlockInvalidPasswordKey`, cờ `_isSanitizing`.
- 3 form: bỏ 8 dòng `.DisableIme()` + 8 dòng `.KeyPress += TextBoxHelper.BlockInvalid...`; giữ `.TextChanged += TextBoxHelper.Sanitize...`; vẫn `new SafeTextBox` cho 8 ô (Login 2, Register 3, ChangePassword 3). Thuộc tính `ImeMode = ImeMode.Disable` trong object initializer vẫn giữ (không nằm trong yêu cầu xóa).
- Grep xác nhận không còn `DisableIme|BlockInvalid|ImmAssociateContext|_isSanitizing|_deletedHistory` trong mã nguồn.
- Lưu ý: công thức caret trong code prompt tính sau khi gán `txt.Text` nên quay lại hành vi D19.8 (caret giữ nguyên vị trí cũ, lệch khi paste ở giữa chuỗi) — đã giữ đúng như prompt.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass. Không commit.

## 17. Ghi chú D19.17 — Fix caret + bỏ ImeMode

- `UI/Helpers/TextBoxHelper.cs`: cả 2 hàm `Sanitize*` tính `deletedCount` và `pos` TRƯỚC khi gán `txt.Text = cleanText`, rồi `SelectionStart = Math.Max(0, pos - deletedCount)` (khôi phục fix D19.9).
- 3 form Auth: xóa 8 dòng `ImeMode = ImeMode.Disable` (LoginForm 2, RegisterForm 3, ChangePasswordForm 3); các initializer nhiều dòng của LoginForm bỏ luôn dấu phẩy cuối. Grep xác nhận không còn `ImeMode`.
- Việc chặn ký tự có dấu/dấu cách vẫn do `SafeTextBox` (WM_CHAR) + `Sanitize*` khi Paste.
- Build: PASS, 14 warning, 0 error. Test: 62/62 pass. Không commit.
