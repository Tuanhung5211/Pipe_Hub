using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class LibraryForm
{
    private void BuildGamePanel()
    {
        _gamePanel = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowOnly,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            Padding = new Padding(16, 10, 16, 10),
            Visible = false
        };

        _lblInfo = new Label
        {
            Dock = DockStyle.Top,
            AutoEllipsis = false,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            Font = FrostyTheme.UiFont,
            Margin = new Padding(0, 0, 0, 8)
        };

        var infoHeader = SectionHeader("THÔNG TIN GAME");

        _achPanel = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowOnly,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent"
        };
        var achHeader = SectionHeader("THÀNH TỰU");

        // Dải dưới banner: nút CHƠI lớn + các ô thống kê.
        var strip = new TableLayoutPanel
        {
            Dock = DockStyle.Top, Height = 86, RowCount = 1, ColumnCount = 4,
            BackColor = FrostyTheme.PanelSoft, Padding = new Padding(4, 7, 4, 7)
        };
        foreach (float width in new[] { 21f, 27f, 27f, 25f })
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, width));
        _btnPlay = new FrostyButton(primary: true, buy: true)
        {
            Text = "▶  CHƠI", Dock = DockStyle.Fill, Margin = new Padding(4, 8, 4, 8),
            Font = FrostyTheme.SectionTitleFont
        };
        _btnPlay.Click += async (_, _) => await OnPlayToggleClickedAsync();
        strip.Controls.Add(_btnPlay, 0, 0);
        strip.Controls.Add(CreateStatBox("LẦN CHƠI CUỐI", out _lblLastPlayed), 1, 0);
        strip.Controls.Add(CreateStatBox("THỜI GIAN CHƠI", out _lblPlaytimeStat), 2, 0);
        strip.Controls.Add(CreateStatBox("THÀNH TỰU", out _lblAchStat), 3, 0);

        _lblGameTitle = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(0, 4, 0, 0),
            Text = "Chưa chọn game",
            Font = FrostyTheme.StoreText(DeviceDpi).LongTitle,
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            AutoEllipsis = true
        };

        _bannerBox = new PictureBox
        {
            Dock = DockStyle.Top,
            Height = 300,
            SizeMode = PictureBoxSizeMode.Normal,
            BackColor = FrostyTheme.PanelSoft
        };
        _bannerBox.Paint += CoverCrop_Paint;
        _bannerBox.Disposed += (_, _) => _bannerBox.Image?.Dispose();

        // Dock.Top xếp ngược thứ tự thêm: thêm từ dưới lên trên.
        _gamePanel.Controls.Add(_lblInfo);
        _gamePanel.Controls.Add(infoHeader);
        _gamePanel.Controls.Add(_achPanel);
        _gamePanel.Controls.Add(achHeader);
        _gamePanel.Controls.Add(BuildPackageBar());
        _gamePanel.Controls.Add(strip);
        var heading = new Panel { BackColor = FrostyTheme.DetailSide, Dock = DockStyle.Top, Height = 58, Padding = new Padding(14, 10, 10, 10) };
        _store.Click += (_, _) => { if (_selected != null) OpenSuggestionDetail(_selected.GameId); };
        heading.Controls.Add(_lblGameTitle);
        var items = new FrostyButton(secondary: true) { Text = "Vật phẩm", Dock = DockStyle.Right, Width = 112 };
        items.Click += async (_, _) =>
        {
            if (_selected is not { } game) return;
            using var dialog = new Shared.GameItemsForm(_items, game.GameId, game.GameTitle, manage: false);
            dialog.ShowDialog(this);
            if (!IsDisposed && TopLevelControl is Main.MainForm main) await main.LoadWalletBalanceAsync();
        };
        heading.Controls.Add(items);
        heading.Controls.Add(_manage);
        heading.Controls.Add(_store);
        _manage.Click += async (_, _) =>
        {
            if (_selected is not { } game || _transfer != null || _session.GameId == game.GameId) return;
            using var dialog = new GameStorageForm(game.GameId, game.GameTitle, _packages);
            _session.ManagingGame = game.GameId;
            try
            {
                dialog.ShowDialog(this);
                if (!IsDisposed) await this.RunSafeAsync(() => LoadPackageAsync(game.GameId, _selectionVersion));
            }
            finally { _session.ManagingGame = null; }
        };
        _gamePanel.Controls.Add(heading);
        _gamePanel.Controls.Add(_bannerBox);
    }

    private Panel CreateStatBox(string caption, out Label valueLabel)
    {
        var box = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = FrostyTheme.Panel,
            Padding = new Padding(6, 5, 6, 5)
        };
        var cap = new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            AutoEllipsis = true,
            Text = caption,
            Font = FrostyTheme.StoreText(DeviceDpi).SmallBold,
            ForeColor = FrostyTheme.TextMuted,
            BackColor = FrostyTheme.Panel
        };
        valueLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = "—",
            Font = FrostyTheme.HeaderFont,
            ForeColor = FrostyTheme.Accent,
            BackColor = FrostyTheme.Panel,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        box.Controls.Add(valueLabel);
        box.Controls.Add(cap);
        return box;
    }

    // ===== Chọn game / trang chủ / trạng thái trống =====
    private void HighlightSelection()
    {
        _homeButton.ForeColor = _selected == null ? FrostyTheme.Accent : FrostyTheme.Text;
        foreach (var row in _leftRows)
        {
            var button = row.Controls.OfType<Button>().First();
            bool active = Equals(button.Tag, _selected?.GameId);
            row.BackColor = active ? FrostyTheme.AccentDark : Color.Transparent;
            button.Font = active ? FrostyTheme.HeaderFont : FrostyTheme.UiFont;
            button.ForeColor = active ? Color.White : FrostyTheme.Text;
        }
    }

    private void ShowHome()
    {
        ++_selectionVersion;
        _transfer?.Cancel();
        _selected = null;
        _homePanel.SuspendLayout();
        try { BuildHome(CaptureView().Narrowed); }
        finally { _homePanel.ResumeLayout(true); }
        if (_quickPlay is { } play)
            play.Text = !_session.GameId.HasValue ? "▶  CHƠI" :
                Equals(play.Tag, _session.GameId) ? "Đang chơi" : "Mở trò chơi";
        HighlightSelection();
        _gamePanel.Visible = false;
        _homePanel.Visible = _allLibrary.Count > 0;
        ArrangeShelves();
        _emptyPanel.Visible = _allLibrary.Count == 0;
        _rightScroll.AutoScrollPosition = Point.Empty;
    }

    private Task? _selecting;

    private Task SelectGameAsync(LibraryItemDto item)
    {
        if (_selected?.GameId == item.GameId)
        {
            if (_selecting is { IsCompleted: false }) return _selecting;
            if (_packageState != null || _transfer != null) return Task.CompletedTask;
        }
        return LoadGamePageAsync(item);
    }

    private Task LoadGamePageAsync(LibraryItemDto item)
    {
        return _selecting = this.RunSafeAsync(async () =>
        {
            int version = ++_selectionVersion;
            _transfer?.Cancel();
            _packageState = null;
            _packageReadFailed = false;
            _selected = item;
            HighlightSelection();
            _homePanel.Visible = false;
            _emptyPanel.Visible = false;
            _gamePanel.Visible = true;
            _rightScroll.AutoScrollPosition = Point.Empty;
            ShowGamePage(item);
            await Task.WhenAll(LoadPackageAsync(item.GameId, version), LoadAchievementsAsync(item, version));
        });
    }

    private void ShowGamePage(LibraryItemDto item)
    {
        _lblGameTitle.Text = item.GameTitle;
        _bannerBox.Tag = item.GameTitle;
        _bannerBox.Image?.Dispose();
        _bannerBox.Image = null;
        _ = LoadCoverVariantAsync(_bannerBox, item.CoverImagePath, "library_hero.jpg");

        var game = _allGames.FirstOrDefault(g => g.Id == item.GameId);
        _store.Enabled = game != null;
        var lines = new List<string>();
        var publisher = FrostyTheme.DisplayPublisher(game?.PublisherName ?? item.PublisherName, null);
        if (!string.IsNullOrWhiteSpace(publisher)) lines.Add($"Nhà phát hành: {publisher}");
        if (game is not null && game.GenreNames.Count > 0) lines.Add($"Thể loại: {string.Join(", ", game.GenreNames)}");
        lines.Add($"Ngày mua: {item.PurchasedAt.ToLocalTime():dd/MM/yyyy} · Giá đã mua: {FrostyTheme.FormatPrice(item.PurchasePrice)}");
        if (!string.IsNullOrWhiteSpace(game?.Description))
            lines.Add(game.Description.Length > 400 ? game.Description[..400] + "…" : game.Description);
        _lblInfo.Text = string.Join("\r\n", lines);

        UpdateGameStats(item);
        RefreshGameActions();
        UpdateInfoHeight();
    }

    private void UpdateGameStats(LibraryItemDto? item = null)
    {
        item ??= _selected;
        if (item is null) return;

        _lblLastPlayed.Text = item.LastPlayedAt.HasValue
            ? item.LastPlayedAt.Value.ToLocalTime().ToString("dd/MM/yyyy")
            : "Chưa chơi";
        _lblPlaytimeStat.Text = FrostyTheme.FormatPlaytime(item.TotalPlayMinutes);
    }

    private async Task LoadAchievementsAsync(LibraryItemDto item, int version)
    {
        _lblAchStat.Text = "…";
        while (_achPanel.Controls.Count > 0) _achPanel.Controls[^1].Dispose();
        if (!_achievementDefinitions.TryGetValue(item.GameId, out var defs))
        {
            try
            {
                defs = await _achievementService.GetByGameAsync(item.GameId);
                if (IsDisposed || version != _selectionVersion) return;
                _achievementDefinitions[item.GameId] = defs;
            }
            catch (Exception ex)
            {
                if (IsDisposed || version != _selectionVersion) return;
                Serilog.Log.Warning(ex, "Không đọc được thành tựu game {GameId}", item.GameId);
                defs = [];
            }
        }
        var mine = _allAchievements
            .Where(a => string.Equals(a.GameTitle, item.GameTitle, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var byId = new Dictionary<int, PlayerAchievementDto>();
        foreach (var achievement in mine) byId.TryAdd(achievement.AchievementId, achievement);
        int unlockedCount = defs.Count > 0 ? defs.Count(d => byId.ContainsKey(d.Id)) : mine.Count;
        var totalForStat = defs.Count > 0 ? defs.Count : mine.Count;
        _lblAchStat.Text = totalForStat > 0
            ? $"{unlockedCount}/{totalForStat} ({100 * unlockedCount / totalForStat}%)"
            : $"{mine.Count} thành tựu";

        void AddRow(string name, string? desc, PlayerAchievementDto? unlocked)
        {
            // T8f: hàng tự vẽ (AchievementRow) — tên/mô tả trái, thanh 160px + % phải, không TableLayout/định vị tuyệt đối.
            var sub = unlocked is not null
                ? $"Đã mở khóa {unlocked.UnlockedAt.ToLocalTime():dd/MM/yyyy}" + (string.IsNullOrWhiteSpace(desc) ? string.Empty : $" · {desc}")
                : "Chưa mở khóa" + (string.IsNullOrWhiteSpace(desc) ? string.Empty : $" · {desc}");
            _achPanel.Controls.Add(new AchievementRow(name, sub, unlocked is not null));
        }

        if (defs.Count == 0 && mine.Count == 0)
        {
            var empty = new Label
            {
                Dock = DockStyle.Top,
                Height = 22,
                Text = "Chưa có thành tích nào cho game này.",
                ForeColor = FrostyTheme.TextMuted,
                BackColor = Color.Transparent,
                Tag = "frosty-transparent"
            };
            _achPanel.Controls.Add(empty);
            return;
        }

        if (defs.Count > 0)
        {
            // Dock.Top: thêm ngược để dòng đầu nằm trên cùng.
            for (var i = defs.Count - 1; i >= 0; i--)
            {
                AddRow(defs[i].Name, defs[i].Description, byId.GetValueOrDefault(defs[i].Id));
            }
        }
        else
        {
            for (var i = mine.Count - 1; i >= 0; i--)
                AddRow(mine[i].Name, mine[i].Description, mine[i]);
        }
    }
}
