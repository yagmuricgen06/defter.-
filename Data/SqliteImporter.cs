using DefterMvc.Models;
using Microsoft.EntityFrameworkCore;

namespace DefterMvc.Data;

/// <summary>Eski SQLite dosyasındaki verileri (yazılar, aboneler, ayarlar...) SQL Server'a taşır.</summary>
public static class SqliteImporter
{
    public static void Import(AppDbContext target, string sqlitePath)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={sqlitePath};Mode=ReadOnly")
            .Options;
        using var src = new AppDbContext(options);

        var posts = src.Posts.AsNoTracking().ToList();
        var subs = src.Subscribers.AsNoTracking().ToList();
        var settings = src.Settings.AsNoTracking().ToList();
        var admins = src.Admins.AsNoTracking().ToList();
        var mail = new List<EmailSettings>();
        try { mail = src.EmailConfigs.AsNoTracking().ToList(); }
        catch { /* çok eski dosyalarda bu tablo olmayabilir */ }

        target.Posts.ExecuteDelete();
        target.Subscribers.ExecuteDelete();
        target.Posts.AddRange(posts);
        target.Subscribers.AddRange(subs);

        if (settings.Count > 0) { target.Settings.ExecuteDelete(); target.Settings.AddRange(settings); }
        if (admins.Count > 0) { target.Admins.ExecuteDelete(); target.Admins.AddRange(admins); }
        if (mail.Count > 0) { target.EmailConfigs.ExecuteDelete(); target.EmailConfigs.AddRange(mail); }

        target.SaveChanges();
    }
}
