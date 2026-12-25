using Pipe_Hub.BLL.Common;
using Serilog;

namespace Pipe_Hub.UI.Helpers;

/// <summary>
/// Bọc gọi service async: AppException → MessageBox nghiệp vụ;
/// lỗi lạ → ghi log + thông báo chung (không lộ chi tiết kỹ thuật).
/// </summary>
public static class UiExtensions
{
    public static async Task RunSafeAsync(this Control owner, Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (AppException ex)
        {
            // Form có thể đã bị dispose khi người dùng chuyển trang trong lúc đang tải:
            // hiện MessageBox gắn với owner đã dispose sẽ ném ObjectDisposedException
            // và lọt lên handler toàn cục — khi đó chỉ ghi log, không hiện dialog.
            if (CanShowDialog(owner))
            {
                MessageBox.Show(owner, ex.Message, "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                Log.Warning(ex, "Lỗi nghiệp vụ nhưng form đã đóng, bỏ qua dialog trong {Owner}", owner.GetType().Name);
            }
        }
        catch (OperationCanceledException)
        {
            // Người dùng hủy thao tác — bỏ qua
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Lỗi không lường trước trong {Owner}", owner.GetType().Name);
            if (CanShowDialog(owner))
            {
                MessageBox.Show(owner,
                    "Đã xảy ra lỗi. Vui lòng thử lại hoặc kiểm tra file log.",
                    "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private static bool CanShowDialog(Control? owner) =>
        owner is not null && !owner.IsDisposed && !owner.Disposing && owner.IsHandleCreated;
}
