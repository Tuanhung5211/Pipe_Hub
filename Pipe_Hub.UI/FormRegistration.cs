using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.UI.Controls;
using Pipe_Hub.UI.Forms.Admin;
using Pipe_Hub.UI.Forms.Auth;
using Pipe_Hub.UI.Forms.Main;
using Pipe_Hub.UI.Forms.Player;
using Pipe_Hub.UI.Forms.Publisher;
using Pipe_Hub.UI.Forms.Shared;

namespace Pipe_Hub.UI;

internal static class FormRegistration
{
    internal static void AddPipeHubForms(this IServiceCollection services)
    {
        // Đăng nhập và tài khoản
        services.AddTransient<ChangePasswordForm>();
        services.AddTransient<LoginForm>();
        services.AddTransient<RegisterForm>();

        // Cửa sổ chính
        services.AddTransient<MainForm>();

        // Người chơi
        services.AddTransient<CartForm>();
        services.AddTransient<LibraryForm>();
        services.AddTransient<MarketForm>();
        services.AddTransient<MyNotificationsForm>();
        services.AddTransient<OrderHistoryForm>();
        services.AddTransient<PlayerAchievementForm>();
        services.AddTransient<ProfileForm>();
        services.AddTransient<SearchForm>();
        services.AddTransient<StoreForm>();
        services.AddTransient<StorefrontForm>();
        services.AddTransient<WalletForm>();
        services.AddTransient<WishlistForm>();

        // Quản trị
        services.AddTransient<ApprovalForm>();
        services.AddTransient<CategoryForm>();
        services.AddTransient<LogViewerForm>();
        services.AddTransient<NotificationForm>();
        services.AddTransient<PackageApprovalForm>();
        services.AddTransient<SystemConfigForm>();
        services.AddTransient<TopUpApprovalForm>();
        services.AddTransient<UserEditForm>();
        services.AddTransient<UserManagementForm>();

        // Nhà phát hành
        services.AddTransient<AchievementForm>();
        services.AddTransient<BuildForm>();
        services.AddTransient<GameManagementForm>();
        services.AddTransient<KeyGeneratorForm>();
        services.AddTransient<MarketingPaymentForm>();
        services.AddTransient<PricingForm>();
        services.AddTransient<StorePageForm>();

        // Trang dùng chung
        services.AddTransient<AiSpecsForm>();
        services.AddTransient<ChatForm>();
        services.AddTransient<ControlsDemoForm>();
        services.AddTransient<ReportForm>();
        services.AddTransient<SupportForm>();

        // Điều khiển dùng chung
        services.AddTransient<ReviewPanel>();
    }
}
