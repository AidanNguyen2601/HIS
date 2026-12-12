using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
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
builder.Services.AddScoped<SurgeryService>();
builder.Services.AddScoped<SupplyService>();
builder.Services.AddScoped<HIS.Web.Controllers.ApiKeyFilter>();
builder.Services.AddScoped<TransactionFilter>();
builder.Services.AddScoped<BusinessExceptionFilter>();

// Không mã hóa ký tự tiếng Việt thành &#x...; trong HTML
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(o =>
    o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));

builder.Services.AddControllersWithViews(o =>
{
    o.Filters.AddService<BusinessExceptionFilter>();
    o.Filters.AddService<TransactionFilter>();
    o.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
});

// Khóa mã hóa cookie lưu bền (trong container: volume /app/keys) để đăng nhập không mất khi khởi động lại
var keysDir = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(keysDir))
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysDir)).SetApplicationName("HIS");

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/AccessDenied";
        o.ExpireTimeSpan = TimeSpan.FromHours(10);
        o.SlidingExpiration = true;
        o.Cookie.Name = "HIS.Auth";
        o.Cookie.HttpOnly = true;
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
    SupportedUICultures = new[] { vi },
    RequestCultureProviders = new List<IRequestCultureProvider>()
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

// Khởi tạo CSDL (chờ PostgreSQL sẵn sàng khi chạy cùng docker compose)
await DbSeeder.InitializeAsync(app.Services, app.Configuration, app.Logger);

app.Run();
