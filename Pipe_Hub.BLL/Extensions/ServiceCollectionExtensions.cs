using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pipe_Hub.BLL.Interfaces;
using Pipe_Hub.BLL.Security;
using Pipe_Hub.BLL.Services;
using Pipe_Hub.DAL.Data;

namespace Pipe_Hub.BLL.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPipeHubServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("PipeHub")
            ?? throw new InvalidOperationException(
                "Connection string 'PipeHub' not found in appsettings.json.");

        // DbContextFactory — không giữ 1 context suốt app (WinForms pattern)
        services.AddDbContextFactory<PipeHubDbContext>(options =>
            options.UseSqlServer(connectionString));

        // ===== State classes (Singleton) =====
        services.AddSingleton<CurrentUserContext>();
        services.AddSingleton<ISystemConfigService, SystemConfigService>();

        // ===== Services (Transient — không state) =====
        services.AddTransient<IAuthService, AuthService>();
        services.AddTransient<ILogService, LogService>();

        // ===== Services nhóm Game/Commerce (Transient) =====
        services.AddTransient<IGameService, GameService>();
        services.AddTransient<IWalletService, WalletService>();
        services.AddTransient<IOrderService, OrderService>();
        services.AddTransient<IKeyService, KeyService>();
        services.AddTransient<IReviewService, ReviewService>();
        services.AddTransient<IWishlistService, WishlistService>();
        services.AddTransient<ILibraryService, LibraryService>();
        services.AddTransient<IUserService, UserService>();
        if (configuration["PipeHub:DemoPayments"] == "true")
            services.AddSingleton(DemoPayments.ForLocalDatabase(connectionString));
        services.AddTransient<ICartService, CartService>();
        services.AddTransient<ISearchService, SearchService>();
        services.AddTransient<IMarketService, MarketService>();
        services.AddTransient<IInGameItemService, InGameItemService>();

        // ===== Services nhóm Admin (Transient) =====
        services.AddTransient<IUserManagementService, UserManagementService>();
        services.AddTransient<ICategoryService, CategoryService>();
        services.AddTransient<ISupportService, SupportService>();
        services.AddTransient<INotificationService, NotificationService>();

        // ===== Services nhóm Publisher (Transient) =====
        services.AddTransient<IBuildService, BuildService>();
        services.AddTransient<IGamePackageService, GamePackageService>();
        services.AddTransient<ICsvKeyImporter, CsvKeyImporter>();
        services.AddTransient<ICsvKeyExporter, CsvKeyExporter>();
        services.AddTransient<IAchievementService, AchievementService>();

        // ===== Services nhóm Reporting (Transient) =====
        services.AddTransient<IReportService, ReportService>();

        // ===== Frosty AI (Gemini typed HttpClient + Local fallback) =====
        // FrostyAiService implements cả IAiService lẫn IChatService để ChatForm cũ không bị vỡ.
        services.AddHttpClient<FrostyAiService>(client =>
            client.Timeout = TimeSpan.FromSeconds(15));
        services.AddTransient<IAiService>(sp => sp.GetRequiredService<FrostyAiService>());
        services.AddTransient<IChatService>(sp => sp.GetRequiredService<FrostyAiService>());

        services.AddTransient<Pipe_Hub.BLL.Reports.ExcelReportBuilder>();
        services.AddTransient<Pipe_Hub.BLL.Reports.PdfReportBuilder>();

        // ===== Payment Gateway (VNPay Sandbox — Chương 9) =====
        services.AddTransient<IPaymentGateway, Pipe_Hub.BLL.Payments.VnPaySandboxClient>();
        services.AddTransient<IPaymentService, PaymentService>();

        // ===== Email Service (MailKit — Chương 9) =====
        services.AddTransient<IEmailService, EmailService>();

        // ===== ADO.NET thuần (đối chiếu EF Core — Chương 7) =====
        services.AddTransient<Pipe_Hub.DAL.AdoNet.IRevenueAdoRepository>(
            _ => new Pipe_Hub.DAL.AdoNet.RevenueAdoRepository(connectionString));

        return services;
    }
}
