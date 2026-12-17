using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VetKlinik.Models;

namespace VetKlinik.Services;

// REST API ve MCP için kimlik doğrulama: "X-Api-Anahtari" başlığını okur.
//
// Anahtar geçerliyse kullanıcıyı, tarayıcı girişindeki (cookie) claim'lerin AYNISIYLA oluşturur
// (Id, e-posta, roller). Bu yüzden IstekSahibiService ve tüm servisler hiç değişmeden çalışır.
public class ApiAnahtariDogrulayici : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SemaAdi = "ApiAnahtari";
    public const string BaslikAdi = "X-Api-Anahtari";

    private readonly ApiAnahtariService _apiAnahtariService;
    private readonly UserManager<Kullanici> _kullaniciYoneticisi;
    private readonly SignInManager<Kullanici> _girisYoneticisi;

    public ApiAnahtariDogrulayici(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ApiAnahtariService apiAnahtariService,
        UserManager<Kullanici> kullaniciYoneticisi,
        SignInManager<Kullanici> girisYoneticisi)
        : base(options, logger, encoder)
    {
        _apiAnahtariService = apiAnahtariService;
        _kullaniciYoneticisi = kullaniciYoneticisi;
        _girisYoneticisi = girisYoneticisi;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? anahtar = Request.Headers[BaslikAdi].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(anahtar))
        {
            return AuthenticateResult.NoResult(); // başlık yok -> 401
        }

        var kullanici = await _apiAnahtariService.SahibiniBulAsync(anahtar.Trim());
        if (kullanici == null)
        {
            return AuthenticateResult.Fail("Geçersiz veya iptal edilmiş API anahtarı.");
        }

        // Kilitli hesap (ör. klinikten ayrılan hekim) anahtarla da giremez
        if (await _kullaniciYoneticisi.IsLockedOutAsync(kullanici))
        {
            return AuthenticateResult.Fail("Hesap kilitli.");
        }

        // Tarayıcı girişindeki kimliğin aynısı (roller dahil)
        var kimlik = await _girisYoneticisi.CreateUserPrincipalAsync(kullanici);
        return AuthenticateResult.Success(new AuthenticationTicket(kimlik, SemaAdi));
    }
}
