using System.Runtime.InteropServices;
using Pipe_Hub.UI.Helpers;

namespace Pipe_Hub.UI.Controls;

/// <summary>
/// Vùng cuộn dọc — PHƯƠNG ÁN B (T3e): dùng cơ chế cuộn gốc của WinForms (AutoScroll)
/// kèm SetWindowTheme "DarkMode_Explorer" để thanh cuộn hệ thống chuyển tối.
/// Lý do: thumb tự vẽ bằng control con rồi bằng OnPaint của panel đều không hiện trên
/// ảnh chụp ngầm sau 3 lần sửa ở T3d/T3e (UIA thấy bounds đúng, cuộn/kéo đúng số,
/// nhưng pixel thumb không xuất hiện) — xem docs/STEAM_UI_GUIDE.md mục T3c.
/// Tên lớp và API (<see cref="Content"/>) giữ nguyên để các trang không phải sửa khi đổi lại.
/// </summary>
public sealed class DarkScrollPanel : Panel
{
    public DarkScrollPanel()
    {
        AutoScroll = true;
        BackColor = FrostyTheme.Page;
    }

    /// <summary>Nội dung cuộn: chính panel này (thêm control con trực tiếp vào đây).</summary>
    public Panel Content => this;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyDarkScrollTheme(this);
    }

    /// <summary>
    /// Áp theme tối của Windows (uxtheme) cho thanh cuộn hệ thống của một control/panel
    /// AutoScroll bất kỳ (T8d): dùng chung cho các panel cuộn gốc còn lại trong player UI
    /// thay vì nhân bản lời gọi SetWindowTheme. Áp ngay nếu đã có handle, ngược lại chờ HandleCreated.
    /// </summary>
    public static void ApplyDarkScrollTheme(Control control)
    {
        if (control.IsHandleCreated)
        {
            // Áp theme tối của Windows cho thanh cuộn hệ thống (uxtheme).
            SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
            return;
        }
        control.HandleCreated += (_, _) =>
        {
            if (!control.IsDisposed)
                SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
        };
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SetWindowTheme(IntPtr hWnd, string? pszSubAppName, string? pszSubIdList);
}
