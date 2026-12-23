using Microsoft.Data.Sqlite;
using Microsoft.Data.SqlClient;

namespace DefterMvc.Services;

public static class DbLocation
{
    public static string Provider(IConfiguration cfg) => cfg["Database:Provider"] ?? "SqlServer";

    public static bool IsSqlite(IConfiguration cfg) =>
        string.Equals(Provider(cfg), "Sqlite", StringComparison.OrdinalIgnoreCase);

    public static string ConnectionString(IConfiguration cfg) => IsSqlite(cfg)
        ? cfg.GetConnectionString("Sqlite") ?? "Data Source=defter.db"
        : cfg.GetConnectionString("SqlServer")
          ?? "Server=(localdb)\\MSSQLLocalDB;Database=DefterDb;Trusted_Connection=True;TrustServerCertificate=True;";

    /// <summary>Sadece SQLite için: veritabanı dosyasının tam yolu.</summary>
    public static string GetSqlitePath(IConfiguration cfg)
    {
        var source = new SqliteConnectionStringBuilder(ConnectionString(cfg)).DataSource;
        return Path.GetFullPath(source);
    }

    /// <summary>Panelde gösterilecek kısa açıklama (şifre gibi bilgiler gösterilmez).</summary>
    public static string Describe(IConfiguration cfg)
    {
        if (IsSqlite(cfg)) return "SQLite dosyası: " + GetSqlitePath(cfg);
        var b = new SqlConnectionStringBuilder(ConnectionString(cfg));
        return $"SQL Server — sunucu: {b.DataSource}, veritabanı: {b.InitialCatalog}";
    }
}
