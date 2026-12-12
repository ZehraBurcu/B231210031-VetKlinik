using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

// /AsiTakvimi : üyenin tüm hayvanlarının yaklaşan / geciken aşı dozları.
// MCP'deki "asi_takvimi" aracıyla AYNI servis metodunu (AsiTakipService.AsiTakvimiAsync) kullanır:
// kural tek yerde, site ve yapay zekâ asistanı aynı sonucu görür.
[Authorize(Roles = Roller.Uye)]
public class AsiTakvimiController : Controller
{
    private readonly AsiTakipService _asiTakipService;
    private readonly IstekSahibiService _istekSahibiService;

    public AsiTakvimiController(AsiTakipService asiTakipService, IstekSahibiService istekSahibiService)
    {
        _asiTakipService = asiTakipService;
        _istekSahibiService = istekSahibiService;
    }

    public async Task<IActionResult> Index()
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        return View(await _asiTakipService.AsiTakvimiAsync(istekSahibi));
    }
}
