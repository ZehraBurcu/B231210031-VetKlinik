using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Services;

namespace VetKlinik.Areas.Admin.Controllers;

// /Admin/Tur : hayvan türleri listesi ve ekleme (tek sayfa)
public class TurController : AdminControllerBase
{
    private readonly TurService _turService;

    public TurController(TurService turService)
    {
        _turService = turService;
    }

    public async Task<IActionResult> Index()
    {
        return View(await _turService.ListeleAsync());
    }

    // POST /Admin/Tur/Ekle
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(
        [Required(ErrorMessage = "Tür adı zorunludur.")]
        [StringLength(50, ErrorMessage = "En fazla 50 karakter.")]
        string ad)
    {
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;
            return RedirectToAction(nameof(Index));
        }

        var sonuc = await _turService.EkleAsync(ad);
        if (sonuc.BasariliMi)
            TempData["Mesaj"] = $"\"{ad.Trim()}\" türü eklendi.";
        else
            TempData["Hata"] = sonuc.HataMesaji;

        return RedirectToAction(nameof(Index));
    }
}
