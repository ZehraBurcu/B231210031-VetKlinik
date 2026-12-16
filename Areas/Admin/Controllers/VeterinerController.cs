using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Areas.Admin.Controllers;

// /Admin/Veteriner : hekim listesi, ekleme (hesap açma dahil), düzenleme,
// detay (çalışma saatleri + izinler) ve kaldırma.
public class VeterinerController : AdminControllerBase
{
    private readonly VeterinerService _veterinerService;
    private readonly KlinikService _klinikService;
    private readonly UzmanlikService _uzmanlikService;
    private readonly CalismaSaatiService _calismaSaatiService;
    private readonly KapaliGunService _kapaliGunService;
    private readonly IstekSahibiService _istekSahibiService;

    public VeterinerController(
        VeterinerService veterinerService,
        KlinikService klinikService,
        UzmanlikService uzmanlikService,
        CalismaSaatiService calismaSaatiService,
        KapaliGunService kapaliGunService,
        IstekSahibiService istekSahibiService)
    {
        _veterinerService = veterinerService;
        _klinikService = klinikService;
        _uzmanlikService = uzmanlikService;
        _calismaSaatiService = calismaSaatiService;
        _kapaliGunService = kapaliGunService;
        _istekSahibiService = istekSahibiService;
    }

    // GET /Admin/Veteriner
    public async Task<IActionResult> Index()
    {
        return View(await _veterinerService.ListeleAsync());
    }

    // =============================================================
    // EKLE (hesap + veteriner kaydı tek işlemde)
    // =============================================================

    [HttpGet]
    public async Task<IActionResult> Ekle()
    {
        var form = new VeterinerEkleViewModel();
        await EkleSecenekleriniDoldurAsync(form);
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(VeterinerEkleViewModel form)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _veterinerService.EkleAsync(
                form.Ad, form.Soyad, form.Eposta, form.GeciciSifre, form.KlinikId, form.UzmanlikIdleri);

            if (sonuc.BasariliMi)
            {
                TempData["Mesaj"] = $"Dr. {form.Ad} {form.Soyad} eklendi. Şimdi çalışma saatlerini girin.";
                return RedirectToAction(nameof(Detay), new { id = sonuc.Veri!.Id });
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        await EkleSecenekleriniDoldurAsync(form);
        return View(form);
    }

    // =============================================================
    // DÜZENLE (ad, soyad, uzmanlıklar)
    // =============================================================

    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var veteriner = await _veterinerService.GetirAsync(id);
        if (veteriner == null)
        {
            return NotFound();
        }

        var form = new VeterinerDuzenleViewModel
        {
            Id = veteriner.Id,
            Ad = veteriner.Kullanici.Ad,
            Soyad = veteriner.Kullanici.Soyad,
            Eposta = veteriner.Kullanici.Email ?? "",
            KlinikAdi = veteriner.Klinik.Ad,
            UzmanlikIdleri = veteriner.Uzmanliklar.Select(u => u.Id).ToList()
        };
        form.UzmanlikSecenekleri = await UzmanlikSecenekleriAsync();
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, VeterinerDuzenleViewModel form)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _veterinerService.GuncelleAsync(id, form.Ad, form.Soyad, form.UzmanlikIdleri);
            if (sonuc.BulunamadiMi)
            {
                return NotFound();
            }
            if (sonuc.BasariliMi)
            {
                TempData["Mesaj"] = "Hekim bilgileri güncellendi.";
                return RedirectToAction(nameof(Detay), new { id });
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        form.UzmanlikSecenekleri = await UzmanlikSecenekleriAsync();
        return View(form);
    }

    // =============================================================
    // DETAY (bilgiler + çalışma saatleri + izinler)
    // =============================================================

    [HttpGet]
    public async Task<IActionResult> Detay(int id)
    {
        var veteriner = await _veterinerService.GetirAsync(id);
        if (veteriner == null)
        {
            return NotFound();
        }

        var model = new VeterinerDetayViewModel
        {
            Veteriner = veteriner,
            CalismaSaatleri = await _calismaSaatiService.VeterinerSaatleriAsync(id),
            YeniSaat = new CalismaSaatiEkleViewModel { SahipId = id },
            KlinikSaatleri = await _calismaSaatiService.KlinikSaatleriAsync(veteriner.KlinikId),
            KapaliGunler = await _kapaliGunService.VeterinerKapaliGunleriAsync(id),
            YeniKapaliGun = new KapaliGunEkleViewModel { SahipId = id }
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaatEkle([Bind(Prefix = "YeniSaat")] CalismaSaatiEkleViewModel form)
    {
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = IlkHata();
            return RedirectToAction(nameof(Detay), new { id = form.SahipId });
        }

        // Kural 5e (kayıt anı) serviste: aralık kliniğin saatleri içinde olmalı
        var sonuc = await _calismaSaatiService.VeterinerSaatiEkleAsync(
            form.SahipId, form.Gun, form.Baslangic!.Value, form.Bitis!.Value);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        if (sonuc.BasariliMi)
            TempData["Mesaj"] = "Çalışma aralığı eklendi.";
        else
            TempData["Hata"] = sonuc.HataMesaji;

        return RedirectToAction(nameof(Detay), new { id = form.SahipId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaatSil(int saatId, int veterinerId)
    {
        var sonuc = await _calismaSaatiService.SilAsync(saatId);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        TempData["Mesaj"] = "Çalışma aralığı silindi.";
        return RedirectToAction(nameof(Detay), new { id = veterinerId });
    }

    // İzin ekleme: klinik tatiliyle aynı iki adımlı akış (önce onay, sonra iptal + ekleme)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> KapaliGunEkle([Bind(Prefix = "YeniKapaliGun")] KapaliGunEkleViewModel form)
    {
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = IlkHata();
            return RedirectToAction(nameof(Detay), new { id = form.SahipId });
        }

        var baslangic = form.BaslangicTarihi!.Value;
        var bitis = form.BitisTarihi!.Value;

        if (!form.Onaylandi)
        {
            int sayi = await _kapaliGunService.VeterinerIcinEtkilenecekSayiAsync(form.SahipId, baslangic, bitis);
            if (sayi > 0)
            {
                var veteriner = await _veterinerService.GetirAsync(form.SahipId);
                if (veteriner == null)
                {
                    return NotFound();
                }

                form.EtkilenecekRandevuSayisi = sayi;
                form.SahipAdi = $"Dr. {veteriner.Kullanici.Ad} {veteriner.Kullanici.Soyad}";
                form.GeriDonusController = "Veteriner";
                return View("KapaliGunOnay", form);
            }
        }

        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var sonuc = await _kapaliGunService.VeterinerIcinEkleAsync(
            form.SahipId, baslangic, bitis, form.Aciklama, istekSahibi);

        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        if (sonuc.BasariliMi)
        {
            TempData["Mesaj"] = sonuc.Veri > 0
                ? $"İzin eklendi, {sonuc.Veri} randevu iptal edildi."
                : "İzin eklendi.";
        }
        else
        {
            TempData["Hata"] = sonuc.HataMesaji;
        }

        return RedirectToAction(nameof(Detay), new { id = form.SahipId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> KapaliGunSil(int kapaliGunId, int veterinerId)
    {
        var sonuc = await _kapaliGunService.SilAsync(kapaliGunId);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        TempData["Mesaj"] = "İzin silindi.";
        return RedirectToAction(nameof(Detay), new { id = veterinerId });
    }

    // =============================================================
    // KALDIR (pasif yap + ileri tarihli randevuları iptal et + hesabı kilitle)
    // =============================================================

    [HttpGet]
    public async Task<IActionResult> Sil(int id)
    {
        var veteriner = await _veterinerService.GetirAsync(id);
        if (veteriner == null)
        {
            return NotFound();
        }

        var model = new VeterinerSilViewModel
        {
            Id = veteriner.Id,
            AdSoyad = $"{veteriner.Kullanici.Ad} {veteriner.Kullanici.Soyad}",
            IptalEdilecekRandevuSayisi = await _veterinerService.IleriTarihliRandevuSayisiAsync(id)
        };
        return View(model);
    }

    [HttpPost]
    [ActionName("Sil")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnayla(int id)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);

        var sonuc = await _veterinerService.PasifYapAsync(id, istekSahibi);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        if (sonuc.BasariliMi)
        {
            TempData["Mesaj"] = sonuc.Veri > 0
                ? $"Hekim kaldırıldı, {sonuc.Veri} ileri tarihli randevu iptal edildi."
                : "Hekim kaldırıldı.";
        }
        else
        {
            TempData["Hata"] = sonuc.HataMesaji;
        }

        return RedirectToAction(nameof(Index));
    }

    // =============================================================
    // YARDIMCILAR
    // =============================================================

    private async Task EkleSecenekleriniDoldurAsync(VeterinerEkleViewModel form)
    {
        var klinikler = await _klinikService.ListeleAsync();
        form.KlinikSecenekleri = klinikler
            .Select(k => new SelectListItem(k.Ad, k.Id.ToString()))
            .ToList();
        form.UzmanlikSecenekleri = await UzmanlikSecenekleriAsync();
    }

    private async Task<List<SelectListItem>> UzmanlikSecenekleriAsync()
    {
        var uzmanliklar = await _uzmanlikService.ListeleAsync();
        return uzmanliklar
            .Select(u => new SelectListItem(u.Ad, u.Id.ToString()))
            .ToList();
    }

    private string IlkHata()
    {
        return ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .FirstOrDefault() ?? "Form geçersiz.";
    }
}
