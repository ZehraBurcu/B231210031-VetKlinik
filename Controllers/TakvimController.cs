using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Data;
using VetKlinik.ViewModels;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

// /Takvim : hekimin kendi randevuları. Bekleyenleri onaylar / reddeder.
// "Sadece kendi randevusu" kuralı RandevuOnayService içinde (karar a).
[Authorize(Roles = Roller.Veteriner)]
public class TakvimController : Controller
{
    private readonly RandevuOnayService _randevuOnayService;
    private readonly RandevuAlmaService _randevuAlmaService;
    private readonly MusaitlikService _musaitlikService;
    private readonly HayvanService _hayvanService;
    private readonly MuayeneService _muayeneService;
    private readonly IstekSahibiService _istekSahibiService;

    public TakvimController(
        RandevuOnayService randevuOnayService,
        RandevuAlmaService randevuAlmaService,
        MusaitlikService musaitlikService,
        HayvanService hayvanService,
        MuayeneService muayeneService,
        IstekSahibiService istekSahibiService)
    {
        _randevuOnayService = randevuOnayService;
        _randevuAlmaService = randevuAlmaService;
        _musaitlikService = musaitlikService;
        _hayvanService = hayvanService;
        _muayeneService = muayeneService;
        _istekSahibiService = istekSahibiService;
    }

    // =============================================================
    // MUAYENE NOTU (kaydedince randevu "Tamamlandı" olur)
    // =============================================================

    // GET /Takvim/Muayene/12
    [HttpGet]
    public async Task<IActionResult> Muayene(int id)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var kontrol = await _muayeneService.NotYazilabilirMiAsync(id, istekSahibi);
        if (kontrol.BulunamadiMi)
        {
            return NotFound();
        }
        if (!kontrol.BasariliMi)
        {
            TempData["Hata"] = kontrol.HataMesaji;
            return RedirectToAction(nameof(Index));
        }

        var form = new MuayeneNotuViewModel { RandevuId = id };
        OzetiDoldur(form, kontrol.Veri!);
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Muayene(int id, MuayeneNotuViewModel form)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);

        if (ModelState.IsValid)
        {
            var sonuc = await _muayeneService.KaydetAsync(
                id, form.Bulgular, form.Teshis, form.Tedavi, form.OlculenKilo, istekSahibi);
            if (sonuc.BulunamadiMi)
            {
                return NotFound();
            }
            if (sonuc.BasariliMi)
            {
                TempData["Mesaj"] = "Muayene notu kaydedildi, randevu tamamlandı.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        // Hata: başlık bilgilerini tekrar doldur
        var kontrol = await _muayeneService.NotYazilabilirMiAsync(id, istekSahibi);
        if (kontrol.BasariliMi)
        {
            OzetiDoldur(form, kontrol.Veri!);
        }
        return View(form);
    }

    private static void OzetiDoldur(MuayeneNotuViewModel form, Randevu randevu)
    {
        form.Ozet = $"{randevu.Hayvan.Ad} ({randevu.Hayvan.Tur.Ad}) - {randevu.KlinikHizmet.Hizmet.Ad} - {randevu.Baslangic:dd.MM.yyyy HH:mm}";
        form.MevcutKilo = randevu.Hayvan.Kilo;
    }

    // =============================================================
    // RANDEVU VER (hekim kendi takvimine, doğrudan onaylı)
    // =============================================================

    // GET /Takvim/RandevuVer?sahipEposta=...&hayvanId=...
    // (Hasta kaydından sonra bu iki bilgi dolu gelir.)
    [HttpGet]
    public async Task<IActionResult> RandevuVer(string? sahipEposta, int hayvanId = 0)
    {
        var form = new HekimRandevuViewModel { SahipEposta = sahipEposta, HayvanId = hayvanId };
        await SecenekleriDoldurAsync(form);
        ModelState.Clear(); // ilk açılışta "zorunlu alan" uyarıları görünmesin
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RandevuVer(HekimRandevuViewModel form)
    {
        if (ModelState.IsValid)
        {
            var istekSahibi = await _istekSahibiService.OlusturAsync(User);
            var baslangic = form.Gun!.Value.ToDateTime(form.Saat!.Value);

            var sonuc = await _randevuAlmaService.HekimOlusturAsync(
                form.SahipEposta, form.HayvanId, form.KlinikHizmetId, baslangic, istekSahibi);

            if (sonuc.BasariliMi)
            {
                TempData["Mesaj"] = $"Randevu verildi ve onaylandı ({baslangic:dd.MM.yyyy HH:mm}).";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", sonuc.HataMesaji!);
        }

        await SecenekleriDoldurAsync(form);
        return View(form);
    }

    // GET /Takvim/BosSaatler?klinikHizmetId=2&gun=2026-12-21  (hekim = giriş yapan hekim)
    [HttpGet]
    public async Task<IActionResult> BosSaatler(int klinikHizmetId, DateOnly gun)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var sonuc = await _musaitlikService.BosSaatlerAsync(klinikHizmetId, istekSahibi.VeterinerId!.Value, gun);
        return Json(new
        {
            basarili = sonuc.BasariliMi,
            hata = sonuc.HataMesaji,
            saatler = (sonuc.Veri ?? new()).Select(s => s.ToString("HH:mm"))
        });
    }

    private async Task SecenekleriDoldurAsync(HekimRandevuViewModel form)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);

        var hizmetler = await _musaitlikService.HekiminHizmetleriAsync(istekSahibi.VeterinerId!.Value);
        form.HizmetSecenekleri = hizmetler
            .Select(kh => new SelectListItem($"{kh.Hizmet.Ad} - {kh.SureDakika} dk - {kh.Ucret:0.00} ₺", kh.Id.ToString()))
            .ToList();

        if (!string.IsNullOrWhiteSpace(form.SahipEposta))
        {
            var hayvanlar = await _hayvanService.SahibinHayvanlariAsync(form.SahipEposta, istekSahibi);
            if (hayvanlar.BasariliMi)
            {
                form.HayvanSecenekleri = hayvanlar.Veri!
                    .Select(h => new SelectListItem($"{h.Ad} ({h.Tur.Ad})", h.Id.ToString()))
                    .ToList();
            }
            else
            {
                form.SahipHatasi = hayvanlar.HataMesaji;
            }
        }
    }

    // GET /Takvim
    public async Task<IActionResult> Index()
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var randevular = await _randevuOnayService.ListeleAsync(istekSahibi);

        // Üstte onay bekleyenler, altta diğerleri (zaman sırasıyla)
        ViewBag.Bekleyenler = randevular.Where(r => r.Durum == RandevuDurumu.Bekliyor).ToList();
        ViewBag.Digerleri = randevular.Where(r => r.Durum != RandevuDurumu.Bekliyor).ToList();
        return View();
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
