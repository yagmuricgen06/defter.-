using System.Net;
using System.Net.Http.Headers;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace DefterMvc.Services;

public interface IMailService
{
    bool IsConfigured { get; }
    string ConfigSource { get; }   // "panel" | "appsettings.json" | "yok"
    string? OwnerAddress { get; }  // sıfırlama bağlantısının gideceği yönetici adresi
    string? LastError { get; }
    Task<bool> SendAsync(string to, string subject, string htmlBody);
}

public class SmtpMailService : IMailService
{
    private readonly IConfiguration _cfg;
    private readonly IDataStore _store;
    private readonly ILogger<SmtpMailService> _log;

    public SmtpMailService(IConfiguration cfg, IDataStore store, ILogger<SmtpMailService> log)
    {
        _cfg = cfg;
        _store = store;
        _log = log;
    }

    public string? LastError { get; private set; }

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private const string BrevoApiHost = "api.brevo.com";

    private static string Short(string s) => s.Length > 300 ? s[..300] + "…" : s;

    // SMTP portları engelliyse: Host kutusuna "api.brevo.com", şifre kutusuna Brevo API anahtarı yazılır.
    // Mail, normal web trafiği gibi HTTPS (443) üzerinden gider.
    private async Task<bool> SendViaBrevoApiAsync(EmailConfig c, string to, string subject, string htmlBody)
    {
        try
        {
            var senderEmail = string.IsNullOrWhiteSpace(c.FromAddress) ? c.Username : c.FromAddress;
            if (string.IsNullOrWhiteSpace(c.Password)) { LastError = "Brevo API anahtarı girilmemiş."; return false; }
            if (string.IsNullOrWhiteSpace(senderEmail)) { LastError = "Gönderen adresi girilmemiş."; return false; }

            var payload = new
            {
                sender = new { name = string.IsNullOrWhiteSpace(c.FromName) ? "defter" : c.FromName, email = senderEmail },
                to = new[] { new { email = to } },
                subject,
                htmlContent = htmlBody
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
            req.Headers.Add("api-key", c.Password.Trim());
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            req.Content = JsonContent.Create(payload);

            using var res = await Http.SendAsync(req);
            if (res.IsSuccessStatusCode) return true;

            var body = await res.Content.ReadAsStringAsync();
            LastError = $"Brevo API hatası ({(int)res.StatusCode}): {Short(body)}";
            _log.LogError("Brevo API hatası {Status}: {Body}", (int)res.StatusCode, body);
            return false;
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Brevo API ile e-posta gönderilemedi: {To}", to);
            LastError = ex.Message;
            return false;
        }
    }

    // Önce panelde kayıtlı ayar, yoksa appsettings.json / user-secrets
    private EmailConfig Resolve()
    {
        var e = _store.GetEmailConfig();
        if (!string.IsNullOrWhiteSpace(e.Host)) return e with { Host = e.Host.Trim() };

        var port = int.TryParse(_cfg["Email:Port"], out var p) ? p : 587;
        return new EmailConfig(
            _cfg["Email:Host"]?.Trim() ?? "", port,
            _cfg["Email:User"] ?? "", _cfg["Email:Password"] ?? "",
            _cfg["Email:FromAddress"] ?? "", _cfg["Email:FromName"] ?? "defter");
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Resolve().Host);

    public string ConfigSource =>
        !string.IsNullOrWhiteSpace(_store.GetEmailConfig().Host) ? "panel"
        : !string.IsNullOrWhiteSpace(_cfg["Email:Host"]) ? "appsettings.json"
        : "yok";

    public string? OwnerAddress
    {
        get
        {
            var c = Resolve();
            if (!string.IsNullOrWhiteSpace(c.FromAddress)) return c.FromAddress;
            return string.IsNullOrWhiteSpace(c.Username) ? null : c.Username;
        }
    }

    public async Task<bool> SendAsync(string to, string subject, string htmlBody)
    {
        LastError = null;
        var c = Resolve();

        if (string.IsNullOrWhiteSpace(c.Host))
        {
            LastError = "SMTP ayarı yapılmamış. Panelde E-posta sayfasından ayarı gir.";
            _log.LogWarning("E-POSTA AYARLANMAMIŞ, gönderilmedi.\nAlıcı: {To}\nKonu: {Subject}\nİçerik: {Body}", to, subject, htmlBody);
            return false;
        }

        if (string.Equals(c.Host.Trim(), BrevoApiHost, StringComparison.OrdinalIgnoreCase))
            return await SendViaBrevoApiAsync(c, to, subject, htmlBody);

        try
        {
            var from = string.IsNullOrWhiteSpace(c.FromAddress) ? c.Username : c.FromAddress;

            var msg = new MimeMessage();
            msg.From.Add(new MailboxAddress(string.IsNullOrWhiteSpace(c.FromName) ? "defter" : c.FromName, from));
            msg.To.Add(MailboxAddress.Parse(to));
            msg.Subject = subject;
            msg.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

            using var client = new SmtpClient();
            await client.ConnectAsync(c.Host, c.Port, SecureSocketOptions.Auto);
            if (!string.IsNullOrEmpty(c.Username))
                await client.AuthenticateAsync(c.Username, c.Password);
            await client.SendAsync(msg);
            await client.DisconnectAsync(true);
            return true;
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "E-posta gönderilemedi: {To}", to);
            LastError = ex.Message;
            return false;
        }
    }
}

public static class EmailHelper
{
    public static bool IsValid(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 200) return false;
        try
        {
            var addr = new System.Net.Mail.MailAddress(email.Trim());
            return addr.Address == email.Trim();
        }
        catch { return false; }
    }
}

public static class MailTemplates
{
    private static string E(string s) => WebUtility.HtmlEncode(s);

    private static string Wrap(string siteTitle, string inner) =>
        "<div style='font-family:Georgia,serif;max-width:520px;margin:0 auto;padding:28px;background:#FBF3E7;color:#3A2E27;border-radius:8px;line-height:1.6'>" +
        $"<h2 style='margin:0 0 18px;font-size:22px'>{E(siteTitle)}<span style='color:#B5541A'>.</span></h2>" +
        inner + "</div>";

    private static string Button(string url, string text) =>
        $"<p><a href='{E(url)}' style='display:inline-block;background:#B5541A;color:#FEFAF3;padding:12px 20px;border-radius:5px;text-decoration:none;font-family:monospace'>{E(text)}</a></p>";

    public static string Confirm(string siteTitle, string url) =>
        Wrap(siteTitle,
            "<p>Merhaba!</p>" +
            $"<p><strong>{E(siteTitle)}</strong> bültenine abone olmak için aşağıdaki düğmeye tıkla:</p>" +
            Button(url, "Aboneliğimi onayla") +
            "<p style='font-size:13px;color:#6B5D51'>Bu isteği sen yapmadıysan bu e-postayı görmezden gelebilirsin; hiçbir şey olmayacak.</p>");

    public static string NewPost(string siteTitle, string postTitle, string excerpt, string postUrl, string unsubscribeUrl) =>
        Wrap(siteTitle,
            "<p>Yeni bir yazı yayınlandı:</p>" +
            $"<h3 style='margin:0 0 8px'>{E(postTitle)}</h3>" +
            $"<p>{E(excerpt)}</p>" +
            Button(postUrl, "Yazıyı oku") +
            $"<p style='font-size:12px;color:#6B5D51'>Bu e-postaları almak istemiyorsan <a href='{E(unsubscribeUrl)}'>abonelikten çık</a>.</p>");

    public static string ResetPassword(string siteTitle, string url) =>
        Wrap(siteTitle,
            "<p>Yönetici şifreni sıfırlamak için bir istek yapıldı.</p>" +
            Button(url, "Şifremi sıfırla") +
            "<p style='font-size:13px;color:#6B5D51'>Bağlantı 30 dakika geçerlidir ve tek kullanımlıktır. Bu isteği sen yapmadıysan görmezden gel.</p>");
}
