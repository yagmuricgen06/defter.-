using DefterMvc.Models;
using Microsoft.EntityFrameworkCore;

namespace DefterMvc.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Post> Posts => Set<Post>();
    public DbSet<Subscriber> Subscribers => Set<Subscriber>();
    public DbSet<SiteSettings> Settings => Set<SiteSettings>();
    public DbSet<AdminUser> Admins => Set<AdminUser>();
    public DbSet<EmailSettings> EmailConfigs => Set<EmailSettings>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // SQL Server'da index'li sütunların uzunluğu sınırlı olmalı
        b.Entity<Subscriber>().Property(s => s.Email).HasMaxLength(200);
        b.Entity<Subscriber>().Property(s => s.Token).HasMaxLength(64);
        b.Entity<Subscriber>().Property(s => s.Id).HasMaxLength(32);
        b.Entity<Post>().Property(p => p.Id).HasMaxLength(32);
        b.Entity<Post>().Property(p => p.Title).HasMaxLength(150);
        b.Entity<Post>().Property(p => p.Tag).HasMaxLength(40);
        b.Entity<Post>().Property(p => p.Status).HasMaxLength(20);
        b.Entity<Subscriber>().HasIndex(s => s.Email).IsUnique();
        b.Entity<Subscriber>().HasIndex(s => s.Token);
        b.Entity<Post>().HasIndex(p => p.CreatedAt);
        b.Entity<SiteSettings>().Property(s => s.Id).ValueGeneratedNever();
        b.Entity<AdminUser>().Property(a => a.Id).ValueGeneratedNever();
        b.Entity<EmailSettings>().ToTable("EmailSettings");
        b.Entity<EmailSettings>().Property(e => e.Id).ValueGeneratedNever();
    }
}
