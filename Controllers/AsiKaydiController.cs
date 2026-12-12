using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

// /AsiKaydi : hekimin aşı kaydı ekleme, düzeltme ve silme işlemleri.
// Aşı geçmişinin GÖRÜNTÜLENMESİ hayvan detay sayfasında (HayvanController.Detay).
[Authorize(Roles = Roller.Veteriner)]
public class AsiKaydiController : Controller
{
    private readonly AsiTakipService _asiTakipService;
    private readonly IstekSahibiService _istekSahibiService;

    public AsiKaydiController(AsiTakipService asiTakipService, IstekSahibiService istekSahibiService)
    {
        _asiTakipService = asiTakipService;
        _istekSahibiService = istekSahibiService;
    }

    // POST /AsiKaydi/Ekle (hayvan detay sayfasındaki formdan)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle([Bind(Prefix = "YeniAsi")] AsiKaydiFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;
            return RedirectToAction("Detay", "Hayvan", new { id = form.HayvanId });
        }

        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var sonuc = await _asiTakipService.EkleAsync(
            form.HayvanId, form.AsiId, form.YapildigiTarih!.Value, form.SonrakiDozTarihi, istekSahibi);

        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        if (sonuc.BasariliMi)
        {
            var sonraki = sonuc.Veri!.SonrakiDozTarihi;
            TempData["Mesaj"] = sonraki != null
                ? $"Aşı kaydedildi. Sonraki doz: {sonraki:dd.MM.yyyy}"
                : "Aşı kaydedildi (tek seferlik).";
        }
        else
        {
            TempData["Hata"] = sonuc.HataMesaji;
        }

        return RedirectToAction("Detay", "Hayvan", new { id = form.HayvanId });
    }

    // GET /AsiKaydi/Duzenle/5
    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var kayit = await _asiTakipService.KendiKaydiniGetirAsync(id, istekSahibi);
        if (kayit == null)
        {
            return NotFound();
        }

        var form = new AsiKaydiFormViewModel
        {
            Id = kayit.Id,
            HayvanId = kayit.HayvanId,
            AsiId = kayit.AsiId,
            YapildigiTarih = kayit.YapildigiTarih,
            SonrakiDozTarihi = kayit.SonrakiDozTarihi,
            AsiAdi = kayit.Asi.Ad,
            HayvanAdi = kayit.Hayvan.Ad
        };
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, AsiKaydiFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var istekSahibi = await _istekSahibiService.OlusturAsync(User);
            var sonuc = await _asiTakipService.GuncelleAsync(
                id, form.YapildigiTarih!.Value, form.SonrakiDozTarihi, istekSahibi);

            if (sonuc.BulunamadiMi)
            {
                return NotFound();
            }
            if (sonuc.BasariliMi)
            {
                TempData["Mesaj"] = "Aşı kaydı güncellendi.";
                return RedirectToAction("Detay", "Hayvan", new { id = form.HayvanId });
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        return View(form);
    }

    // POST /AsiKaydi/Sil/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Sil(int id)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var sonuc = await _asiTakipService.SilAsync(id, istekSahibi);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        TempData["Mesaj"] = "Aşı kaydı silindi.";
        return RedirectToAction("Detay", "Hayvan", new { id = sonuc.Veri });
    }
}
