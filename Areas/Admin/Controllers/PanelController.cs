using Microsoft.AspNetCore.Mvc;
using VetKlinik.Services;

namespace VetKlinik.Areas.Admin.Controllers;

// Admin panelinin giriş sayfası (Özet): /Admin  veya  /Admin/Panel?baslangic=2026-12-01&bitis=2026-12-31
public class PanelController : AdminControllerBase
{
    private readonly RaporService _raporService;

    public PanelController(RaporService raporService)
    {
        _raporService = raporService;
    }

    public async Task<IActionResult> Index(DateOnly? baslangic, DateOnly? bitis)
    {
        // Varsayılan aralık: bu ayın başından bugüne
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var ilk = baslangic ?? new DateOnly(bugun.Year, bugun.Month, 1);
        var son = bitis ?? bugun;

        if (ilk > son)
        {
            TempData["Hata"] = "Başlangıç tarihi bitişten sonra olamaz.";
            (ilk, son) = (son, ilk);
        }

        ViewBag.Sayilar = await _raporService.SayilarAsync();
        ViewBag.Baslangic = ilk;
        ViewBag.Bitis = son;
        return View(await _raporService.CiroAsync(ilk, son));
    }
}
