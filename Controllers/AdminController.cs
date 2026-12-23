using DefterMvc.Models;
using DefterMvc.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DefterMvc.Controllers;

[Authorize]
public class AdminController : Controller
{
    private readonly IDataStore _store;
    private readonly IMailService _mail;
    private readonly IWebHostEnvironment _env;
    private readonly IConfiguration _cfg;

    public AdminController(IDataStore store, IMailService mail, IWebHostEnvironment env, IConfiguration cfg)
    {
        _store = store;
        _mail = mail;
        _env = env;
        _cfg = cfg;
    }

    // İlk girişte (varsayılan şifre) şifre değiştirilmeden başka sayfaya geçilemez.
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var action = context.RouteData.Values["action"]?.ToString();
        if (_store.MustChangePassword() && action != nameof(Password))
        {
            TempData["Error"] = "Devam etmeden önce varsayılan şifreni değiştirmelisin.";
            context.Result = RedirectToAction(nameof(Password));
            return;
        }
        base.OnActionExecuting(context);
    }

    // ---------- Yazılar ----------
    public IActionResult Index(string status = "all")
    {
        var all = _store.GetPosts();
        return View(new AdminIndexViewModel
        {
            Filter = status,
            Posts = _store.GetPosts(status),
            Total = all.Count,
            Published = all.Count(p => p.Status == "published"),
            Draft = all.Count(p => p.Status == "draft"),
            SubscriberCount = _store.GetSubscribers(confirmedOnly: true).Count,
            TotalViews = all.Sum(p => p.Views)
        });
    }

    [HttpGet]
    public IActionResult Create() => View("PostForm", new PostFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PostFormViewModel model)
    {
        if (!ModelState.IsValid) return View("PostForm", model);

        var post = new Post
        {
            Title = model.Title.Trim(),
            Tag = model.Tag?.Trim() ?? "",
            Status = model.Status,
            Body = model.Body,
            CoverImage = string.IsNullOrWhiteSpace(model.CoverImage) ? null : model.CoverImage.Trim(),
            ReadMinutes = CalcReadMinutes(model.Body)
        };
        _store.AddPost(post);

        var msg = "Yazı oluşturuldu.";
        if (post.Status == "published" && model.NotifySubscribers) msg += " " + await NotifyAsync(post);
        TempData["Message"] = msg;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Edit(string id)
    {
        var post = _store.GetPost(id);
        if (post is null) return NotFound();
        return View("PostForm", new PostFormViewModel
        {
            Id = post.Id, Title = post.Title, Tag = post.Tag, Status = post.Status,
            Body = post.Body, CoverImage = post.CoverImage, AlreadyNotified = post.NotifiedAt != null
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, PostFormViewModel model)
    {
        if (!ModelState.IsValid) return View("PostForm", model);

        var existing = _store.GetPost(id);
        if (existing is null) return NotFound();
        var alreadyNotified = existing.NotifiedAt != null;

        _store.UpdatePost(new Post
        {
            Id = id,
            Title = model.Title.Trim(),
            Tag = model.Tag?.Trim() ?? "",
            Status = model.Status,
            Body = model.Body,
            CoverImage = string.IsNullOrWhiteSpace(model.CoverImage) ? null : model.CoverImage.Trim(),
            ReadMinutes = CalcReadMinutes(model.Body)
        });

        var msg = "Yazı güncellendi.";
        if (existing.Status == "published" && model.NotifySubscribers && !alreadyNotified)
            msg += " " + await NotifyAsync(existing);
        TempData["Message"] = msg;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Delete(string id)
    {
        TempData["Message"] = _store.DeletePost(id) ? "Yazı silindi." : "Yazı bulunamadı.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Görsel yükleme (editörden fetch ile çağrılır) ----------
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Upload(IFormFile? file)
    {
        if (file is null || file.Length == 0) return BadRequest(new { error = "Dosya seçilmedi." });
        if (file.Length > 5 * 1024 * 1024) return BadRequest(new { error = "Görsel en fazla 5 MB olabilir." });

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".gif" or ".webp"))
            return BadRequest(new { error = "Sadece jpg, png, gif ve webp yüklenebilir." });

        await using var input = file.OpenReadStream();
        var header = new byte[12];
        if (file.Length < 12) return BadRequest(new { error = "Dosya geçerli bir görsel değil." });
        await input.ReadExactlyAsync(header.AsMemory(0, 12));
        if (!LooksLikeImage(header))
            return BadRequest(new { error = "Dosya geçerli bir görsel değil." });

        var dir = Path.Combine(_env.WebRootPath, "uploads");
        Directory.CreateDirectory(dir);
        var name = Guid.NewGuid().ToString("N") + ext;
        await using (var output = System.IO.File.Create(Path.Combine(dir, name)))
        {
            await output.WriteAsync(header.AsMemory(0, 12)); // okuduğumuz ilk 12 bayt
            await input.CopyToAsync(output);                 // geri kalanı
        }
        return Json(new { url = "/uploads/" + name });
    }

    // ---------- İstatistikler ----------
    public IActionResult Stats()
    {
        var all = _store.GetPosts();
        return View(new StatsViewModel
        {
            Total = all.Count,
            Published = all.Count(p => p.Status == "published"),
            Draft = all.Count(p => p.Status == "draft"),
            SubscriberCount = _store.GetSubscribers(confirmedOnly: true).Count,
            TotalViews = all.Sum(p => p.Views),
            TopPosts = all.Where(p => p.Status == "published").OrderByDescending(p => p.Views).Take(5).ToList()
        });
    }

    // ---------- Abonelikler ----------
    public IActionResult Subscribers() => View(_store.GetSubscribers());

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult DeleteSubscriber(string id)
    {
        TempData["Message"] = _store.DeleteSubscriber(id) ? "Abone silindi." : "Abone bulunamadı.";
        return RedirectToAction(nameof(Subscribers));
    }

    // ---------- Ayarlar ----------
    [HttpGet]
    public IActionResult Settings()
    {
        var s = _store.GetSettings();
        return View(new SettingsViewModel
        {
            SiteTitle = s.SiteTitle, Tagline = s.Tagline, AuthorName = s.AuthorName,
            AuthorRole = s.AuthorRole, ContactEmail = s.ContactEmail
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Settings(SettingsViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        _store.SaveSettings(new SiteSettings
        {
            SiteTitle = model.SiteTitle, Tagline = model.Tagline, AuthorName = model.AuthorName,
            AuthorRole = model.AuthorRole, ContactEmail = model.ContactEmail
        });
        TempData["Message"] = "Ayarlar kaydedildi.";
        return RedirectToAction(nameof(Settings));
    }

    // ---------- E-posta (SMTP) ayarı ----------
    [HttpGet]
    public IActionResult Email()
    {
        var c = _store.GetEmailConfig();
        FillEmailViewData(hasPassword: !string.IsNullOrEmpty(c.Password));
        // Panelde kayıt yoksa varsayılan olarak Gmail değerlerini göster
        return View(string.IsNullOrWhiteSpace(c.Host)
            ? new EmailSettingsViewModel()
            : new EmailSettingsViewModel { Host = c.Host, Port = c.Port, Username = c.Username, FromAddress = c.FromAddress, FromName = c.FromName });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Email(EmailSettingsViewModel model)
    {
        var current = _store.GetEmailConfig();
        var isApi = string.Equals(model.Host?.Trim(), "api.brevo.com", StringComparison.OrdinalIgnoreCase);
        if (!isApi && string.IsNullOrWhiteSpace(model.Username))
            ModelState.AddModelError(nameof(model.Username), "Kullanıcı adı (Brevo Login) zorunlu.");
        if (isApi && string.IsNullOrWhiteSpace(model.FromAddress))
            ModelState.AddModelError(nameof(model.FromAddress), "API ile göndermek için Brevo'da doğrulanmış gönderen adresi zorunlu.");
        if (string.IsNullOrWhiteSpace(model.Password) && string.IsNullOrEmpty(current.Password))
            ModelState.AddModelError(nameof(model.Password), "Uygulama şifresi zorunlu.");

        if (!ModelState.IsValid)
        {
            FillEmailViewData(hasPassword: !string.IsNullOrEmpty(current.Password));
            return View(model);
        }

        var user = (model.Username ?? "").Trim();
        _store.SaveEmailConfig(
            model.Host.Trim(), model.Port, user, model.Password,
            string.IsNullOrWhiteSpace(model.FromAddress) ? user : model.FromAddress.Trim(),
            string.IsNullOrWhiteSpace(model.FromName) ? "defter" : model.FromName.Trim());

        TempData["Message"] = "E-posta ayarları kaydedildi. Aşağıdan test e-postası göndererek dene.";
        return RedirectToAction(nameof(Email));
    }

    private void FillEmailViewData(bool hasPassword)
    {
        ViewData["Source"] = _mail.ConfigSource;
        ViewData["HasPassword"] = hasPassword;
        ViewData["ContentRoot"] = _env.ContentRootPath;
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TestMail(string? to)
    {
        if (!EmailHelper.IsValid(to))
        {
            TempData["Error"] = "Geçerli bir e-posta adresi gir.";
            return RedirectToAction(nameof(Email));
        }

        var settings = _store.GetSettings();
        var ok = await _mail.SendAsync(to!.Trim(), $"{settings.SiteTitle} test e-postası",
            "<p>Bu bir test e-postasıdır. E-posta ayarların çalışıyor 🎉</p>");

        if (ok) TempData["Message"] = "Test e-postası gönderildi. Gelen kutunu (ve spam'i) kontrol et.";
        else TempData["Error"] = "Gönderilemedi: " + _mail.LastError;
        return RedirectToAction(nameof(Email));
    }

    // ---------- Yedek ----------
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult DownloadBackup()
    {
        if (!DbLocation.IsSqlite(_cfg)) return NotFound(); // SQL Server yedeği SSMS ile alınır
        var path = DbLocation.GetSqlitePath(_cfg);
        if (!System.IO.File.Exists(path)) return NotFound();

        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var ms = new MemoryStream();
        fs.CopyTo(ms);
        return File(ms.ToArray(), "application/octet-stream", $"defter-yedek-{DateTime.Now:yyyyMMdd-HHmm}.db");
    }

    // ---------- Şifre ----------
    [HttpGet]
    public IActionResult Password() => View(new ChangePasswordViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Password(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        if (model.NewPassword == model.CurrentPassword)
        {
            ModelState.AddModelError(nameof(model.NewPassword), "Yeni şifre eskisinden farklı olmalı.");
            return View(model);
        }
        if (!_store.ChangePassword(model.CurrentPassword, model.NewPassword))
        {
            ModelState.AddModelError(nameof(model.CurrentPassword), "Mevcut şifre hatalı.");
            return View(model);
        }

        TempData["Message"] = "Şifren değiştirildi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Yardımcılar ----------
    private static int CalcReadMinutes(string body)
    {
        var words = body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        return Math.Max(1, (int)Math.Ceiling(words / 200.0));
    }

    private static bool LooksLikeImage(byte[] h) =>
        (h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) ||                                   // jpg
        (h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) ||                   // png
        (h[0] == 0x47 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x38) ||                   // gif
        (h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46 &&
         h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50);                   // webp

    private async Task<string> NotifyAsync(Post post)
    {
        if (!_mail.IsConfigured) return "E-posta ayarları yapılmadığı için abonelere bildirim gönderilemedi.";

        var subs = _store.GetSubscribers(confirmedOnly: true);
        if (subs.Count == 0) return "Onaylı abone olmadığı için e-posta gönderilmedi.";

        var settings = _store.GetSettings();
        var postUrl = Url.Action("Post", "Home", new { id = post.Id }, Request.Scheme)!;
        var excerpt = MarkdownRenderer.Excerpt(post.Body, 200);

        var ok = 0;
        foreach (var s in subs)
        {
            var unsubUrl = Url.Action("Unsubscribe", "Home", new { token = s.Token }, Request.Scheme)!;
            if (await _mail.SendAsync(s.Email, $"{settings.SiteTitle}: {post.Title}",
                    MailTemplates.NewPost(settings.SiteTitle, post.Title, excerpt, postUrl, unsubUrl)))
                ok++;
        }
        _store.MarkNotified(post.Id);
        return $"{ok}/{subs.Count} aboneye e-posta gönderildi.";
    }
}
