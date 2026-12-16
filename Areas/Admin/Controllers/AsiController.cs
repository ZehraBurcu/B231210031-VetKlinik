using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Areas.Admin.Controllers;

// /Admin/Asi : aşı kataloğu (ad, tekrar aralığı, uygulandığı türler)
public class AsiController : AdminControllerBase
{
    private readonly AsiService _asiService;
    private readonly TurService _turService;

    public AsiController(AsiService asiService, TurService turService)
    {
        _asiService = asiService;
        _turService = turService;
    }

    public async Task<IActionResult> Index()
    {
        return View(await _asiService.ListeleAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Ekle()
    {
        var form = new AsiFormViewModel();
        form.TurSecenekleri = await TurSecenekleriAsync();
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(AsiFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _asiService.EkleAsync(form.Ad, form.TekrarAraligiGun, form.TurIdleri);
            if (sonuc.BasariliMi)
            {
                TempData["Mesaj"] = $"\"{sonuc.Veri!.Ad}\" aşısı eklendi.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        form.TurSecenekleri = await TurSecenekleriAsync();
        return View(form);
    }

    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var asi = await _asiService.GetirAsync(id);
        if (asi == null)
        {
            return NotFound();
        }

        var form = new AsiFormViewModel
        {
            Id = asi.Id,
            Ad = asi.Ad,
            TekrarAraligiGun = asi.TekrarAraligiGun,
            TurIdleri = asi.Turler.Select(t => t.Id).ToList()
        };
        form.TurSecenekleri = await TurSecenekleriAsync();
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, AsiFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _asiService.GuncelleAsync(id, form.Ad, form.TekrarAraligiGun, form.TurIdleri);
            if (sonuc.BulunamadiMi)
            {
                return NotFound();
            }
            if (sonuc.BasariliMi)
            {
                TempData["Mesaj"] = "Aşı güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        form.TurSecenekleri = await TurSecenekleriAsync();
        return View(form);
    }

    private async Task<List<SelectListItem>> TurSecenekleriAsync()
    {
        var turler = await _turService.ListeleAsync();
        return turler.Select(t => new SelectListItem(t.Ad, t.Id.ToString())).ToList();
    }
}
