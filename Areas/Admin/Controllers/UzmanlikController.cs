using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Services;

namespace VetKlinik.Areas.Admin.Controllers;

// /Admin/Uzmanlik : uzmanlık listesi ve ekleme (tek sayfa)
public class UzmanlikController : AdminControllerBase
{
    private readonly UzmanlikService _uzmanlikService;

    public UzmanlikController(UzmanlikService uzmanlikService)
    {
        _uzmanlikService = uzmanlikService;
    }

    public async Task<IActionResult> Index()
    {
        return View(await _uzmanlikService.ListeleAsync());
    }

    // POST /Admin/Uzmanlik/Ekle
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(
        [Required(ErrorMessage = "Uzmanlık adı zorunludur.")]
        [StringLength(50, ErrorMessage = "En fazla 50 karakter.")]
        string ad)
    {
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;
            return RedirectToAction(nameof(Index));
        }

        var sonuc = await _uzmanlikService.EkleAsync(ad);
        if (sonuc.BasariliMi)
            TempData["Mesaj"] = $"\"{ad.Trim()}\" uzmanlığı eklendi.";
        else
            TempData["Hata"] = sonuc.HataMesaji;

        return RedirectToAction(nameof(Index));
    }
}
