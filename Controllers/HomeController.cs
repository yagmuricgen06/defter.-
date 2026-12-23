using DefterMvc.Models;
using DefterMvc.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DefterMvc.Controllers;

public class HomeController : Controller
{
    private readonly IDataStore _store;
    private readonly IMailService _mail;
    private readonly IWebHostEnvironment _env;

    public HomeController(IDataStore store, IMailService mail, IWebHostEnvironment env)
    {
        _store = store;
        _mail = mail;
        _env = env;
    }

    public IActionResult Index()
    {
        var published = _store.GetPosts("published");
        return View(new HomeIndexViewModel
        {
            Featured = published.FirstOrDefault(),
            Others = published.Skip(1).ToList()
        });
    }

    [HttpGet]
    public IActionResult Post(string id)
    {
        var post = _store.GetPost(id);
        var isAdmin = User.Identity?.IsAuthenticated == true;
        if (post is null || (post.Status != "published" && !isAdmin)) return NotFound();

        if (post.Status == "published" && !isAdmin) _store.IncrementViews(id);

        var published = _store.GetPosts("published"); // yeniden eskiye
        var index = published.FindIndex(p => p.Id == id);
        return View(new PostDetailViewModel
        {
            Post = post,
            Next = index >= 0 && index + 1 < published.Count ? published[index + 1] : null,
            Previous = index > 0 ? published[index - 1] : null
        });
    }

    // ---------- Abonelik (çift onaylı) ----------
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("subscribe")]
    public async Task<IActionResult> Subscribe(string? email, string? website)
    {
        // "website" alanı insanlara görünmeyen bir tuzak (honeypot): botlar doldurur.
        if (!string.IsNullOrEmpty(website))
        {
            TempData["Message"] = "Teşekkürler!";
            return BackToSubscribe();
        }

        email = email?.Trim() ?? "";
        if (!EmailHelper.IsValid(email))
        {
            TempData["Error"] = "Geçerli bir e-posta adresi girin.";
            return BackToSubscribe();
        }

        var existing = _store.FindSubscriber(email);
        if (existing is { Confirmed: true })
        {
            TempData["Error"] = "Bu e-posta zaten abone.";
            return BackToSubscribe();
        }

        var sub = existing ?? _store.AddSubscriber(email);
        var settings = _store.GetSettings();
        var confirmUrl = Url.Action(nameof(Confirm), "Home", new { token = sub.Token }, Request.Scheme)!;

        var sent = await _mail.SendAsync(sub.Email,
            $"{settings.SiteTitle} aboneliğini onayla",
            MailTemplates.Confirm(settings.SiteTitle, confirmUrl));

        if (sent)
            TempData["Message"] = "Onay bağlantısı e-postana gönderildi. Gelen kutunu (ve spam klasörünü) kontrol et.";
        else if (_env.IsDevelopment())
            TempData["Error"] = "E-posta gönderilemedi: " + _mail.LastError;
        else
            TempData["Error"] = "Onay e-postası şu an gönderilemedi. Lütfen biraz sonra tekrar dene.";

        return BackToSubscribe();
    }

    [HttpGet("/abonelik/onayla")]
    public IActionResult Confirm(string? token)
    {
        var sub = string.IsNullOrEmpty(token) ? null : _store.GetSubscriberByToken(token);
        if (sub is null)
            return View("Message", new MessageViewModel("Bağlantı geçersiz", "Bu onay bağlantısı geçersiz ya da süresi dolmuş."));

        if (!sub.Confirmed) _store.ConfirmSubscriber(sub);
        return View("Message", new MessageViewModel("Aboneliğin onaylandı", "Teşekkürler! Yeni yazılar e-posta kutuna düşecek."));
    }

    [HttpGet("/abonelik/ayril")]
    public IActionResult Unsubscribe(string? token)
    {
        var sub = string.IsNullOrEmpty(token) ? null : _store.GetSubscriberByToken(token);
        if (sub is null)
            return View("Message", new MessageViewModel("Bağlantı geçersiz", "Bu bağlantı geçersiz ya da abonelik zaten silinmiş."));
        return View("Unsubscribe", sub);
    }

    [HttpPost("/abonelik/ayril"), ValidateAntiForgeryToken]
    public IActionResult UnsubscribeConfirm(string? token)
    {
        var sub = string.IsNullOrEmpty(token) ? null : _store.GetSubscriberByToken(token);
        if (sub is not null) _store.DeleteSubscriber(sub.Id);
        return View("Message", new MessageViewModel("Abonelikten çıkıldı", "Artık e-posta almayacaksın. Fikrini değiştirirsen ana sayfadan tekrar abone olabilirsin."));
    }

    public IActionResult StatusPage(int code = 404) => View(code);

    public IActionResult Error() => View();

    private IActionResult BackToSubscribe() => Redirect((Url.Action(nameof(Index)) ?? "/") + "#abone");
}
