using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Data;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

// /Hayvan : Üye için "Hayvanlarım", hekim için "Hastalar" (kliniğinde randevusu olan hayvanlar).
// Kimin neyi göreceğine controller karar vermez; HayvanService IstekSahibi'ne göre karar verir.
[Authorize(Roles = Roller.Uye + "," + Roller.Veteriner)]
public class HayvanController : Controller
{
    private readonly HayvanService _hayvanService;
    private readonly TurService _turService;
    private readonly AsiTakipService _asiTakipService;
    private readonly MuayeneService _muayeneService;
    private readonly IstekSahibiService _istekSahibiService;

    public HayvanController(
        HayvanService hayvanService,
        TurService turService,
        AsiTakipService asiTakipService,
        MuayeneService muayeneService,
        IstekSahibiService istekSahibiService)
    {
        _hayvanService = hayvanService;
        _turService = turService;
        _asiTakipService = asiTakipService;
        _muayeneService = muayeneService;
        _istekSahibiService = istekSahibiService;
    }

    // GET /Hayvan/Detay/5 : bilgiler + aşı geçmişi (+ hekim için aşı ekleme formu)
    public async Task<IActionResult> Detay(int id)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var hayvan = await _hayvanService.GetirAsync(id, istekSahibi);
        if (hayvan == null)
        {
            return NotFound();
        }

        var kayitlar = await _asiTakipService.HayvaninKayitlariAsync(id, istekSahibi);

        var model = new HayvanDetayViewModel
        {
            Hayvan = hayvan,
            AsiKayitlari = kayitlar.Veri ?? new(),
            Muayeneler = await _muayeneService.HayvaninMuayeneleriAsync(id, istekSahibi),
            VeterinerMi = istekSahibi.VeterinerMi,
            BenimVeterinerId = istekSahibi.VeterinerId,
            YeniAsi = new AsiKaydiFormViewModel
            {
                HayvanId = id,
                YapildigiTarih = DateOnly.FromDateTime(DateTime.Today)
            }
        };

        if (istekSahibi.VeterinerMi)
        {
            model.UygunAsilar = await _asiTakipService.UygunAsilarAsync(hayvan.TurId);
        }

        return View(model);
    }

    // GET /Hayvan
    public async Task<IActionResult> Index()
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        ViewBag.VeterinerMi = istekSahibi.VeterinerMi;
        return View(await _hayvanService.ListeleAsync(istekSahibi));
    }

    // =============================================================
    // EKLE (üye kendi hayvanını; hekim kayıtlı bir üyenin hayvanını)
    // =============================================================

    [HttpGet]
    public async Task<IActionResult> Ekle()
    {
        var form = new HayvanFormViewModel { VeterinerMi = User.IsInRole(Roller.Veteriner) };
        form.TurSecenekleri = await TurSecenekleriAsync();
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(HayvanFormViewModel form)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);

        if (ModelState.IsValid)
        {
            var sonuc = await _hayvanService.EkleAsync(
                istekSahibi, form.SahipEposta,
                form.Ad, form.TurId, form.Irk, form.DogumTarihi!.Value, form.Kilo!.Value);

            if (sonuc.BasariliMi)
            {
                if (istekSahibi.VeterinerMi)
                {
                    // Karar: hekimin kaydettiği hayvan randevu verilince "Hastalar"da görünür.
                    // Bu yüzden hekimi doğrudan randevu verme sayfasına yönlendiriyoruz.
                    TempData["Mesaj"] = $"{form.Ad}, {form.SahipEposta} adına kaydedildi. Şimdi randevusunu verin.";
                    return RedirectToAction("RandevuVer", "Takvim",
                        new { sahipEposta = form.SahipEposta, hayvanId = sonuc.Veri!.Id });
                }

                TempData["Mesaj"] = $"{form.Ad} eklendi.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        form.VeterinerMi = istekSahibi.VeterinerMi;
        form.TurSecenekleri = await TurSecenekleriAsync();
        return View(form);
    }

    // =============================================================
    // DÜZENLE (sahibi veya kliniğinde randevusu olan hekim)
    // =============================================================

    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var hayvan = await _hayvanService.GetirAsync(id, istekSahibi);
        if (hayvan == null)
        {
            // Başkasının hayvanı da buraya düşer: "yok" deriz
            return NotFound();
        }

        var form = new HayvanFormViewModel
        {
            Id = hayvan.Id,
            Ad = hayvan.Ad,
            TurId = hayvan.TurId,
            Irk = hayvan.Irk,
            DogumTarihi = hayvan.DogumTarihi,
            Kilo = hayvan.Kilo
        };
        form.TurSecenekleri = await TurSecenekleriAsync();
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, HayvanFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var istekSahibi = await _istekSahibiService.OlusturAsync(User);
            var sonuc = await _hayvanService.GuncelleAsync(
                id, istekSahibi, form.Ad, form.TurId, form.Irk, form.DogumTarihi!.Value, form.Kilo!.Value);

            if (sonuc.BulunamadiMi)
            {
                return NotFound();
            }
            if (sonuc.BasariliMi)
            {
                TempData["Mesaj"] = "Hayvan bilgileri güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        form.TurSecenekleri = await TurSecenekleriAsync();
        return View(form);
    }

    // =============================================================
    // FOTOĞRAF (sadece sahibi, Detay sayfasındaki formdan)
    // =============================================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Uye)]
    public async Task<IActionResult> Fotograf(int id, IFormFile? fotograf)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var sonuc = await _hayvanService.FotografKaydetAsync(id, istekSahibi, fotograf);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        if (sonuc.BasariliMi)
        {
            TempData["Mesaj"] = "Fotoğraf güncellendi.";
        }
        else
        {
            TempData["Hata"] = sonuc.HataMesaji;
        }
        return RedirectToAction(nameof(Detay), new { id });
    }

    // =============================================================
    // KALDIR (sadece sahibi)
    // =============================================================

    [HttpGet]
    [Authorize(Roles = Roller.Uye)]
    public async Task<IActionResult> Sil(int id)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var hayvan = await _hayvanService.GetirAsync(id, istekSahibi);
        if (hayvan == null)
        {
            return NotFound();
        }

        var model = new HayvanSilViewModel
        {
            Id = hayvan.Id,
            Ad = hayvan.Ad,
            IptalEdilecekRandevuSayisi = await _hayvanService.IleriTarihliRandevuSayisiAsync(id)
        };
        return View(model);
    }

    [HttpPost]
    [ActionName("Sil")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Uye)]
    public async Task<IActionResult> SilOnayla(int id)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var sonuc = await _hayvanService.PasifYapAsync(id, istekSahibi);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        if (sonuc.BasariliMi)
        {
            TempData["Mesaj"] = sonuc.Veri > 0
                ? $"Kayıt kaldırıldı, {sonuc.Veri} ileri tarihli randevu iptal edildi."
                : "Kayıt kaldırıldı.";
        }
        else
        {
            TempData["Hata"] = sonuc.HataMesaji;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<List<SelectListItem>> TurSecenekleriAsync()
    {
        var turler = await _turService.ListeleAsync();
        return turler.Select(t => new SelectListItem(t.Ad, t.Id.ToString())).ToList();
    }
}
