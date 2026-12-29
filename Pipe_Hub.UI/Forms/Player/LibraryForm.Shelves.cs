using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class LibraryForm
{
    private void BuildLeftRows()
    {
        foreach (var row in _leftRows) row.Dispose();
        _leftRows.Clear();

        // Thêm ngược để dòng đầu tiên nằm trên cùng (Dock.Top).
        for (var i = _filteredLibrary.Count - 1; i >= 0; i--)
        {
            var item = _filteredLibrary[i];
            var row = new Panel
            {
                Dock = DockStyle.Top,
                Height = Px(36),
                Margin = new Padding(0, 0, 0, 2),
                BackColor = (_selected?.GameId == item.GameId) ? FrostyTheme.AccentDark : Color.Transparent,
                Tag = "frosty-transparent"
            };

            var btn = new Button
            {
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                Text = item.GameTitle,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(40, 0, 8, 0),
                Font = (_selected?.GameId == item.GameId) ? FrostyTheme.HeaderFont : FrostyTheme.UiFont,
                ForeColor = (_selected?.GameId == item.GameId) ? Color.White : FrostyTheme.Text,
                BackColor = Color.Transparent,
                AutoEllipsis = true,
                Tag = item.GameId
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = FrostyTheme.Panel;
            btn.FlatAppearance.MouseDownBackColor = FrostyTheme.AccentDark;
            btn.UseMnemonic = false;
            btn.Click += async (_, _) => await SelectGameAsync(item);

            var icon = new PictureBox
            {
                Location = new Point(8, 7),
                Size = new Size(24, 24),
                SizeMode = PictureBoxSizeMode.Normal,
                BackColor = FrostyTheme.PanelSoft,
                Tag = item.GameTitle
            };
            icon.Paint += CoverCrop_Paint;
            icon.Disposed += (_, _) => icon.Image?.Dispose();

            row.Controls.Add(btn);
            row.Controls.Add(icon);
            icon.BringToFront();
            icon.Cursor = Cursors.Hand;
            icon.Click += (_, _) => btn.PerformClick();

            _leftRows.Add(row);
            _leftList.Content.Controls.Add(row);
            _ = LoadCoverVariantAsync(icon, item.CoverImagePath, "cover.jpg");
        }
    }

    private void BuildHome(bool narrowed)
    {
        _quickPlay = null;
        ClearFlow(_recentFlow);
        ClearFlow(_gridFlow);
        ClearFlow(_suggFlow);

        List<LibraryItemDto> recent = narrowed ? [] : _filteredLibrary
            .Where(g => _session.GameId == g.GameId || g.LastPlayedAt.HasValue || g.TotalPlayMinutes > 0)
            .OrderByDescending(g => _session.GameId == g.GameId)
            .ThenByDescending(g => g.LastPlayedAt ?? DateTime.MinValue)
            .ThenByDescending(g => g.TotalPlayMinutes)
            .Take(4)
            .ToList();

        _lblRecentHeader.Visible = recent.Count > 0;
        _recentFlow.Visible = recent.Count > 0;
        foreach (var item in recent)
            _recentFlow.Controls.Add(BuildTile(item, true, item == recent[0]));

        _lblAllHeader.Visible = true;
        _lblAllHeader.Text = _filteredLibrary.Count == 0
            ? "Không có game phù hợp. Hãy đổi bộ lọc hoặc từ khóa."
            : $"{(narrowed ? "Kết quả" : "Tất cả trò chơi")}  ({_filteredLibrary.Count})";
        _gridFlow.Visible = _filteredLibrary.Count > 0;
        foreach (var item in _filteredLibrary)
            _gridFlow.Controls.Add(BuildTile(item));

        var suggestions = narrowed ? [] : BuildSuggestions();
        _lblSuggHeader.Visible = suggestions.Count > 0;
        _suggFlow.Visible = suggestions.Count > 0;
        foreach (var game in suggestions)
        {
            var card = new SteamGameCard(game, OpenSuggestionDetail, null, _cache);
            card.Margin = new Padding(0, 0, 12, 12);
            _suggFlow.Controls.Add(card);
        }
    }

    private static void ClearFlow(FlowLayoutPanel flow)
    {
        while (flow.Controls.Count > 0)
            flow.Controls[^1].Dispose();
    }

    private List<GameDto> BuildSuggestions()
    {
        if (_allLibrary.Count == 0 || _allGames.Count == 0) return new List<GameDto>();
        var ownedIds = _allLibrary.Select(g => g.GameId).ToHashSet();
        var ownedGenres = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in _allGames.Where(x => ownedIds.Contains(x.Id)))
            foreach (var genre in g.GenreNames)
                ownedGenres.Add(genre);
        if (ownedGenres.Count == 0) return new List<GameDto>();

        return _allGames
            .Where(g => !ownedIds.Contains(g.Id) && g.GenreNames.Any(ownedGenres.Contains))
            .OrderByDescending(g => g.SteamReviewCount)
            .Take(4)
            .ToList();
    }

    private Control BuildTile(LibraryItemDto item, bool recent = false, bool featured = false)
    {
        var tile = new LibraryTile(item, _cache, recent, featured);
        tile.Click += async (_, _) => await SelectGameAsync(item);
        if (!featured) return tile;

        var host = new BufferedPanel { BackColor = FrostyTheme.DetailSide };
        tile.Dock = DockStyle.Fill;
        var play = new FrostyButton(primary: true, buy: true)
        {
            Text = _session.GameId == item.GameId ? "Đang chơi" : "▶  CHƠI",
            Size = new Size(Px(148), Px(40)), AccessibleName = $"Chơi {item.GameTitle}"
        };
        _quickPlay = play;
        play.Tag = item.GameId;
        host.Controls.AddRange([play, tile]);
        host.Resize += (_, _) => play.Location = new Point(Px(20), host.Height - play.Height - Px(16));
        play.Click += async (_, _) =>
        {
            await SelectGameAsync(item);
            if (!IsDisposed && _selected?.GameId == item.GameId && !_session.GameId.HasValue && !play.IsDisposed)
                await OnPlayToggleClickedAsync();
        };
        return host;
    }

    private void OpenSuggestionDetail(int gameId)
    {
        for (Control? c = this; c is not null; c = c.Parent)
        {
            if (c is Pipe_Hub.UI.Forms.Main.MainForm main)
            {
                main.OpenGameDetailPage(gameId);
                return;
            }
        }
    }

    // ===== Ảnh bìa: biến thể library_600x900 / library_hero, fallback cover, cover-crop =====
    private async Task LoadCoverVariantAsync(PictureBox target, string? coverImagePath, string variantFile)
    {
        if (string.IsNullOrWhiteSpace(coverImagePath))
        {
            await _cache.LoadIntoAsync(target, null);
            return;
        }
        var variant = VariantWebPath(coverImagePath, variantFile);
        if (variant is not null && SteamGameCard.ResolveImagePath(variant) is not null)
        {
            await _cache.LoadIntoAsync(target, variant);
            return;
        }
        await _cache.LoadIntoAsync(target, coverImagePath);
    }

    private static string? VariantWebPath(string coverImagePath, string variantFile)
    {
        var idx = coverImagePath.LastIndexOf('/');
        if (idx < 0) idx = coverImagePath.LastIndexOf('\\');
        return idx >= 0 ? coverImagePath[..(idx + 1)] + variantFile : variantFile;
    }

    private void CoverCrop_Paint(object? sender, PaintEventArgs e)
    {
        var pic = (PictureBox)sender!;
        if (pic.Image is not null)
        {
            e.Graphics.Clear(pic.BackColor);
            FrostyTheme.DrawStoreImage(e.Graphics, pic.Image, pic.ClientRectangle);
            return;
        }

        // Banner đã có tiêu đề riêng.
        var isBanner = pic == _bannerBox;
        GeneratedCover.Draw(e.Graphics, pic.ClientRectangle, pic.Tag as string, showTitle: !isBanner);
    }
}
