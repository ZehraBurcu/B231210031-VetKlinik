using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Areas.Admin.Controllers;

// /Admin/Hizmet : ortak hizmet kataloğu (ad, açıklama, gereken uzmanlık)
public class HizmetController : AdminControllerBase
{
    private readonly HizmetService _hizmetService;
    private readonly UzmanlikService _uzmanlikService;
    private readonly IstekSahibiService _istekSahibiService;

    public HizmetController(HizmetService hizmetService, UzmanlikService uzmanlikService, IstekSahibiService istekSahibiService)
    {
        _hizmetService = hizmetService;
        _uzmanlikService = uzmanlikService;
        _istekSahibiService = istekSahibiService;
    }

    // GET /Admin/Hizmet/Sil/5 : önce onay ekranı ("X randevu iptal edilecek, emin misiniz?")
    [HttpGet]
    public async Task<IActionResult> Sil(int id)
    {
        var hizmet = await _hizmetService.GetirAsync(id);
        if (hizmet == null)
        {
            return NotFound();
        }

        return View(new HizmetSilViewModel
        {
            Id = hizmet.Id,
            Ad = hizmet.Ad,
            IptalEdilecekRandevuSayisi = await _hizmetService.IleriTarihliRandevuSayisiAsync(id)
        });
    }

    // POST /Admin/Hizmet/Sil/5 : onaylandıktan sonra pasif yapar (klinikteki kalıbın aynısı)
    [HttpPost]
    [ActionName("Sil")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnayla(int id)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);

        var sonuc = await _hizmetService.PasifYapAsync(id, istekSahibi);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }
        if (!sonuc.BasariliMi)
        {
            TempData["Hata"] = sonuc.HataMesaji;
            return RedirectToAction(nameof(Index));
        }

        TempData["Mesaj"] = sonuc.Veri > 0
            ? $"Hizmet katalogdan kaldırıldı, {sonuc.Veri} ileri tarihli randevu iptal edildi."
            : "Hizmet katalogdan kaldırıldı.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Index()
    {
        return View(await _hizmetService.ListeleAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Ekle()
    {
        var form = new HizmetFormViewModel();
        await SecenekleriDoldurAsync(form);
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(HizmetFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _hizmetService.EkleAsync(form.Ad, form.Aciklama, form.GerekenUzmanlikId);
            if (sonuc.BasariliMi)
            {
                TempData["Mesaj"] = $"\"{sonuc.Veri!.Ad}\" hizmeti eklendi.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        // Hata varsa formu tekrar göster (açılır liste seçenekleri formdan gelmediği için yeniden doldurulur)
        await SecenekleriDoldurAsync(form);
        return View(form);
    }

    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var hizmet = await _hizmetService.GetirAsync(id);
        if (hizmet == null)
        {
            return NotFound();
        }

        var form = new HizmetFormViewModel
        {
            Id = hizmet.Id,
            Ad = hizmet.Ad,
            Aciklama = hizmet.Aciklama,
            GerekenUzmanlikId = hizmet.GerekenUzmanlikId
        };
        await SecenekleriDoldurAsync(form);
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, HizmetFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _hizmetService.GuncelleAsync(id, form.Ad, form.Aciklama, form.GerekenUzmanlikId);
            if (sonuc.BulunamadiMi)
            {
                return NotFound();
            }
            if (sonuc.BasariliMi)
            {
                TempData["Mesaj"] = "Hizmet güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        await SecenekleriDoldurAsync(form);
        return View(form);
    }

    // Uzmanlık açılır listesini doldurur
    private async Task SecenekleriDoldurAsync(HizmetFormViewModel form)
    {
        var uzmanliklar = await _uzmanlikService.ListeleAsync();
        form.UzmanlikSecenekleri = uzmanliklar
            .Select(u => new SelectListItem(u.Ad, u.Id.ToString()))
            .ToList();
    }
}
