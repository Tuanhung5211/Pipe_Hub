using Pipe_Hub.BLL.DTOs;

namespace Pipe_Hub.UI.Helpers;

// Giữ các mốc lọc theo ngày địa phương. Dữ liệu truy vấn dùng UTC.
internal sealed class RevenueFilters
{
    private readonly ErrorProvider _errors;
    private readonly DateTimePicker _from, _to;
    private readonly NumericUpDown? _min, _max;

    public RevenueFilters(Form owner, DateTimePicker from, DateTimePicker to, Action invalidate,
        NumericUpDown? min = null, NumericUpDown? max = null)
    {
        (_from, _to, _min, _max) = (from, to, min, max);
        _errors = new ErrorProvider(owner) { BlinkStyle = ErrorBlinkStyle.NeverBlink };
        owner.Disposed += (_, _) => _errors.Dispose();
        void Changed(object? sender, EventArgs e)
        {
            invalidate();
            Read();
        }
        from.ValueChanged += Changed;
        to.ValueChanged += Changed;
        if (min != null) min.ValueChanged += Changed;
        if (max != null) max.ValueChanged += Changed;
    }

    internal RevenueFilterDto? Read()
    {
        bool dates = _from.Value.Date <= _to.Value.Date;
        var min = _min?.Value ?? 0;
        var max = _max?.Value ?? 0;
        bool amounts = max == 0 || min <= max;
        _errors.SetError(_to, dates ? "" : "Ngày kết thúc phải từ ngày bắt đầu trở đi.");
        if (_max != null)
            _errors.SetError(_max, amounts ? "" : "Giá tối đa phải từ giá tối thiểu trở lên. Nhập 0 để bỏ giới hạn.");
        if (!dates || !amounts) return null;
        return new RevenueFilterDto
        {
            FromDate = _from.Value.Date.ToUniversalTime(),
            ToDate = _to.Value.Date.AddDays(1).AddTicks(-1).ToUniversalTime(),
            MinAmount = min > 0 ? min : null,
            MaxAmount = max > 0 ? max : null
        };
    }
}
