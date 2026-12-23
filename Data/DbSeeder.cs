using DefterMvc.Models;
using Microsoft.AspNetCore.Identity;

namespace DefterMvc.Data;

public static class DbSeeder
{
    public static void Seed(AppDbContext db, IConfiguration cfg)
    {
        if (!db.Admins.Any())
        {
            var admin = new AdminUser
            {
                Username = cfg["Admin:Username"] ?? "yagmur",
                MustChangePassword = true // ilk girişte şifre değiştirmeye zorla
            };
            admin.PasswordHash = new PasswordHasher<AdminUser>()
                .HashPassword(admin, cfg["Admin:InitialPassword"] ?? "defter2026");
            db.Admins.Add(admin);
        }

        if (!db.Settings.Any()) db.Settings.Add(new SiteSettings());

        if (!db.Posts.Any())
        {
            db.Posts.Add(new Post
            {
                Title = "Merhaba, defter!",
                Tag = "#merhaba",
                Status = "published",
                ReadMinutes = 1,
                Body = "Bu, defterin ilk yazısı. Yönetici panelinden bu yazıyı silip kendi yazılarını ekleyebilirsin.\n\n" +
                       "Yazılarda **Markdown** kullanabilirsin: başlıklar için `##`, kalın için `**`, kod için ters tırnak."
            });
        }
        db.SaveChanges();
    }
}
