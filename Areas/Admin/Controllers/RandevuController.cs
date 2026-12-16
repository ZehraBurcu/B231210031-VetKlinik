using Microsoft.AspNetCore.Mvc;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Areas.Admin.Controllers;

// /Admin/Randevu : tüm randevular (durum filtresiyle). Admin her randevuyu onaylayıp reddedebilir.
// Hekimin Takvim sayfasıyla AYNI servis metotlarını kullanır; fark sadece IstekSahibi'nin rolü.
public class RandevuController : AdminControllerBase
{
    private readonly RandevuOnayService _randevuOnayService;
    private readonly IstekSahibiService _istekSahibiService;

    public RandevuController(RandevuOnayService randevuOnayService, IstekSahibiService istekSahibiService)
    {
        _randevuOnayService = randevuOnayService;
        _istekSahibiService = istekSahibiService;
    }

    // GET /Admin/Randevu?durum=Bekliyor   (durum=Tumu -> filtre yok)
    // Varsayılan: onay bekleyenler (admin'in ilk bakması gereken liste)
    public async Task<IActionResult> Index(string durum = "Bekliyor")
    {
        RandevuDurumu? filtre = Enum.TryParse<RandevuDurumu>(durum, out var secilen) ? secilen : null;

        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        ViewBag.SeciliDurum = filtre?.ToString() ?? "Tumu";
        return View(await _randevuOnayService.ListeleAsync(istekSahibi, filtre));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Onayla(int id)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var sonuc = await _randevuOnayService.OnaylaAsync(id, istekSahibi);
        return SonucaGoreDon(sonuc, "Randevu onaylandı.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reddet(int id, string? neden)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var sonuc = await _randevuOnayService.ReddetAsync(id, istekSahibi, neden);
        return SonucaGoreDon(sonuc, "Randevu reddedildi.");
    }

    private IActionResult SonucaGoreDon(IslemSonucu sonuc, string basariMesaji)
    {
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        if (sonuc.BasariliMi)
            TempData["Mesaj"] = basariMesaji;
        else
            TempData["Hata"] = sonuc.HataMesaji;

        return RedirectToAction(nameof(Index));
    }
}
