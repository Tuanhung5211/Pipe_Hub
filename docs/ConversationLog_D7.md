# LOG HỘI THOẠI — PIPE_HUB (D7)

> Bắt đầu: 2026-10-16
> Tiếp nối ConversationLog_D6.md.

## 1. Tóm tắt D7

| Task | Nội dung | Kết quả |
|------|----------|---------|
| D7.1 | IWishlistService + WishlistService + WishlistItemDto | OK |
| D7.2a | ILibraryService + LibraryService + LibraryItemDto | OK |
| D7.2b | LibraryForm 2 tab (Thư viện + Wishlist) | OK |
| D7.3 | OrderHistoryForm kế thừa BaseCrudForm | OK |
| D7.3-bis | Xóa dead code Wishlist + dispose dialog | OK |
| D7.4a | IUserService + UserService + ProfileBindingModel | OK |
| D7.4b | ProfileForm binding 2 chiều | OK |
| D7.5 | DI 3 service + 3 form + wire menu Player | OK |
| D7.6 | AuthServiceTests (20) + PasswordHasherTests (8) | OK |
| D7.7 | Publish self-contained win-x64 (publish/) — test chạy độc lập OK | OK |
| D7.8 | Commit D7 (4837040, 20 file, +2040/-7) | OK |

## 2. Trạng thái cuối D7

- Build: PASS, 6 warning NU1701, 0 error
- Test: 43/43 pass (thêm 28 case AuthService + PasswordHasher)
- Services: 10/12 (thêm Wishlist + Library, chưa DI)
- Git: đã commit 4837040 (D7) — CHƯA push (user tự push)
- Publish: self-contained win-x64 OK → thư mục publish/ (đã gitignore)
