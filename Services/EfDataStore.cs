using DefterMvc.Data;
using DefterMvc.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DefterMvc.Services;

/// <summary>SQLite + EF Core uygulaması. Controller'lar sadece IDataStore'u bilir.</summary>
public class EfDataStore : IDataStore
{
    private const int MaxFailedLogins = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly AppDbContext _db;
    private readonly PasswordHasher<AdminUser> _hasher = new();

    private readonly IDataProtector _protector;

    public EfDataStore(AppDbContext db, IDataProtectionProvider dataProtection)
    {
        _db = db;
        _protector = dataProtection.CreateProtector("defter.smtp.password.v1");
    }

    // ---------- Posts ----------
    public List<Post> GetPosts(string? status = null)
    {
        IQueryable<Post> q = _db.Posts.AsNoTracking();
        if (!string.IsNullOrEmpty(status) && status != "all") q = q.Where(p => p.Status == status);
        return q.OrderByDescending(p => p.CreatedAt).ToList();
    }

    public Post? GetPost(string id) => _db.Posts.Find(id);

    public void AddPost(Post post)
    {
        _db.Posts.Add(post);
        _db.SaveChanges();
    }

    public bool UpdatePost(Post updated)
    {
        var p = _db.Posts.Find(updated.Id);
        if (p is null) return false;
        p.Title = updated.Title;
        p.Tag = updated.Tag;
        p.Status = updated.Status;
        p.Body = updated.Body;
        p.CoverImage = updated.CoverImage;
        p.ReadMinutes = updated.ReadMinutes;
        _db.SaveChanges();
        return true;
    }

    public bool DeletePost(string id)
    {
        var p = _db.Posts.Find(id);
        if (p is null) return false;
        _db.Posts.Remove(p);
        _db.SaveChanges();
        return true;
    }

    public void IncrementViews(string id) =>
        _db.Posts.Where(p => p.Id == id).ExecuteUpdate(s => s.SetProperty(p => p.Views, p => p.Views + 1));

    public void MarkNotified(string id)
    {
        var p = _db.Posts.Find(id);
        if (p is null) return;
        p.NotifiedAt = DateTime.Now;
        _db.SaveChanges();
    }

    // ---------- Subscribers ----------
    public List<Subscriber> GetSubscribers(bool confirmedOnly = false)
    {
        IQueryable<Subscriber> q = _db.Subscribers.AsNoTracking();
        if (confirmedOnly) q = q.Where(s => s.Confirmed);
        return q.OrderByDescending(s => s.JoinedAt).ToList();
    }

    public Subscriber? FindSubscriber(string email)
    {
        var e = email.Trim().ToLowerInvariant();
        return _db.Subscribers.FirstOrDefault(s => s.Email == e);
    }

    public Subscriber? GetSubscriberByToken(string token) =>
        _db.Subscribers.FirstOrDefault(s => s.Token == token);

    public Subscriber AddSubscriber(string email)
    {
        var sub = new Subscriber { Email = email.Trim().ToLowerInvariant() };
        _db.Subscribers.Add(sub);
        _db.SaveChanges();
        return sub;
    }

    public void ConfirmSubscriber(Subscriber subscriber)
    {
        subscriber.Confirmed = true;
        _db.SaveChanges();
    }

    public bool DeleteSubscriber(string id)
    {
        var s = _db.Subscribers.Find(id);
        if (s is null) return false;
        _db.Subscribers.Remove(s);
        _db.SaveChanges();
        return true;
    }

    // ---------- Settings ----------
    public SiteSettings GetSettings() =>
        _db.Settings.AsNoTracking().FirstOrDefault() ?? new SiteSettings();

    public void SaveSettings(SiteSettings settings)
    {
        var s = _db.Settings.FirstOrDefault();
        if (s is null)
        {
            _db.Settings.Add(settings);
        }
        else
        {
            s.SiteTitle = settings.SiteTitle;
            s.Tagline = settings.Tagline;
            s.AuthorName = settings.AuthorName;
            s.AuthorRole = settings.AuthorRole;
            s.ContactEmail = settings.ContactEmail;
        }
        _db.SaveChanges();
    }

    // ---------- Auth ----------
    public LoginResult ValidateAdmin(string username, string password)
    {
        var admin = _db.Admins.FirstOrDefault();
        if (admin is null) return LoginResult.Invalid;

        if (admin.LockoutEnd is { } end && end > DateTime.UtcNow) return LoginResult.LockedOut;

        // Kullanıcı adı yanlış olsa da şifreyi doğruluyoruz (zamanlama farkı sızdırmamak için).
        var userOk = string.Equals(admin.Username, username?.Trim(), StringComparison.OrdinalIgnoreCase);
        var passOk = _hasher.VerifyHashedPassword(admin, admin.PasswordHash, password ?? "") != PasswordVerificationResult.Failed;

        if (userOk && passOk)
        {
            admin.FailedLogins = 0;
            admin.LockoutEnd = null;
            _db.SaveChanges();
            return LoginResult.Success;
        }

        admin.FailedLogins++;
        if (admin.FailedLogins >= MaxFailedLogins)
        {
            admin.LockoutEnd = DateTime.UtcNow.Add(LockoutDuration);
            admin.FailedLogins = 0;
            _db.SaveChanges();
            return LoginResult.LockedOut;
        }
        _db.SaveChanges();
        return LoginResult.Invalid;
    }

    public bool MustChangePassword() =>
        _db.Admins.Select(a => a.MustChangePassword).FirstOrDefault();

    public bool ChangePassword(string currentPassword, string newPassword)
    {
        var admin = _db.Admins.FirstOrDefault();
        if (admin is null) return false;
        if (_hasher.VerifyHashedPassword(admin, admin.PasswordHash, currentPassword) == PasswordVerificationResult.Failed)
            return false;

        admin.PasswordHash = _hasher.HashPassword(admin, newPassword);
        admin.MustChangePassword = false;
        _db.SaveChanges();
        return true;
    }

    public void ResetAdminPassword(string newPassword)
    {
        var admin = _db.Admins.FirstOrDefault();
        if (admin is null) return;
        admin.PasswordHash = _hasher.HashPassword(admin, newPassword);
        admin.MustChangePassword = false;
        admin.FailedLogins = 0;
        admin.LockoutEnd = null;
        _db.SaveChanges();
    }

    // Şifre değişince değişen bir damga: sıfırlama bağlantısı tek kullanımlık olsun diye.
    public string GetPasswordStamp()
    {
        var hash = _db.Admins.Select(a => a.PasswordHash).FirstOrDefault() ?? "";
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(hash));
        return Convert.ToHexString(bytes)[..16];
    }

    // ---------- E-posta (SMTP) ayarı ----------
    public EmailConfig GetEmailConfig()
    {
        var e = _db.EmailConfigs.AsNoTracking().FirstOrDefault();
        if (e is null) return new EmailConfig("", 587, "", "", "", "defter");

        var password = "";
        if (!string.IsNullOrEmpty(e.PasswordProtected))
        {
            try { password = _protector.Unprotect(e.PasswordProtected); }
            catch { password = ""; } // anahtar kaybolduysa şifre yeniden girilmeli
        }
        return new EmailConfig(e.Host, e.Port, e.Username, password, e.FromAddress, e.FromName);
    }

    public void SaveEmailConfig(string host, int port, string username, string? password, string fromAddress, string fromName)
    {
        var e = _db.EmailConfigs.FirstOrDefault();
        if (e is null)
        {
            e = new EmailSettings();
            _db.EmailConfigs.Add(e);
        }
        e.Host = host;
        e.Port = port;
        e.Username = username;
        e.FromAddress = fromAddress;
        e.FromName = fromName;
        if (!string.IsNullOrWhiteSpace(password))
            e.PasswordProtected = _protector.Protect(password.Replace(" ", "").Trim()); // Gmail şifresindeki boşlukları at
        _db.SaveChanges();
    }
}
