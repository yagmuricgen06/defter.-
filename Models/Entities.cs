namespace DefterMvc.Models;

public class Post
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Title { get; set; } = "";
    public string Tag { get; set; } = "";
    public string Status { get; set; } = "draft"; // "published" | "draft"
    public string Body { get; set; } = "";        // Markdown
    public string? CoverImage { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int Views { get; set; }
    public int ReadMinutes { get; set; } = 1;
    public DateTime? NotifiedAt { get; set; }      // abonelere e-posta gönderildiği an
}

public class Subscriber
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Email { get; set; } = "";
    public DateTime JoinedAt { get; set; } = DateTime.Now;
    public bool Confirmed { get; set; }
    public string Token { get; set; } = Guid.NewGuid().ToString("N"); // onay + abonelikten çıkma bağlantısı
}

public class SiteSettings
{
    public int Id { get; set; } = 1;
    public string SiteTitle { get; set; } = "defter";
    public string Tagline { get; set; } = "Kod hakkında, bir fincan kahve eşliğinde.";
    public string AuthorName { get; set; } = "Yağmur İçgen";
    public string AuthorRole { get; set; } = "yazılım geliştirici";
    public string ContactEmail { get; set; } = "yagmur@defter.blog";
}

public class AdminUser
{
    public int Id { get; set; } = 1;
    public string Username { get; set; } = "yagmur";
    public string PasswordHash { get; set; } = "";
    public bool MustChangePassword { get; set; }
    public int FailedLogins { get; set; }
    public DateTime? LockoutEnd { get; set; } // UTC
}

public class EmailSettings
{
    public int Id { get; set; } = 1;
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string Username { get; set; } = "";
    public string PasswordProtected { get; set; } = ""; // Data Protection ile şifrelenmiş SMTP şifresi
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "defter";
}
