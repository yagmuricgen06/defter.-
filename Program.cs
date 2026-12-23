using System.Threading.RateLimiting;
using DefterMvc.Data;
using DefterMvc.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

var dbConfig = builder.Configuration;
builder.Services.AddDbContext<AppDbContext>(o =>
{
    var connectionString = DbLocation.ConnectionString(dbConfig);
    if (DbLocation.IsSqlite(dbConfig)) o.UseSqlite(connectionString);
    else o.UseSqlServer(connectionString);
});
builder.Services.AddScoped<IDataStore, EfDataStore>();
builder.Services.AddScoped<IMailService, SmtpMailService>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.Cookie.Name = "defter.auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        // Sunucuda HTTPS kullanınca çerez otomatik "Secure" olur; localhost'ta (http) da çalışır.
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

// IP başına istek sınırı: giriş denemeleri ve abone ol formu kötüye kullanılmasın.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(5), QueueLimit = 0 }));

    o.AddPolicy("subscribe", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
});

var app = builder.Build();

// Veritabanını oluştur ve ilk verileri ekle
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    // Eski veritabanlarında sonradan eklenen tablo yoksa oluştur (EnsureCreated var olan DB'ye tablo eklemez).
    if (DbLocation.IsSqlite(app.Configuration))
    db.Database.ExecuteSqlRaw(@"CREATE TABLE IF NOT EXISTS ""EmailSettings"" (
        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_EmailSettings"" PRIMARY KEY,
        ""Host"" TEXT NOT NULL,
        ""Port"" INTEGER NOT NULL,
        ""Username"" TEXT NOT NULL,
        ""PasswordProtected"" TEXT NOT NULL,
        ""FromAddress"" TEXT NOT NULL,
        ""FromName"" TEXT NOT NULL);");
    DbSeeder.Seed(db, app.Configuration);

    // Eski SQLite verilerini SQL Server'a taşımak için:  dotnet run -- --import-sqlite "C:\\eski\\defter.db"
    var importIndex = Array.IndexOf(args, "--import-sqlite");
    if (importIndex >= 0)
    {
        if (DbLocation.IsSqlite(app.Configuration))
        {
            Console.WriteLine("Önce appsettings.json içinde Database:Provider değerini SqlServer yap.");
            return;
        }
        var oldFile = importIndex + 1 < args.Length ? args[importIndex + 1] : "defter.db";
        if (!File.Exists(oldFile))
        {
            Console.WriteLine("Dosya bulunamadı: " + oldFile);
            return;
        }
        try
        {
            SqliteImporter.Import(db, oldFile);
            Console.WriteLine("Eski veriler SQL Server'a aktarıldı.");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Aktarım başarısız: " + ex.Message);
        }
        return;
    }

    // Şifreni unuttuysan ve e-posta çalışmıyorsa:  dotnet run -- --reset-password YeniSifren123
    var resetIndex = Array.IndexOf(args, "--reset-password");
    if (resetIndex >= 0)
    {
        var newPassword = resetIndex + 1 < args.Length ? args[resetIndex + 1] : "";
        if (newPassword.Length < 10)
        {
            Console.WriteLine("Kullanım: dotnet run -- --reset-password YeniSifren123   (en az 10 karakter)");
            return;
        }
        scope.ServiceProvider.GetRequiredService<IDataStore>().ResetAdminPassword(newPassword);
        Console.WriteLine("Şifre sıfırlandı. Şimdi 'dotnet run' ile siteyi başlatıp yeni şifrenle giriş yapabilirsin.");
        return;
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// 404 vb. durumlarda şık hata sayfası
app.UseStatusCodePagesWithReExecute("/Home/StatusPage", "?code={0}");

app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "post",
    pattern: "yazi/{id}",
    defaults: new { controller = "Home", action = "Post" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
