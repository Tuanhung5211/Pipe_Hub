using Pipe_Hub.BLL.Common;
using Pipe_Hub.BLL.DTOs;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.UI.Helpers;
using Serilog;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// UserControl hiển thị + CRUD review cho 1 game.
/// Ctor rỗng cho Designer — gọi LoadAsync(service, gameId) để khởi tạo runtime.
/// </summary>
public partial class ReviewPanel : UserControl
{
    private IReviewService? _reviewService;
    private int _gameId;
    private bool _hasPurchased;
    private ReviewDto? _myReview;

    private bool _cards = true;
    private IReadOnlyList<ReviewDto> _reviews = [];
    private int _pageNumber;
    private int PageSize => _cards ? 4 : 12;
    private readonly List<Button> _sorting = [];
    private int _order = 1;
    private readonly Panel _recent = new BufferedPanel { Dock = DockStyle.Right, BackColor = FrostyTheme.Panel };
    private readonly Label _readMore = new() { Text = "Nhấp đúp để đọc đầy đủ", TextAlign = ContentAlignment.MiddleRight };
    private Button _previous = null!, _next = null!;
    internal event Action<IReadOnlyList<ReviewDto>>? ReviewsChanged;
    internal event Action? LayoutChanged;
    internal int ContentHeight => Px(154) + (_cards ? 0 : _grid.ColumnHeadersHeight)
        + Math.Max(_cards && _reviews.Count > PageSize ? PageSize : 1, _grid.RowCount) * _grid.RowTemplate.Height;

    private sealed class ReviewGrid : DataGridView
    {
        public ReviewGrid() => DoubleBuffered = true;
    }

    private int Px(int value) => FrostyTheme.StorePixels(value, DeviceDpi);
    private FrostyTheme.StoreFonts Fonts => FrostyTheme.StoreText(DeviceDpi);
    private Label _lblAverage = null!;
    private DataGridView _grid = null!;
    private Button _btnAddEdit = null!;
    private Button _btnDelete = null!;
    private Button _btnHelpful = null!;
    private Button _btnFunny = null!;
    private Label _lblStatus = null!;

    public ReviewPanel()
    {
        InitializeComponents();
    }

    public async Task LoadAsync(IReviewService reviewService, int gameId)
    {
        _reviewService = reviewService;
        _gameId = gameId;
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (_reviewService is null) return;

        try
        {
            var reviews = await _reviewService.GetByGameAsync(_gameId);
            var avg = await _reviewService.GetAverageRatingAsync(_gameId);
            _myReview = await _reviewService.GetMyReviewForGameAsync(_gameId);

            if (IsDisposed) return;
            _reviews = reviews;
            ShowPage();
            ReviewsChanged?.Invoke(reviews);

            if (reviews.Count == 0)
                _lblAverage.Text = "Chưa có đánh giá";
            else
            {
                var positive = reviews.Count(r => r.IsRecommended ?? r.Rating >= 4);
                var pct = positive * 100 / reviews.Count;
                _lblAverage.Text = $"★ {avg:F1}/5 · {pct}% tích cực ({reviews.Count} đánh giá)";
            }

            UpdateButtons();

        }
        catch (AppException ex)
        {
            if (!IsDisposed) MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            Log.Error(ex, "ReviewPanel.RefreshAsync error");
            MessageBox.Show("Không thể tải đánh giá.", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ShowPage()
    {
        int pages = Math.Max(1, (_reviews.Count + PageSize - 1) / PageSize);
        _pageNumber = Math.Clamp(_pageNumber, 0, pages - 1);
        for (int i = 0; i < _sorting.Count; i++)
        {
            _sorting[i].BackColor = _order == i ? FrostyTheme.StoreWishlist : FrostyTheme.SearchToolbar;
            _sorting[i].ForeColor = _order == i ? FrostyTheme.Accent : FrostyTheme.Text;
        }
        var sorted = _order switch
        {
            1 => _reviews.OrderByDescending(review => review.HelpfulCount),
            2 => _reviews.OrderByDescending(review => review.FunnyCount),
            _ => _reviews.OrderByDescending(review => review.CreatedAt)
        };
        _grid.DataSource = sorted.ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip(_pageNumber * PageSize).Take(PageSize).ToList();
        BuildRecent();
        _previous.Enabled = _pageNumber > 0;
        _next.Enabled = _pageNumber + 1 < pages;
        _lblStatus.Text = $"{_reviews.Count:N0} đánh giá  ·  Trang {_pageNumber + 1}/{pages}";
        ApplyView();
    }

    private void UpdateButtons()
    {
        if (!_hasPurchased)
        {
            _btnAddEdit.Enabled = false;
            _btnAddEdit.Text = "Cần mua game";
            _btnDelete.Visible = false;
            return;
        }

        _btnAddEdit.Enabled = true;

        if (_myReview is null)
        {
            _btnAddEdit.Text = "Thêm đánh giá";
            _btnDelete.Visible = false;
        }
        else
        {
            _btnAddEdit.Text = "Sửa đánh giá";
            _btnDelete.Visible = true;
        }
    }

    public void SetPurchased(bool purchased)
    {
        _hasPurchased = purchased;
        UpdateButtons();
    }

    private async void BtnAddEdit_Click(object? sender, EventArgs e)
    {
        if (_reviewService is null) return;

        using var dialog = BuildReviewDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        // Chỉ 2 lựa chọn như web: Tích cực (5) hoặc Không tích cực (1).
        var rating = (dialog.Controls["rbPositive"] as RadioButton)?.Checked == true ? 5 : 1;
        var content = (string)dialog.Controls["txtContent"]!.Tag!;

        try
        {
            Result<ReviewDto> result;

            if (_myReview is null)
            {
                result = await _reviewService.CreateAsync(_gameId, rating, content);
            }
            else
            {
                result = await _reviewService.UpdateAsync(_myReview.Id, rating, content);
            }

            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không thể lưu đánh giá.",
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show("Lưu đánh giá thành công!", "Thành công",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshAsync();
        }
        catch (AppException ex)
        {
            MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async void BtnHelpful_Click(object? sender, EventArgs e) => await VoteSelectedAsync("helpful");

    private async void BtnFunny_Click(object? sender, EventArgs e) => await VoteSelectedAsync("funny");

    private async Task VoteSelectedAsync(string voteType)
    {
        if (_reviewService is null) return;

        var reviewId = GetSelectedReviewId();
        if (reviewId is null)
        {
            MessageBox.Show("Vui lòng chọn 1 đánh giá để bình chọn.", "Đánh giá",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            var result = await _reviewService.VoteAsync(reviewId.Value, voteType);
            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không bình chọn được.",
                    "Đánh giá", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await RefreshAsync();
        }
        catch (AppException ex)
        {
            MessageBox.Show(ex.Message, "Đánh giá", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "ReviewPanel.VoteAsync error");
            MessageBox.Show("Không thể bình chọn. Vui lòng thử lại.", "Lỗi",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private int? GetSelectedReviewId()
    {
        if (_grid.SelectedRows.Count == 0) return null;
        var cell = _grid.SelectedRows[0].Cells["colId"].Value;
        return cell is int id ? id : null;
    }

    private async void BtnDelete_Click(object? sender, EventArgs e)
    {
        if (_reviewService is null || _myReview is null) return;

        var confirm = MessageBox.Show(
            "Bạn có chắc muốn xóa đánh giá này?",
            "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        try
        {
            var result = await _reviewService.SoftDeleteAsync(_myReview.Id);
            if (!result.IsSuccess)
            {
                MessageBox.Show(result.ErrorMessage ?? "Không thể xóa.",
                    "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            MessageBox.Show("Đã xóa đánh giá.", "Thành công",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshAsync();
        }
        catch (AppException ex)
        {
            MessageBox.Show(ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
