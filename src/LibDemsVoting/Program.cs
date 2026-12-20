using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var dataDir = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataDir);

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? $"Data Source={Path.Combine(dataDir, "voting.db")}"));

// Persist keys so login cookies survive restarts.
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDir, "keys")));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/AccessDenied";
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
        o.Cookie.HttpOnly = true;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Admin", p => p.RequireRole("Admin"));

builder.Services.AddRazorPages(o =>
{
    o.Conventions.AuthorizeFolder("/Selections");
    o.Conventions.AuthorizeFolder("/Admin", "Admin");
    o.Conventions.AuthorizePage("/Index");
    o.Conventions.AuthorizePage("/Account/ChangePassword");
}).AddMvcOptions(o =>
    // Only fields explicitly marked [Required] are mandatory.
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

builder.Services.AddScoped<SiteSettings>();
builder.Services.AddScoped<TimeDisplay>();
builder.Services.AddScoped<BallotBox>();
builder.Services.AddScoped<VoterEmailSender>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Voting links carry a secret token in the URL, so never leak it via the Referer header.
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    await next();
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Email-open tracking image.
var pixel = Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");
app.MapGet("/t/{token}.gif", async (string token, AppDbContext db) =>
{
    await db.Voters
        .Where(v => v.Token == token && v.EmailOpenedAtUtc == null)
        .ExecuteUpdateAsync(s => s.SetProperty(v => v.EmailOpenedAtUtc, DateTime.UtcNow));
    return Results.File(pixel, "image/gif");
});

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
