using System.Security.Claims;
using DefterMvc.Models;
using DefterMvc.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DefterMvc.Controllers;

public class AccountController : Controller
{
    private readonly IDataStore _store;
    private readonly IMailService _mail;
    private readonly IWebHostEnvironment _env;
    private readonly ITimeLimitedDataProtector _resetProtector;

    public AccountController(IDataStore store, IMailService mail, IWebHostEnvironment env, IDataProtectionProvider dataProtection)
    {
        _store = store;
        _mail = mail;
        _env = env;
        _resetProtector = dataProtection.CreateProtector("defter.pwreset.v1").ToTimeLimitedDataProtector();
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Admin");
        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(model);

        var result = _store.ValidateAdmin(model.Username, model.Password);
        if (result == LoginResult.LockedOut)
        {
            ModelState.AddModelError(string.Empty, "Çok fazla hatalı deneme. Güvenlik için 15 dakika sonra tekrar dene.");
            return View(model);
        }
        if (result != LoginResult.Success)
        {
            ModelState.AddModelError(string.Empty, "Kullanıcı adı veya şifre hatalı.");
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, model.Username.Trim()),
            new(ClaimTypes.Role, "Admin")
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
        return RedirectToAction("Index", "Admin");
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    // ---------- Şifremi unuttum ----------
    [HttpGet]
    public IActionResult ForgotPassword() => View();

    // Bağlantı HER ZAMAN e-posta ayarlarındaki yönetici adresine gider; başka adrese gönderilemez.
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> ForgotPassword(string? unused = null)
    {
        const string cliHelp = "Terminalde proje klasöründeyken şunu çalıştır: dotnet run -- --reset-password YeniSifren123";
        var target = _mail.OwnerAddress;

        if (!_mail.IsConfigured || string.IsNullOrWhiteSpace(target))
        {
            ViewData["Info"] = _env.IsDevelopment()
                ? "E-posta ayarı yapılmadığı için bağlantı gönderilemedi. " + cliHelp
                : "Şifre sıfırlama şu an kullanılamıyor.";
            return View();
        }

        var token = _resetProtector.Protect(_store.GetPasswordStamp(), TimeSpan.FromMinutes(30));
        var url = Url.Action(nameof(ResetPassword), "Account", new { token }, Request.Scheme)!;
        var settings = _store.GetSettings();

        var ok = await _mail.SendAsync(target, $"{settings.SiteTitle} şifre sıfırlama",
            MailTemplates.ResetPassword(settings.SiteTitle, url));

        ViewData["Info"] = ok
            ? "Şifre sıfırlama bağlantısı yönetici e-posta adresine gönderildi (30 dakika geçerli). Spam klasörüne de bak."
            : _env.IsDevelopment()
                ? "Gönderilemedi: " + _mail.LastError + " — " + cliHelp
                : "Bağlantı şu an gönderilemedi, biraz sonra tekrar dene.";
        return View();
    }

    [HttpGet]
    public IActionResult ResetPassword(string? token)
    {
        if (!IsValidResetToken(token)) ViewData["Invalid"] = true;
        return View(new ResetPasswordViewModel { Token = token ?? "" });
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public IActionResult ResetPassword(ResetPasswordViewModel model)
    {
        if (!IsValidResetToken(model.Token))
        {
            ViewData["Invalid"] = true;
            return View(new ResetPasswordViewModel());
        }
        if (!ModelState.IsValid) return View(model);

        _store.ResetAdminPassword(model.NewPassword);
        TempData["Message"] = "Şifren değiştirildi. Yeni şifrenle giriş yapabilirsin.";
        return RedirectToAction(nameof(Login));
    }

    private bool IsValidResetToken(string? token)
    {
        if (string.IsNullOrEmpty(token)) return false;
        try { return _resetProtector.Unprotect(token) == _store.GetPasswordStamp(); }
        catch { return false; } // süresi dolmuş veya bozuk
    }
}
