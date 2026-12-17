using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------
// VERİTABANI: bağlantı dizesi appsettings.json içindeki "VetKlinikDb"
// ---------------------------------------------------------------
builder.Services.AddDbContext<VetKlinikDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("VetKlinikDb")));

// ---------------------------------------------------------------
// IDENTITY: kullanıcı ve rol yönetimi (Admin, Veteriner, Uye)
// ---------------------------------------------------------------
builder.Services
    .AddIdentity<Kullanici, IdentityRole>(options =>
    {
        // Ödevde admin şifresi "sau" (3 karakter) istendiği için
        // şifre kuralları gevşetildi.
        options.Password.RequiredLength = 3;
        options.Password.RequireDigit = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireNonAlphanumeric = false;

        // Aynı e-posta ile iki hesap açılamaz
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<VetKlinikDbContext>();

// Giriş yapmamış biri korumalı sayfaya girerse kendi yazdığımız giriş sayfasına gider
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Hesap/Giris";
    options.AccessDeniedPath = "/Hesap/ErisimEngellendi";
});

// ---------------------------------------------------------------
// SERVİS KATMANI: MVC, REST API ve MCP aynı servisleri kullanır.
// AddScoped: her HTTP isteği için bir örnek oluşturulur (DbContext ile aynı ömür).
// ---------------------------------------------------------------
builder.Services.AddScoped<IstekSahibiService>();
builder.Services.AddScoped<KlinikService>();
builder.Services.AddScoped<RandevuOnayService>();
builder.Services.AddScoped<UzmanlikService>();
builder.Services.AddScoped<HizmetService>();
builder.Services.AddScoped<CalismaSaatiService>();
builder.Services.AddScoped<KapaliGunService>();
builder.Services.AddScoped<VeterinerService>();
builder.Services.AddScoped<TurService>();
builder.Services.AddScoped<HayvanService>();
builder.Services.AddScoped<AsiService>();
builder.Services.AddScoped<AsiTakipService>();
builder.Services.AddScoped<MusaitlikService>();
builder.Services.AddScoped<RandevuAlmaService>();
builder.Services.AddScoped<MuayeneService>();
builder.Services.AddScoped<ApiAnahtariService>();
builder.Services.AddScoped<RaporService>();

// ---------------------------------------------------------------
// API ANAHTARI: REST API ve MCP, tarayıcı çerezi yerine "X-Api-Anahtari" başlığıyla doğrulanır.
// (Sitenin varsayılan girişi yine çerezdir; bu şema sadece [Authorize(AuthenticationSchemes=...)] olan yerlerde çalışır.)
// ---------------------------------------------------------------
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, ApiAnahtariDogrulayici>(ApiAnahtariDogrulayici.SemaAdi, null);

// ---------------------------------------------------------------
// MCP SUNUCUSU (/mcp): yapay zekâ istemcileri (ör. Claude Desktop) araçları buradan çağırır.
// Stateless: her istek bağımsızdır; kimlik her istekte API anahtarından okunur.
// ---------------------------------------------------------------
builder.Services.AddHttpContextAccessor();
builder.Services.AddMcpServer()
    .WithHttpTransport(o => o.Stateless = true)
    .WithTools<VetKlinik.Mcp.VetKlinikAraclari>();

// API cevaplarında durum "Onaylandi" gibi metin olarak yazılsın (sayı olarak değil)
builder.Services.AddControllersWithViews()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

var app = builder.Build();

// Veritabanını güncelle, rolleri ve admin hesabını oluştur (yoksa)
await BaslangicVerisi.YukleAsync(app.Services);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// ---------------------------------------------------------------
// KÜLTÜR AYARI: Türkçe (tarih 17.12.2026, ay adları Türkçe) AMA ondalık ayırıcı NOKTA.
// Neden? Tarayıcıdaki <input type="number"> ücreti "500.5" diye gönderir.
// Normal tr-TR ayarında nokta binlik ayırıcıdır ve "500.5" -> 5005 okunur!
// ---------------------------------------------------------------
var kultur = new CultureInfo("tr-TR");
kultur.NumberFormat.NumberDecimalSeparator = ".";
kultur.NumberFormat.NumberGroupSeparator = "";
kultur.NumberFormat.CurrencyDecimalSeparator = ".";
kultur.NumberFormat.CurrencyGroupSeparator = "";

app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(kultur),
    SupportedCultures = new List<CultureInfo> { kultur },
    SupportedUICultures = new List<CultureInfo> { kultur }
});

app.UseHttpsRedirection();
app.UseRouting();

// Önce "kimsin?" (Authentication), sonra "yetkin var mı?" (Authorization).
// Sıralama önemli: tersine yazılırsa kimse giriş yapmamış sayılır.
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// Admin Area yönlendirmesi: /Admin/Klinik/Ekle -> Areas/Admin/Controllers/KlinikController.Ekle
// Area rotası varsayılan rotadan ÖNCE yazılmalı, yoksa "Admin" bir controller adı sanılır.
app.MapControllerRoute(
    name: "admin",
    pattern: "{area:exists}/{controller=Panel}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// MCP ucu: SADECE geçerli API anahtarıyla (X-Api-Anahtari) erişilir; anahtarsız istek 401 alır.
app.MapMcp("/mcp")
    .RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute
    {
        AuthenticationSchemes = ApiAnahtariDogrulayici.SemaAdi
    });

app.Run();
