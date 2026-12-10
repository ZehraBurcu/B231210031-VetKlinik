using System.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

public class HomeController : Controller
{
    private readonly MusaitlikService _musaitlikService;
    private readonly RandevuAlmaService _randevuAlmaService;
    private readonly AsiTakipService _asiTakipService;
    private readonly IstekSahibiService _istekSahibiService;
    private readonly UserManager<Kullanici> _kullaniciYoneticisi;

    public HomeController(
        MusaitlikService musaitlikService,
        RandevuAlmaService randevuAlmaService,
        AsiTakipService asiTakipService,
        IstekSahibiService istekSahibiService,
        UserManager<Kullanici> kullaniciYoneticisi)
    {
        _musaitlikService = musaitlikService;
        _randevuAlmaService = randevuAlmaService;
        _asiTakipService = asiTakipService;
        _istekSahibiService = istekSahibiService;
        _kullaniciYoneticisi = kullaniciYoneticisi;
    }

    // Ana sayfa. Her bölüm HAZIR bir servisi çağırır; burada yeni iş kuralı yok.
    public async Task<IActionResult> Index()
    {
        // Admin'in işi panelde: doğrudan Özet'e
        if (User.IsInRole(Roller.Admin))
        {
            return RedirectToAction("Index", "Panel", new { area = "Admin" });
        }

        var model = new AnaSayfaViewModel
        {
            Klinikler = (await _musaitlikService.RandevuyaAcikHizmetlerAsync())
                .GroupBy(kh => kh.Klinik)
                .ToList()
        };

        if (User.Identity?.IsAuthenticated == true)
        {
            var istekSahibi = await _istekSahibiService.OlusturAsync(User);
            model.Ad = (await _kullaniciYoneticisi.GetUserAsync(User))?.Ad;
            var bugun = DateOnly.FromDateTime(DateTime.Today);

            if (istekSahibi.UyeMi)
            {
                // Şu andan sonraki bekleyen/onaylı randevular (en yakın 5)
                model.YaklasanRandevular = (await _randevuAlmaService.AraAsync(istekSahibi, baslangic: bugun))
                    .Where(r => r.Baslangic > DateTime.Now
                        && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi))
                    .Take(5)
                    .ToList();

                model.AsiUyarilari = (await _asiTakipService.AsiTakvimiAsync(istekSahibi))
                    .Where(a => a.Durum != "planli")
                    .ToList();
            }
            else if (istekSahibi.VeterinerMi)
            {
                model.BugunkuRandevular = (await _randevuAlmaService.AraAsync(istekSahibi, baslangic: bugun, bitis: bugun))
                    .Where(r => r.Durum == RandevuDurumu.Onaylandi || r.Durum == RandevuDurumu.Tamamlandi)
                    .ToList();

                model.OnayBekleyenSayisi = (await _randevuAlmaService.AraAsync(istekSahibi, RandevuDurumu.Bekliyor, baslangic: bugun))
                    .Count(r => r.Baslangic > DateTime.Now);
            }
        }

        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
