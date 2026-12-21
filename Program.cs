using Microsoft.EntityFrameworkCore;
using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Threading.RateLimiting;

// Local role commands change an existing account and then exit.
var roleCommand = AccountRoleCommand.Parse(args);
var builder = WebApplication.CreateBuilder(roleCommand?.AppArgs ?? args);
if (roleCommand is not null) builder.Logging.ClearProviders();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<DeskAuditFilter>();
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add(new ResponseCacheAttribute { NoStore = true, Location = ResponseCacheLocation.None });
});

builder.Services.AddDbContext<AuthenticationDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("AuthenticationConnection")
        ?? throw new InvalidOperationException("Set ConnectionStrings:AuthenticationConnection.")));
builder.Services.AddScoped<AccountAccess>();
builder.Services.AddScoped<Circulation>();
builder.Services.AddScoped<Discovery>();
builder.Services.AddHostedService<ReminderWorker>();
builder.Services.AddSingleton<CoverImageStore>();
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 10;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireDigit = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.SignIn.RequireConfirmedAccount = false;
})
    .AddEntityFrameworkStores<AuthenticationDbContext>()
    .AddDefaultTokenProviders();

var secureCookie = builder.Environment.IsDevelopment()
    ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "LibraryDesk.Identity";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = secureCookie;
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    // Reject revoked sessions immediately without reissuing every valid cookie.
    options.Events.OnValidatePrincipal = async context =>
    {
        var manager = context.HttpContext.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>();
        var user = await manager.ValidateSecurityStampAsync(context.Principal);
        if (user == null || AccountAccess.Disabled(user))
        {
            context.RejectPrincipal();
            await manager.SignOutAsync();
        }
    };
});
builder.Services.AddAntiforgery(options => options.Cookie.SecurePolicy = secureCookie);
builder.Services.AddAuthorization(options =>
{
    // New endpoints remain staff-only unless they explicitly opt into reader access.
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser().RequireRole(AuthRoles.Staff, AuthRoles.Admin).Build();
    options.AddPolicy("Desk", options.FallbackPolicy);
    options.AddPolicy("Reading", p => p.RequireRole(AuthRoles.Reader));
    options.AddPolicy("Administration", p => p.RequireRole(AuthRoles.Admin));
});

var accountPermitLimit = builder.Configuration.GetValue("Authentication:RateLimitPermitLimit", 30);
if (accountPermitLimit is < 1 or > 1000)
    throw new InvalidOperationException("Authentication:RateLimitPermitLimit must be between 1 and 1000.");
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "300";
        context.HttpContext.Response.ContentType = "text/plain";
        await context.HttpContext.Response.WriteAsync(
            "Too many sign-in or sign-up attempts. Please wait five minutes and try again.", cancellationToken);
    };
    options.AddPolicy("account", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = accountPermitLimit,
            Window = TimeSpan.FromMinutes(5),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
builder.Services.AddDbContext<SqliteLibrary>(o => o.UseSqlite(builder.Configuration.GetConnectionString("SqliteConnection")));
if (provider == "Sqlite")
    builder.Services.AddScoped<ApplicationDbContext>(sp => sp.GetRequiredService<SqliteLibrary>());
else if (provider == "SqlServer")
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseSqlServer(builder.Configuration.GetConnectionString("SqlServerConnection")));
else
    throw new InvalidOperationException("Database:Provider must be Sqlite or SqlServer.");

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStatusCodePages();
app.UseStaticFiles(new StaticFileOptions
{
    // Versioned CSS/JS (?v=...) and uploaded covers (random names) never change in place,
    // so the browser can keep them instead of asking the server again on every page.
    OnPrepareResponse = context =>
    {
        var request = context.Context.Request;
        if (request.Query.ContainsKey("v") || request.Path.StartsWithSegments("/images/books"))
            context.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
    }
});
app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

Directory.CreateDirectory(Path.Combine(app.Environment.ContentRootPath, "App_Data"));
await AuthenticationSetup.InitializeAsync(app.Services, app.Environment);
if (roleCommand is not null)
{
    Environment.ExitCode = await roleCommand.RunAsync(app.Services);
    return;
}

// Identity has its own database, so adding accounts preserves the existing catalogue.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    if (provider == "Sqlite")
    {
        // Adopt the pre-migrations catalogue only when the original tables exist.
        var legacy = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type='table' AND name IN ('Books','Loans','Members','Categories')").SingleAsync();
        if (legacy == 4 && !(await db.Database.GetAppliedMigrationsAsync()).Any())
        {
            await SqliteSchemaUpgrades.AddReaderMembershipsAsync(db);
            await SqliteSchemaUpgrades.AddBookCoverImagesAsync(db);
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" ("MigrationId" TEXT PRIMARY KEY, "ProductVersion" TEXT NOT NULL);
                INSERT OR IGNORE INTO "__EFMigrationsHistory" VALUES ('20261221155248_CatalogueBaseline','8.0.34');
                """);
        }
        await db.Database.MigrateAsync();
    }
    else
    {
        await db.Database.MigrateAsync();
    }
}

app.Run();
