using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Data;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

// /Randevu : hayvan sahibinin randevu alma ve "Randevularım" sayfaları.
// Hekimler ve BosSaatler action'ları JSON döner; sayfadaki jQuery bunları çağırır.
[Authorize(Roles = Roller.Uye)]
public class RandevuController : Controller
{
    private readonly RandevuAlmaService _randevuAlmaService;
    private readonly MusaitlikService _musaitlikService;
    private readonly HayvanService _hayvanService;
    private readonly IstekSahibiService _istekSahibiService;

    public RandevuController(
        RandevuAlmaService randevuAlmaService,
        MusaitlikService musaitlikService,
        HayvanService hayvanService,
        IstekSahibiService istekSahibiService)
    {
        _randevuAlmaService = randevuAlmaService;
        _musaitlikService = musaitlikService;
        _hayvanService = hayvanService;
        _istekSahibiService = istekSahibiService;
    }

    // GET /Randevu : Randevularım
    public async Task<IActionResult> Index()
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        return View(await _randevuAlmaService.SahibininRandevulariAsync(istekSahibi));
    }

    // =============================================================
    // RANDEVU AL
    // =============================================================

    // GET /Randevu/Al?hayvanId=4  (hayvan detayından gelindiyse hayvan seçili gelir)
    [HttpGet]
    public async Task<IActionResult> Al(int hayvanId = 0)
    {
        var form = new RandevuAlViewModel { HayvanId = hayvanId };
        await SecenekleriDoldurAsync(form);
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Al(RandevuAlViewModel form)
    {
        if (ModelState.IsValid)
        {
            var istekSahibi = await _istekSahibiService.OlusturAsync(User);
            var baslangic = form.Gun!.Value.ToDateTime(form.Saat!.Value);

            var sonuc = await _randevuAlmaService.OlusturAsync(
                form.HayvanId, form.KlinikHizmetId, form.VeterinerId, baslangic, istekSahibi);

            if (sonuc.BasariliMi)
            {
                TempData["Mesaj"] = $"Randevu talebiniz alındı ({baslangic:dd.MM.yyyy HH:mm}). Hekim onayı bekleniyor.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        await SecenekleriDoldurAsync(form);
        return View(form);
    }

    // GET /Randevu/Hekimler?klinikHizmetId=1  -> [{ id, ad }]
    [HttpGet]
    public async Task<IActionResult> Hekimler(int klinikHizmetId)
    {
        var hekimler = await _musaitlikService.UygunHekimlerAsync(klinikHizmetId);
        return Json(hekimler.Select(v => new
        {
            id = v.Id,
            ad = $"Dr. {v.Kullanici.Ad} {v.Kullanici.Soyad}"
        }));
    }

    // GET /Randevu/BosSaatler?klinikHizmetId=1&veterinerId=3&gun=2026-12-21
    //   -> { basarili, hata, saatler: ["09:00", "09:15", ...] }
    [HttpGet]
    public async Task<IActionResult> BosSaatler(int klinikHizmetId, int veterinerId, DateOnly gun)
    {
        var sonuc = await _musaitlikService.BosSaatlerAsync(klinikHizmetId, veterinerId, gun);
        return Json(new
        {
            basarili = sonuc.BasariliMi,
            hata = sonuc.HataMesaji,
            saatler = (sonuc.Veri ?? new()).Select(s => s.ToString("HH:mm"))
        });
    }

    // =============================================================
    // GÜNCELLE (saat değiştir): sadece onay bekleyen ileri tarihli randevu
    // =============================================================

    [HttpGet]
    public async Task<IActionResult> Guncelle(int id)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var randevu = await _randevuAlmaService.GuncellenebilirRandevuAsync(id, istekSahibi);
        if (randevu == null)
        {
            return NotFound();   // başkasının randevusu da buraya düşer
        }

        var form = new RandevuGuncelleViewModel
        {
            RandevuId = randevu.Id,
            Gun = DateOnly.FromDateTime(randevu.Baslangic)
        };
        GuncelleBilgileriniDoldur(form, randevu);
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Guncelle(int id, RandevuGuncelleViewModel form)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var randevu = await _randevuAlmaService.GuncellenebilirRandevuAsync(id, istekSahibi);
        if (randevu == null)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            var yeniBaslangic = form.Gun!.Value.ToDateTime(form.Saat!.Value);
            var sonuc = await _randevuAlmaService.GuncelleAsync(id, yeniBaslangic, istekSahibi);
            if (sonuc.BasariliMi)
            {
                TempData["Mesaj"] = $"Randevu saati {yeniBaslangic:dd.MM.yyyy HH:mm} olarak değiştirildi. Hekim onayı bekleniyor.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        GuncelleBilgileriniDoldur(form, randevu);
        return View(form);
    }

    // GET /Randevu/GuncelleSaatleri?id=17&gun=2026-12-28 : saati değişecek randevu için boş saatler.
    // Randevunun kendi eski yeri de boş sayılır. Başkasının randevusu verilirse liste boş döner.
    [HttpGet]
    public async Task<IActionResult> GuncelleSaatleri(int id, DateOnly gun)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var randevu = await _randevuAlmaService.GuncellenebilirRandevuAsync(id, istekSahibi);
        if (randevu == null)
        {
            return Json(new { basarili = false, hata = "Randevu bulunamadı.", saatler = Array.Empty<string>() });
        }

        var sonuc = await _musaitlikService.BosSaatlerAsync(randevu.KlinikHizmetId, randevu.VeterinerId, gun, haricRandevuId: randevu.Id);
        return Json(new
        {
            basarili = sonuc.BasariliMi,
            hata = sonuc.HataMesaji,
            saatler = (sonuc.Veri ?? new()).Select(s => s.ToString("HH:mm"))
        });
    }

    private static void GuncelleBilgileriniDoldur(RandevuGuncelleViewModel form, Models.Randevu randevu)
    {
        form.RandevuId = randevu.Id;
        form.MevcutBaslangic = randevu.Baslangic;
        form.Ozet = $"{randevu.Hayvan.Ad} · {randevu.KlinikHizmet.Klinik.Ad} · {randevu.KlinikHizmet.Hizmet.Ad} · " +
                    $"Dr. {randevu.Veteriner.Kullanici.Ad} {randevu.Veteriner.Kullanici.Soyad}";
    }

    // =============================================================
    // İPTAL
    // =============================================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> IptalEt(int id)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var sonuc = await _randevuAlmaService.SahibiIptalEtAsync(id, istekSahibi);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        if (sonuc.BasariliMi)
            TempData["Mesaj"] = "Randevu iptal edildi.";
        else
            TempData["Hata"] = sonuc.HataMesaji;

        return RedirectToAction(nameof(Index));
    }

    private async Task SecenekleriDoldurAsync(RandevuAlViewModel form)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);

        var hayvanlar = await _hayvanService.ListeleAsync(istekSahibi);
        form.HayvanSecenekleri = hayvanlar
            .Select(h => new SelectListItem($"{h.Ad} ({h.Tur.Ad})", h.Id.ToString()))
            .ToList();

        // Açılır listede kliniğe göre gruplu: "Patiköy" altında "Aşı - 20 dk - 350 ₺"
        var hizmetler = await _musaitlikService.RandevuyaAcikHizmetlerAsync();
        var gruplar = new Dictionary<int, SelectListGroup>();
        foreach (var kh in hizmetler)
        {
            if (!gruplar.ContainsKey(kh.KlinikId))
            {
                gruplar[kh.KlinikId] = new SelectListGroup { Name = kh.Klinik.Ad };
            }

            form.HizmetSecenekleri.Add(new SelectListItem
            {
                Value = kh.Id.ToString(),
                Text = $"{kh.Hizmet.Ad} - {kh.SureDakika} dk - {kh.Ucret:0.00} ₺",
                Group = gruplar[kh.KlinikId]
            });
        }
    }
}
