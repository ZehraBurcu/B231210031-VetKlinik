using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

// "API Anahtarlarım" sayfası: giriş yapmış her kullanıcı kendi anahtarlarını yönetir.
[Authorize]
public class ApiAnahtariController : Controller
{
    private readonly ApiAnahtariService _apiAnahtariService;
    private readonly UserManager<Kullanici> _kullaniciYoneticisi;

    public ApiAnahtariController(ApiAnahtariService apiAnahtariService, UserManager<Kullanici> kullaniciYoneticisi)
    {
        _apiAnahtariService = apiAnahtariService;
        _kullaniciYoneticisi = kullaniciYoneticisi;
    }

    private string KullaniciId => _kullaniciYoneticisi.GetUserId(User)!;

    public async Task<IActionResult> Index()
    {
        return View(await _apiAnahtariService.ListeleAsync(KullaniciId));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Olustur(string ad)
    {
        if (string.IsNullOrWhiteSpace(ad) || ad.Trim().Length > 50)
        {
            TempData["Hata"] = "Anahtara 1-50 karakterlik bir ad verin (ör. Claude Desktop).";
            return RedirectToAction(nameof(Index));
        }

        var sonuc = await _apiAnahtariService.OlusturAsync(KullaniciId, ad);
        if (!sonuc.BasariliMi)
        {
            TempData["Hata"] = sonuc.HataMesaji;
            return RedirectToAction(nameof(Index));
        }

        // Yönlendirme YAPMIYORUZ: anahtar sadece bu cevabın içinde bir kez gösterilir,
        // TempData'ya/çereze bile yazılmaz.
        ViewBag.YeniAnahtar = sonuc.Veri;
        return View(nameof(Index), await _apiAnahtariService.ListeleAsync(KullaniciId));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> IptalEt(int id)
    {
        var sonuc = await _apiAnahtariService.IptalEtAsync(id, KullaniciId);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }
        TempData["Mesaj"] = "Anahtar iptal edildi; artık çalışmaz.";
        return RedirectToAction(nameof(Index));
    }
}
