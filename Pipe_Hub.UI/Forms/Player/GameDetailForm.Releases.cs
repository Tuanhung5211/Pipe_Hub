using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Forms.Player;

public partial class GameDetailForm
{
    private IReadOnlyList<BuildDto> _releases = [];
    private int _releaseIndex;
    private bool _fullNotes;
    private Panel _updates = null!;
    private Label _updateVersion = null!, _updateDate = null!, _notes = null!;
    private Button _newer = null!, _older = null!, _moreNotes = null!, _updatesLink = null!, _latestLink = null!;
    private Button[] _sectionLinks = [];

    private void BuildUpdates()
    {
        _updates = new BufferedPanel { BackColor = FrostyTheme.DetailBackdrop, Visible = false };
        _updateVersion = PageLabel("", Fonts.Nav, FrostyTheme.StoreWhite);
        _updateVersion.AutoEllipsis = true;
        _updateDate = PageLabel("", Fonts.ProductCaption, FrostyTheme.Accent);
        _notes = PageLabel("", Fonts.Body);
        _newer = DetailButton("‹", FrostyTheme.StoreWishlist, FrostyTheme.Text, () => ShowRelease(_releaseIndex - 1));
        _older = DetailButton("›", FrostyTheme.StoreWishlist, FrostyTheme.Text, () => ShowRelease(_releaseIndex + 1));
        _newer.AccessibleName = "Bản mới hơn";
        _older.AccessibleName = "Bản cũ hơn";
        _moreNotes = DetailButton("", FrostyTheme.PanelSoft, FrostyTheme.Accent, () =>
        {
            _fullNotes = !_fullNotes;
            LayoutPage();
            JumpTo(_updates);
        });
        _updates.Controls.AddRange([_updateVersion, _updateDate, _notes, _newer, _older, _moreNotes]);
        _latestLink = DetailButton("", FrostyTheme.DetailBackdrop, FrostyTheme.Accent, () =>
        {
            ShowRelease(0);
            JumpTo(_updates);
        });
        _latestLink.Visible = false;
        _latestLink.AccessibleName = "Xem bản cập nhật mới nhất";
        _page.Controls.AddRange([_updates, _latestLink]);

        Button Link(string caption, Control target) =>
            DetailButton(caption, FrostyTheme.PanelSoft, FrostyTheme.Accent, () => JumpTo(target));
        _updatesLink = Link("Cập nhật", _updates);
        _updatesLink.Visible = false;
        _sectionLinks = [_updatesLink, Link("Giới thiệu", _lblDescTitle), Link("Cấu hình", _lblReqTitle),
            Link("Đánh giá", _lblReviewsTitle)];
        _actions.Controls.AddRange(_sectionLinks);
    }

    private void JumpTo(Control target)
    {
        StopPreview();
        _scroller.Focus();
        _scroller.AutoScrollPosition = new Point(0, Math.Max(0, target.Top - Px(12)));
    }

    private void ShowRelease(int index)
    {
        _updates.Visible = _updatesLink.Visible = _latestLink.Visible = _releases.Count > 0;
        if (index < 0 || index >= _releases.Count) return;
        _latestLink.Text = $"Bản mới nhất   {_releases[0].Version}   ›";
        _releaseIndex = index;
        _fullNotes = false;
        var release = _releases[index];
        var time = DateTime.SpecifyKind(release.ReleasedAt!.Value, DateTimeKind.Utc).ToLocalTime();
        _updateVersion.Text = $"Phiên bản {release.Version}";
        _updateDate.Text = (index == 0 ? "CẬP NHẬT MỚI NHẤT" : "LỊCH SỬ CẬP NHẬT") +
            $"    •    {time:dd/MM/yyyy}    •    {index + 1}/{_releases.Count}";
        _notes.Text = string.IsNullOrWhiteSpace(release.PatchNotes)
            ? "Nhà phát hành chưa cung cấp ghi chú cho phiên bản này." : release.PatchNotes;
        _newer.Visible = _older.Visible = _releases.Count > 1;
        _newer.Enabled = index > 0;
        _older.Enabled = index + 1 < _releases.Count;
        LayoutPage();
    }

    private int ArrangeUpdate(int y, int width, int pad)
    {
        if (_releases.Count == 0) return y;
        int inner = width - 2 * pad;
        int arrows = _releases.Count > 1 ? Px(80) : 0;
        _older.SetBounds(width - pad - Px(34), pad, Px(34), Px(32));
        _newer.SetBounds(_older.Left - Px(38), pad, Px(34), Px(32));
        Wrapped(_updateDate, pad, pad, inner - arrows);
        _updateVersion.SetBounds(pad, _updateDate.Bottom + Px(4), inner - arrows, Fonts.Nav.Height + Px(6));
        Wrapped(_notes, pad, _updateVersion.Bottom + Px(6), inner);
        int limit = _notes.Font.Height * 4 + 3;
        bool longText = _notes.Height > limit;
        _moreNotes.Visible = longText;
        _notes.AutoEllipsis = longText && !_fullNotes;
        if (longText && !_fullNotes) _notes.Height = limit;
        _moreNotes.Text = _fullNotes ? "Thu gọn  ▴" : "Đọc toàn bộ  ▾";
        _moreNotes.SetBounds(pad, _notes.Bottom + Px(10), Px(144), Px(32));
        _updates.SetBounds(0, y, width, (longText ? _moreNotes.Bottom : _notes.Bottom) + pad);
        return _updates.Bottom + Px(28);
    }
}
