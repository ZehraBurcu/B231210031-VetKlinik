using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Services;

namespace VetKlinik.Api;

// Tüm REST API controller'larının ortak temeli:
//   [ApiController]  -> geçersiz gövde/parametre otomatik 400 döner
//   [Authorize(...)] -> sadece "X-Api-Anahtari" ile gelen istekler kabul edilir (çerez değil)
[ApiController]
[Authorize(AuthenticationSchemes = ApiAnahtariDogrulayici.SemaAdi)]
public abstract class ApiTemelController : ControllerBase
{
    // Her controller'ın constructor'ına eklemek yerine istek anında servisten alınır
    protected Task<IstekSahibi> IstekSahibiAsync() =>
        HttpContext.RequestServices.GetRequiredService<IstekSahibiService>().OlusturAsync(User);
}
