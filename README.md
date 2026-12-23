# defter — ASP.NET Core MVC

Kişisel blog + yönetici paneli. SQLite (EF Core), cookie kimlik doğrulama, Markdown yazılar,
görsel yükleme, çift onaylı e-posta aboneliği, RSS/sitemap/SEO.

## Gereksinim
.NET 8 SDK. İlk `dotnet run`'da NuGet paketleri (EF Core SQLite, Markdig, MailKit) indirilir → internet gerekir.

## Veritabanı: SQL Server
Varsayılan veritabanı **SQL Server LocalDB**'dir (`appsettings.json` → `Database:Provider` = `SqlServer`).
Veritabanı `DefterDb` adıyla ilk çalıştırmada kendiliğinden oluşur.
- LocalDB var mı? Terminalde `sqllocaldb info` yaz; listede `MSSQLLocalDB` görünüyorsa hazır.
- SQL Server Express kullanıyorsan `ConnectionStrings:SqlServer` değerini şuna çevir:
  `Server=.\\SQLEXPRESS;Database=DefterDb;Trusted_Connection=True;TrustServerCertificate=True;`
- SQL Server kurulamıyorsa geçici olarak `Database:Provider` değerini `Sqlite` yap.
- Eski SQLite verilerini taşımak için (bir kez):
  `dotnet run -- --import-sqlite "C:\eski\klasor\defter.db"` — taşıyıp kapanır, sonra normal `dotnet run`.
- Tabloları görmek için Visual Studio → View → SQL Server Object Explorer → (localdb)\MSSQLLocalDB → Databases → DefterDb.

## Çalıştırma
```bash
cd DefterMvc
dotnet run
```
Site: http://localhost:5050   |   Yönetici: http://localhost:5050/Account/Login

**İlk giriş:** kullanıcı adı `yagmur`, şifre `defter2026`.
Giriş yapınca şifreni değiştirmen İSTENİR (değiştirmeden panel kullanılamaz).

> Eski sürümden geliyorsan: `data.json` artık kullanılmıyor, silebilirsin. Veriler `defter.db` dosyasında.
> Her şeyi sıfırlamak için sunucuyu durdurup `defter.db` dosyasını sil.

## Şifreni unuttuysan
1. Giriş sayfasında **Şifremi unuttum** → bağlantı, E-posta ayarlarındaki yönetici adresine gelir (30 dk geçerli).
2. E-posta henüz çalışmıyorsa, siteyi durdurup proje klasöründe şunu çalıştır:
   ```
   dotnet run -- --reset-password YeniSifren123
   ```
   (en az 10 karakter). Komut şifreyi sıfırlayıp kapanır; sonra `dotnet run` ile siteyi başlat.

## E-posta ayarı (abone onayı + yeni yazı bildirimi)
**En kolay yol:** panelde giriş yap → sol menüden **E-posta** → formu doldur → kaydet → **test e-postası gönder**.
Dosya düzenlemek ya da sunucuyu yeniden başlatmak gerekmez. Aşağıdaki yöntemler alternatiftir.

**En kolay yol:** `appsettings.json` dosyasını Not Defteri ile aç, `"Email"` bölümünü doldur
(Host `smtp.gmail.com`, Port `587`, User ve FromAddress kendi gmail adresin, Password 16 haneli uygulama şifresi — boşluksuz),
kaydet, sunucuyu yeniden başlat. (Bu dosyayı şifre doldurduktan sonra kimseyle paylaşma.)
Çalışıp çalışmadığını panelde **Ayarlar → E-posta durumu → test e-postası gönder** ile dene; hata varsa sebebi orada yazar.

**Alternatif (şifre dosyaya yazılmasın istersen):** user-secrets
E-posta ayarı YOKSA site çalışır ama mail gitmez; mesaj (ve onay bağlantısı) terminale yazılır.
Gmail ile gerçek mail göndermek için:
1. Google hesabında **2 Adımlı Doğrulama**'yı aç.
2. https://myaccount.google.com/apppasswords adresinden bir **uygulama şifresi** oluştur (16 haneli).
3. Proje klasöründe (şifre dosyaya yazılmasın diye user-secrets kullanıyoruz):
```bash
dotnet user-secrets set "Email:Host" "smtp.gmail.com"
dotnet user-secrets set "Email:Port" "587"
dotnet user-secrets set "Email:User" "senin@gmail.com"
dotnet user-secrets set "Email:Password" "16-haneli-uygulama-sifresi"
dotnet user-secrets set "Email:FromAddress" "senin@gmail.com"
dotnet user-secrets set "Email:FromName" "defter"
```
4. Sunucuyu yeniden başlat.

Gmail günde ~500 mail ile sınırlıdır; abone sayın büyürse Brevo/Resend gibi bir servisin SMTP bilgilerini aynı yere yazarsın.

## Neler var
- **Güvenlik:** şifre hash'li, ilk girişte zorunlu şifre değişimi, 5 hatalı girişte 15 dk kilit, IP başına istek sınırı (giriş + abone formu), antiforgery, bot tuzağı (honeypot), güvenlik başlıkları, yükleme doğrulaması, Markdown'da ham HTML kapalı.
- **Abonelik:** form → onay e-postası → bağlantıya tıklayınca abone. Her e-postada "abonelikten çık" bağlantısı.
- **Yazı:** Markdown, kapak görseli, editörden görsel yükleme, okuma süresi otomatik, yayınlarken aboneye mail (yazı başına bir kez).
- **SEO:** sayfa başlık/açıklama, Open Graph, canonical, `/sitemap.xml`, `/rss.xml`, `/robots.txt`, 404/hata sayfaları.

## Yapı
Controllers (Home, Account, Admin, Seo) · Models (Entities, ViewModels) · Data (AppDbContext, DbSeeder) ·
Services (IDataStore/EfDataStore, MailService, MarkdownRenderer) · Views (Razor).

## Notlar
- Not: bu kod sohbet ortamında derlenip çalıştırılamadı; hata çıkarsa çıktıyı gönder.
- Yüklenen görseller `wwwroot/uploads` içine gider; sunucuya alırken bu klasörün kalıcı diskte olması gerekir.
- Veritabanı şeması şu an `EnsureCreated` ile oluşuyor; ileride tablo değişirse EF Migrations'a geçilir.
