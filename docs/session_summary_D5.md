# SESSION SUMMARY — PIPE_HUB (sau D5)

> Ngày xuất: 2026-10-14
> Đã hoàn thành: D1 → D5 (5/28 ngày)
> Context: Session mới bắt đầu từ đây.

## 1. Trạng thái cuối D5

- Commit gần nhất: 5bd6c2d
- Build: PASS, 6 warning NU1701, 0 error
- Test: 4/4 pass
- Working tree: clean (trừ 3 file docs/untracked: AgentResults_D2-D5.txt, UserPrompts_D2-D5.txt, + Prompt_0.txt + session_summary_D5.md này)
- 14 commit D2→D5 đã push

## 2. Kiến trúc

UI (WinForms) → BLL → DAL → SQL Server LocalDB

- 21 entity + 7 enum
- 7 service: Auth, Log, SystemConfig, Game, Wallet, Order, Key
- 21 Fluent API config, 2 migration
- Repository: IRepository<T> + Repository<T> + UnitOfWork + 3 repo
- 7 form: Login, Register, ChangePassword, MainForm, Store, Wallet, GameDetail
- Test: 4 test SQLite in-memory

## 3. DI lifetime

- CurrentUserContext, ISystemConfigService: Singleton
- IAuthService, ILogService, IGameService, IWalletService, IOrderService, IKeyService: Transient
- Forms: đăng ký trong Program.cs (trừ GameDetail dùng ActivatorUtilities)
- UnitOfWork: tạo thủ công trong PurchaseAsync

## 4. Tài khoản demo

- admin / Admin@123
- publisher1 / User@123
- player1 / User@123 (wallet ~301k)

## 5. Quyết định lớn đã chốt

- Repository Hybrid: Factory trực tiếp + UnitOfWork cho PurchaseAsync
- MDI Child cho Store/Wallet; ShowDialog cho GameDetail/ChangePassword
- Soft delete Review/Comment (HasQueryFilter)
- Wallet.RowVersion chống double-spend
- Transaction Purchase ÂM, TopUp DƯƠNG
- SQLite override RowVersion cho test
- Form Auth có OnFormClosing → AutoValidate=Disable

## 6. Roadmap D6

- D6.1: IReviewService + ReviewService (đang chờ)
- D6.2: Review UI trong GameDetailForm
- D6.3: Test phân quyền
- D6.4: Test ReviewService
- D6.5: Buffer
- D6.6: Commit D6

## 7. Địa chỉ

- Repo: C:\Code_Projects\VS\BTL_LTTQ\Pipe_Hub
- Remote: https://github.com/Tuanhung5211/Pipe_Hub.git
- DB: PipeHubDb (LocalDB)
- Serilog: %LocalAppData%\Pipe_Hub\logs\