using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<HisSettings>(builder.Configuration.GetSection("His"));
builder.Services.AddDbContext<HisDbContext>(o => o.UseNpgsql(builder.Configuration.GetConnectionString("HisConnection")));
builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<ChargeService>();
builder.Services.AddScoped<ReceptionService>();
builder.Services.AddScoped<PharmacyService>();
builder.Services.AddScoped<ClinicalService>();
builder.Services.AddScoped<ParaclinicalService>();
builder.Services.AddScoped<InpatientService>();
builder.Services.AddScoped<BillingService>();
builder.Services.AddScoped<BhytXmlService>();
builder.Services.AddScoped<RecordService>();
builder.Services.AddScoped<AppointmentService>();
builder.Services.AddScoped<CheckoutService>();
builder.Services.AddScoped<SurgeryService>();
builder.Services.AddScoped<SupplyService>();
builder.Services.AddScoped<HIS.Web.Controllers.ApiKeyFilter>();
builder.Services.AddScoped<ClinicalAlertService>();
builder.Services.AddScoped<PortalService>();
builder.Services.AddSingleton<PatientTokens>();
builder.Services.AddScoped<CatalogImportService>();
builder.Services.AddScoped<ClinicalFormService>();
builder.Services.AddScoped<MarService>();
builder.Services.AddScoped<CashShiftService>();
builder.Services.AddScoped<RequisitionService>();
builder.Services.AddScoped<PatientMergeService>();
builder.Services.Configure<SigningSettings>(builder.Configuration.GetSection("Signing"));
builder.Services.AddScoped<SigningService>();
builder.Services.AddHostedService<PriceScheduleWorker>();
builder.Services.Configure<AlertSettings>(builder.Configuration.GetSection("Alerts"));
builder.Services.AddSingleton<MessageSender>();
builder.Services.AddScoped<VaccinationService>();
builder.Services.AddScoped<BloodService>();
builder.Services.AddScoped<AntibioticService>();
builder.Services.AddScoped<EquipmentService>();
builder.Services.AddScoped<AlertService>();
builder.Services.AddScoped<PreferenceService>();
builder.Services.AddHostedService<AlertWorker>();
builder.Services.Configure<AnalyzerSettings>(builder.Configuration.GetSection("Analyzers"));
builder.Services.AddScoped<AnalyzerService>();
builder.Services.AddScoped<ReminderService>();
builder.Services.AddHostedService<AnalyzerListener>();
builder.Services.AddHostedService<WorklistWorker>();
builder.Services.AddHostedService<ReminderWorker>();
builder.Services.Configure<AiSettings>(builder.Configuration.GetSection("Ai"));
builder.Services.AddScoped<AiSummaryService>();
builder.Services.AddScoped<HIS.Web.Controllers.FhirKeyFilter>();
builder.Services.AddScoped<HIS.Web.Controllers.PortalEnabledFilter>();
builder.Services.AddScoped<TransactionFilter>();
builder.Services.AddScoped<BusinessExceptionFilter>();
builder.Services.Configure<SecuritySettings>(builder.Configuration.GetSection("Security"));
var security = builder.Configuration.GetSection("Security").Get<SecuritySettings>() ?? new SecuritySettings();
builder.Services.AddSingleton<SecretProtector>();
builder.Services.AddScoped<StaffLoginService>();
builder.Services.AddScoped<EncounterAccessService>();
builder.Services.AddScoped<EncounterAccessFilter>();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

// Không mã hóa ký tự tiếng Việt thành &#x...; trong HTML
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(o =>
    o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));

builder.Services.AddControllersWithViews(o =>
{
    o.Filters.AddService<BusinessExceptionFilter>();
    o.Filters.AddService<TransactionFilter>();
    o.Filters.AddService<EncounterAccessFilter>();
    o.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
});

// Nhãn trường, thông báo kiểm tra dữ liệu và danh sách enum dùng chung từ điển giao diện
builder.Services.AddSingleton<Microsoft.Extensions.Localization.IStringLocalizerFactory, LangStringLocalizerFactory>();
builder.Services.AddMvc().AddDataAnnotationsLocalization();

// Khóa mã hóa cookie lưu bền (trong container: volume /app/keys) để đăng nhập không mất khi khởi động lại
var keysDir = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(keysDir))
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysDir)).SetApplicationName("HIS");

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/AccessDenied";
        // Cookie phiên (mất khi đóng trình duyệt), gia hạn khi còn thao tác
        o.ExpireTimeSpan = TimeSpan.FromMinutes(Math.Max(1, security.IdleTimeoutMinutes));
        o.SlidingExpiration = true;
        o.Cookie.Name = "HIS.Auth";
        o.Cookie.HttpOnly = true;
        o.Events.OnValidatePrincipal = StaffCookie.ValidateAsync;
    })
    // Cổng người bệnh dùng cookie riêng, tách hẳn khỏi đăng nhập nội bộ
    .AddCookie(HIS.Web.Controllers.PortalAuth.Scheme, o =>
    {
        o.LoginPath = "/Portal/Login";
        o.AccessDeniedPath = "/Portal/Login";
        o.ExpireTimeSpan = TimeSpan.FromMinutes(20);
        o.SlidingExpiration = true;
        o.Cookie.Name = "HIS.Portal";
        o.Cookie.HttpOnly = true;
    });
// Ứng dụng di động của người bệnh gửi token thay cho cookie (API /api/patient)
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, PatientTokenHandler>(PatientTokenHandler.Scheme_, null);
// Giới hạn dò mật khẩu cổng người bệnh theo địa chỉ IP (ngoài khóa theo tài khoản)
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(HIS.Web.Controllers.AccountController.LoginRateLimit, ctx => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy(HIS.Web.Controllers.PublicPages.RateLimit, ctx => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy(HIS.Web.Controllers.PortalAuth.RateLimit, ctx => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddAuthorization(o =>
{
    // Mặc định mọi trang đều phải đăng nhập
    o.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

var app = builder.Build();

// Văn hóa vi-VN, riêng dấu thập phân "." để khớp với input type=number của trình duyệt
var vi = (CultureInfo)CultureInfo.GetCultureInfo("vi-VN").Clone();
vi.NumberFormat.NumberDecimalSeparator = ".";
vi.NumberFormat.NumberGroupSeparator = ",";
vi.NumberFormat.CurrencyDecimalSeparator = ".";
vi.NumberFormat.CurrencyGroupSeparator = ",";
CultureInfo.DefaultThreadCurrentCulture = vi;
CultureInfo.DefaultThreadCurrentUICulture = vi;
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(vi),
    SupportedCultures = new[] { vi },
    SupportedUICultures = new[] { vi, CultureInfo.GetCultureInfo("en") },
    // Chỉ đổi ngôn ngữ giao diện theo nút cờ; định dạng số và ngày luôn theo vi-VN
    RequestCultureProviders = new List<IRequestCultureProvider>
    {
        new CustomRequestCultureProvider(ctx => Task.FromResult<ProviderCultureResult?>(
            new ProviderCultureResult("vi-VN", ctx.Request.Cookies[Lang.CookieName] == "en"
                // Ứng dụng di động không dùng cookie: chọn ngôn ngữ bằng Accept-Language
                || (ctx.Request.Path.StartsWithSegments("/api/patient") && ctx.Request.Headers.AcceptLanguage.ToString().StartsWith("en")) ? "en" : "vi-VN")))
    }
});

// Sau reverse proxy HTTPS: lấy địa chỉ người dùng và giao thức thật từ tiêu đề do proxy gửi
if (security.TrustForwardedHeaders)
{
    var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
    forwarded.KnownIPNetworks.Clear(); forwarded.KnownProxies.Clear();
    app.UseForwardedHeaders(forwarded);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
// Còn phải đổi mật khẩu thì chỉ được đổi mật khẩu hoặc đăng xuất
app.Use(async (context, next) =>
{
    if (context.User.HasClaim(c => c.Type == SecurityClaims.MustChangePassword)
        && !context.Request.Path.StartsWithSegments("/Account/ChangePassword") && !context.Request.Path.StartsWithSegments("/Account/Logout") && !context.Request.Path.StartsWithSegments("/Language"))
    {
        context.Response.Redirect("/Account/ChangePassword");
        return;
    }
    await next();
});

// Vai trò bắt buộc xác thực 2 lớp mà chưa bật thì chỉ được vào trang bật
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    if (context.User.HasClaim(c => c.Type == SecurityClaims.MustSetUpTwoFactor) && !context.User.HasClaim(c => c.Type == SecurityClaims.MustChangePassword)
        && !path.StartsWithSegments("/Account/TwoFactor") && !path.StartsWithSegments("/Account/ChangePassword")
        && !path.StartsWithSegments("/Account/Logout") && !path.StartsWithSegments("/Language"))
    {
        context.Response.Redirect("/Account/TwoFactor");
        return;
    }
    await next();
});

// Cho Docker / công cụ giám sát: chỉ trả "Healthy" hoặc "Unhealthy"
app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

// Khởi tạo CSDL (chờ PostgreSQL sẵn sàng khi chạy cùng docker compose)
await DbSeeder.InitializeAsync(app.Services, app.Configuration, app.Logger);

await SecretMigration.ProtectPlainSecretsAsync(app.Services);

// Lệnh nạp dữ liệu mẫu cho mọi nghiệp vụ, chạy xong thì thoát
if (args.Contains("seed-demo"))
{
    Environment.ExitCode = await DemoData.RunAsync(app.Services, app.Logger) ? 0 : 1;
    return;
}

app.Run();

// Cho kiểm thử dựng cả ứng dụng (WebApplicationFactory)
public partial class Program;
