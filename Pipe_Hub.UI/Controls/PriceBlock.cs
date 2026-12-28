using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Khối giá dùng chung (T3c) kiểu khung mua Steam: giá gốc gạch ngang ở trên bên phải,
/// hàng dưới gồm chip giảm giá (#4c6b22 nền, #beee11 chữ — STEAM_REF đo DOM) + giá mới.
/// Dùng cho thẻ, hàng danh sách, hero và trang chi tiết (T4/T5) — lượt này chỉ gắn ở form demo.
/// </summary>
public sealed class PriceBlock : UserControl
{
    private readonly Label _lblOriginal;
    private readonly Label _lblDiscount;
    private readonly Label _lblPrice;
    private readonly FlowLayoutPanel _row;

    public PriceBlock()
    {
        // T13 mục 2/3: một dòng duy nhất "-X% | giá gốc gạch | giá sale", nền trong suốt
        // để không lộ ô tối thừa trên panel hero/khung mua (chip #4c6b22 nền, #a4d007 chữ).
        Size = new Size(210, 30);
        BackColor = Color.Transparent;
        Tag = "frosty-transparent";

        var row = new FlowLayoutPanel
        {
            Location = new Point(0, 2),
            Size = new Size(210, 26),
            BackColor = Color.Transparent,
            Tag = "frosty-transparent",
            Padding = new Padding(0, 3, 0, 0),
            WrapContents = false
        };

        _lblDiscount = new Label
        {
            AutoSize = true,
            Margin = new Padding(0, 1, 6, 0),
            Padding = new Padding(4, 1, 4, 1),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            BackColor = FrostyTheme.DiscountBg,
            ForeColor = FrostyTheme.DiscountText,
            Tag = "frosty-chip",
            Text = "-0%"
        };
        _lblOriginal = new Label
        {
            AutoSize = true,
            Margin = new Padding(0, 4, 6, 0),
            Font = new Font("Segoe UI", 9F, FontStyle.Strikeout),
            ForeColor = FrostyTheme.TextMuted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _lblPrice = new Label
        {
            AutoSize = true,
            Margin = new Padding(0, 1, 0, 0),
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Text = "—"
        };
        _row = row;
        row.Controls.AddRange(new Control[] { _lblDiscount, _lblOriginal, _lblPrice });

        Controls.Add(row);
    }

    // Trang chi tiết đặt mã giảm giá bên trái, hai giá xếp chồng trong thanh thanh toán.
    internal void LayoutCheckout(int height)
    {
        var fonts = FrostyTheme.StoreText(DeviceDpi);
        if (_row.Parent == this)
        {
            Controls.AddRange([_lblDiscount, _lblOriginal, _lblPrice]);
            _row.Visible = false;
            BackColor = FrostyTheme.StorePrice;
            foreach (var label in new[] { _lblDiscount, _lblOriginal, _lblPrice })
                label.AutoSize = false;
        }
        _lblOriginal.Font = fonts.OldPrice;
        _lblDiscount.Font = fonts.Price;
        _lblPrice.Font = fonts.Nav;
        _lblPrice.ForeColor = FrostyTheme.StoreWhite;
        _lblOriginal.TextAlign = _lblPrice.TextAlign = ContentAlignment.MiddleRight;
        _lblDiscount.TextAlign = ContentAlignment.MiddleCenter;
        int discountW = _onSale ? TextRenderer.MeasureText(_lblDiscount.Text, fonts.Price).Width + 12 : 0;
        int priceW = Math.Max(TextRenderer.MeasureText(_lblPrice.Text, fonts.Nav).Width,
            _onSale ? TextRenderer.MeasureText(_lblOriginal.Text, fonts.OldPrice).Width : 0) + 6;
        int oldH = _onSale ? fonts.OldPrice.Height : 0;
        SetBounds(2, 2, discountW + priceW + 6, height);
        _lblDiscount.SetBounds(0, 0, discountW, height);
        _lblOriginal.SetBounds(discountW, 0, priceW, oldH);
        _lblPrice.SetBounds(discountW, oldH, priceW, height - oldH);
    }

    private bool _onSale;

    /// <summary>Bề rộng nội dung thật sau khi đặt giá (đo bằng TextRenderer) — T10 Bước 2.</summary>
    public int ContentWidth
    {
        get
        {
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            var priceW = TextRenderer.MeasureText(_lblPrice.Text, _lblPrice.Font, new Size(int.MaxValue, 0), flags).Width;
            var originalW = _lblOriginal.Visible
                ? TextRenderer.MeasureText(_lblOriginal.Text, _lblOriginal.Font, new Size(int.MaxValue, 0), flags).Width + 6
                : 0;
            var discountW = _lblDiscount.Visible
                ? TextRenderer.MeasureText(_lblDiscount.Text, _lblDiscount.Font, new Size(int.MaxValue, 0), flags).Width + _lblDiscount.Padding.Horizontal + 6
                : 0;
            // T13: một dòng duy nhất nên bề rộng nội dung là tổng ba phần;
            // cộng dư 16px cho đệm AutoSize/margin để chữ "đ" cuối không bị cắt ở mép khung mua.
            return priceW + discountW + originalW + 24;
        }
    }

    /// <summary>Đặt giá gốc/giá bán; salePrice nhỏ hơn price và price > 0 mới coi là giảm giá.</summary>
    public void SetPrice(decimal price, decimal? salePrice)
    {
        var onSale = price > 0 && salePrice.HasValue && salePrice.Value < price;
        var effective = onSale ? salePrice!.Value : price;

        _onSale = onSale && effective > 0;
        if (effective <= 0)
        {
            _lblDiscount.Visible = false;
            _lblOriginal.Visible = false;
            _lblPrice.Text = "Miễn phí";
            _lblPrice.ForeColor = FrostyTheme.Text;
            ApplyContentWidth();
            return;
        }

        if (onSale)
        {
            _lblDiscount.Visible = true;
            _lblDiscount.Text = $"-{(int)Math.Round((1 - (double)salePrice!.Value / (double)price) * 100)}%";
            _lblOriginal.Visible = true;
            _lblOriginal.Text = $"{price:N0}đ";
            _lblPrice.Text = $"{effective:N0}đ";
            _lblPrice.ForeColor = FrostyTheme.Lime;
        }
        else
        {
            _lblDiscount.Visible = false;
            _lblOriginal.Visible = false;
            _lblPrice.Text = $"{effective:N0}đ";
            _lblPrice.ForeColor = Color.White;
        }
        ApplyContentWidth();
    }

    /// <summary>Đặt bề rộng khối đúng nội dung một dòng — form cha neo phải sẽ không tràn/trừ hụt (T13 mục 2).</summary>
    private void ApplyContentWidth()
    {
        Width = Math.Clamp(ContentWidth, 90, 280);
        _row.Width = Width;
    }
}
