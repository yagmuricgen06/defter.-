using System.ComponentModel.DataAnnotations;

namespace DefterMvc.Models;

public record MessageViewModel(string Title, string Text);

public class LoginViewModel
{
    [Required(ErrorMessage = "Kullanıcı adı zorunlu.")]
    public string Username { get; set; } = "";

    [Required(ErrorMessage = "Şifre zorunlu.")]
    public string Password { get; set; } = "";
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Mevcut şifre zorunlu.")]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "Yeni şifre zorunlu.")]
    [MinLength(10, ErrorMessage = "Şifre en az 10 karakter olmalı.")]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Yeni şifreyi tekrar yaz.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Şifreler eşleşmiyor.")]
    public string ConfirmPassword { get; set; } = "";
}

public class PostFormViewModel
{
    public string? Id { get; set; }

    [Required(ErrorMessage = "Başlık zorunlu.")]
    [StringLength(150, ErrorMessage = "Başlık en fazla 150 karakter olabilir.")]
    public string Title { get; set; } = "";

    [StringLength(40)]
    public string? Tag { get; set; }

    [Required]
    public string Status { get; set; } = "draft";

    [Required(ErrorMessage = "İçerik zorunlu.")]
    public string Body { get; set; } = "";

    public string? CoverImage { get; set; }

    public bool NotifySubscribers { get; set; }
    public bool AlreadyNotified { get; set; }
}

public class HomeIndexViewModel
{
    public Post? Featured { get; set; }
    public List<Post> Others { get; set; } = new();
}

public class PostDetailViewModel
{
    public Post Post { get; set; } = new();
    public Post? Previous { get; set; }
    public Post? Next { get; set; }
}

public class AdminIndexViewModel
{
    public List<Post> Posts { get; set; } = new();
    public string Filter { get; set; } = "all";
    public int Total { get; set; }
    public int Published { get; set; }
    public int Draft { get; set; }
    public int SubscriberCount { get; set; }
    public int TotalViews { get; set; }
}

public class StatsViewModel
{
    public int Total { get; set; }
    public int Published { get; set; }
    public int Draft { get; set; }
    public int SubscriberCount { get; set; }
    public int TotalViews { get; set; }
    public List<Post> TopPosts { get; set; } = new();
}

public class SettingsViewModel
{
    [Required(ErrorMessage = "Site başlığı zorunlu.")]
    public string SiteTitle { get; set; } = "";
    public string Tagline { get; set; } = "";
    [Required(ErrorMessage = "Yazar adı zorunlu.")]
    public string AuthorName { get; set; } = "";
    public string AuthorRole { get; set; } = "";
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta girin.")]
    public string ContactEmail { get; set; } = "";
}

public class EmailSettingsViewModel
{
    [Required(ErrorMessage = "SMTP sunucusu zorunlu.")]
    public string Host { get; set; } = "smtp.gmail.com";

    [Range(1, 65535, ErrorMessage = "Port 1-65535 arasında olmalı.")]
    public int Port { get; set; } = 587;

    public string? Username { get; set; } = "";

    public string? Password { get; set; }

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta girin.")]
    public string? FromAddress { get; set; }

    public string? FromName { get; set; } = "defter";
}

public class ResetPasswordViewModel
{
    [Required]
    public string Token { get; set; } = "";

    [Required(ErrorMessage = "Yeni şifre zorunlu.")]
    [MinLength(10, ErrorMessage = "Şifre en az 10 karakter olmalı.")]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Yeni şifreyi tekrar yaz.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Şifreler eşleşmiyor.")]
    public string ConfirmPassword { get; set; } = "";
}
