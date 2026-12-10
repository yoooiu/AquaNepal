using System.Net;
using System.Threading.RateLimiting;
using AquaNepal.Web.Data;
using AquaNepal.Web.Infrastructure;
using AquaNepal.Web.Models;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// MVC / Razor views
// ---------------------------------------------------------------------------
builder.Services.AddControllersWithViews();

// Session backs the shopping cart so its contents survive page navigation.
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "AquaNepal.Cart";
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// ---------------------------------------------------------------------------
// Database (SQL Server) + Entity Framework Core
// ---------------------------------------------------------------------------
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' is missing from configuration.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// ---------------------------------------------------------------------------
// ASP.NET Core Identity (users, roles, password hashing)
// ---------------------------------------------------------------------------
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.Name = "AquaNepal.Auth";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// ---------------------------------------------------------------------------
// Application services (business logic lives here, not in controllers)
// ---------------------------------------------------------------------------
builder.Services.AddScoped<IPublicContentService, PublicContentService>();
builder.Services.AddScoped<IStaffService, StaffService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IServiceCatalogueService, ServiceCatalogueService>();
builder.Services.AddScoped<IMaintenancePlanService, MaintenancePlanService>();
builder.Services.AddScoped<IAppointmentService, AppointmentService>();
builder.Services.AddScoped<IFeedbackService, FeedbackService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IProductImageStorage, ProductImageStorage>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IContentService, ContentService>();
builder.Services.AddScoped<IQuoteService, QuoteService>();
builder.Services.AddScoped<IStockAlertService, StockAlertService>();
builder.Services.AddScoped<IInventoryCsvService, InventoryCsvService>();
builder.Services.AddScoped<IEmailSender, EmailSender>();
builder.Services.AddSingleton<IEmailQueue, EmailQueue>();
builder.Services.AddHostedService<QueuedEmailService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IDailyDigestService, DailyDigestService>();
builder.Services.AddHostedService<DigestBackgroundService>();
builder.Services.AddHttpClient(EmailSender.HttpClientName, client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddHttpContextAccessor();
builder.Services.Configure<SiteInfo>(builder.Configuration.GetSection(SiteInfo.SectionName));
builder.Services.Configure<OrderSettings>(builder.Configuration.GetSection(OrderSettings.SectionName));
// Fails at startup, loudly, when email is switched on but half configured,
// instead of silently dropping every confirmation.
builder.Services.AddOptions<EmailSettings>()
    .Bind(builder.Configuration.GetSection(EmailSettings.SectionName))
    .Validate(
        EmailSettingsAreComplete,
        "Email is enabled but incomplete: set FromAddress and either Host (smtp) or ApiKey (resend/brevo).")
    .ValidateOnStart();
builder.Services.Configure<AnalyticsSettings>(builder.Configuration.GetSection(AnalyticsSettings.SectionName));
builder.Services.Configure<AntiSpamSettings>(builder.Configuration.GetSection(AntiSpamSettings.SectionName));
builder.Services.Configure<DigestSettings>(builder.Configuration.GetSection(DigestSettings.SectionName));

// The timing guard on public forms, and the token it writes into every form.
builder.Services.AddScoped<IFormGuard, FormGuard>();

// Health probes. "Live" proves the process is up; "ready" proves the database
// answers, which is the one thing an order form cannot do without.
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: new[] { "ready" });

// Public forms are throttled per address so a bot cannot hammer login or the
// order/booking endpoints. All public write forms (order, checkout, booking,
// quote, feedback, review, stock alert) share the "public-forms" policy.
var siteInfo = new SiteInfo();
builder.Configuration.GetSection(SiteInfo.SectionName).Bind(siteInfo);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // A plain 429 leaves a visitor staring at a blank page, so explain the wait
    // and send Retry-After, which browsers, proxies and crawlers all honour.
    options.OnRejected = async (context, token) =>
    {
        var retryAfter = TimeSpan.FromSeconds(30);

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var suggested))
        {
            retryAfter = suggested;
        }

        await RateLimitedPage.WriteAsync(context.HttpContext, siteInfo, retryAfter, token);
    };

    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30,
            Window = TimeSpan.FromMinutes(1)
        }));

    // Ten submissions a minute from one address is far more than any real
    // visitor needs, yet it keeps a script to a trickle rather than letting it
    // fill the order, booking and quote queues.
    options.AddPolicy("public-forms", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1)
        }));
});

// Behind a reverse proxy the caller's address arrives in X-Forwarded-For and
// the scheme in X-Forwarded-Proto. Only proxies listed in Proxy:KnownProxies
// are trusted; leaving the list empty keeps the default (loopback only), so a
// visitor cannot spoof an address and escape the per-IP rate limit.
var knownProxies = builder.Configuration.GetSection("Proxy:KnownProxies").Get<string[]>()
    ?? Array.Empty<string>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;

    if (knownProxies.Length > 0)
    {
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();

        foreach (var proxy in knownProxies)
        {
            if (IPAddress.TryParse(proxy, out var address))
            {
                options.KnownProxies.Add(address);
            }
        }
    }
});

var app = builder.Build();

// ---------------------------------------------------------------------------
// HTTP request pipeline
// ---------------------------------------------------------------------------
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

// A small set of headers every response can carry. No CSP is added here because
// the site still relies on inline styles and Bootstrap modal markup.
app.Use(async (context, next) =>
{
    context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    context.Response.Headers.TryAdd("X-Frame-Options", "SAMEORIGIN");
    context.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
    context.Response.Headers.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
    await next();
});

// The request id and the 500 log both come from here, below the exception
// handler so the original exception is still logged with its stack trace.
app.UseMiddleware<RequestTraceMiddleware>();

app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// Anonymous, unauthenticated probes for a load balancer or uptime monitor.
// "live" never touches the database; "ready" does.
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
}).AllowAnonymous();

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
}).AllowAnonymous();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// ---------------------------------------------------------------------------
// Apply migrations (development) and seed roles + the first administrator
// ---------------------------------------------------------------------------
await DatabaseInitializer.InitialiseAsync(app.Services, app.Environment, app.Configuration, app.Logger);

app.Run();

static bool EmailSettingsAreComplete(EmailSettings settings)
{
    if (!settings.Enabled)
    {
        return true;
    }

    if (string.IsNullOrWhiteSpace(settings.FromAddress))
    {
        return false;
    }

    return (settings.Provider ?? "smtp").Trim().ToLowerInvariant() switch
    {
        "resend" or "brevo" => !string.IsNullOrWhiteSpace(settings.ApiKey),
        _ => !string.IsNullOrWhiteSpace(settings.Host)
    };
}

/// <summary>Exposed so the integration tests can host the real application.</summary>
public partial class Program
{
}
