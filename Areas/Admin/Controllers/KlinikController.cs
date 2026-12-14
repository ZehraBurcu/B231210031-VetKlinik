using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Areas.Admin.Controllers;

// /Admin/Klinik : klinik listeleme, ekleme, düzenleme.
// Controller iş kuralı YAZMAZ: formu alır, servise verir, sonucu ekrana yansıtır.
public class KlinikController : AdminControllerBase
{
    private readonly KlinikService _klinikService;
    private readonly HizmetService _hizmetService;
    private readonly CalismaSaatiService _calismaSaatiService;
    private readonly KapaliGunService _kapaliGunService;
    private readonly IstekSahibiService _istekSahibiService;

    public KlinikController(
        KlinikService klinikService,
        HizmetService hizmetService,
        CalismaSaatiService calismaSaatiService,
        KapaliGunService kapaliGunService,
        IstekSahibiService istekSahibiService)
    {
        _klinikService = klinikService;
        _hizmetService = hizmetService;
        _calismaSaatiService = calismaSaatiService;
        _kapaliGunService = kapaliGunService;
        _istekSahibiService = istekSahibiService;
    }

    // GET /Admin/Klinik
    public async Task<IActionResult> Index()
    {
        var klinikler = await _klinikService.ListeleAsync();
        return View(klinikler);
    }

    // GET /Admin/Klinik/Ekle
    [HttpGet]
    public IActionResult Ekle()
    {
        return View(new KlinikFormViewModel());
    }

    // POST /Admin/Klinik/Ekle
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(KlinikFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return View(form);
        }

        var sonuc = await _klinikService.EkleAsync(form.Ad, form.Adres, form.Telefon);
        if (!sonuc.BasariliMi)
        {
            ModelState.AddModelError("", sonuc.HataMesaji!);
            return View(form);
        }

        TempData["Mesaj"] = $"\"{sonuc.Veri!.Ad}\" kliniği eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET /Admin/Klinik/Duzenle/5
    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var klinik = await _klinikService.GetirAsync(id);
        if (klinik == null)
        {
            return NotFound();
        }

        var form = new KlinikFormViewModel
        {
            Id = klinik.Id,
            Ad = klinik.Ad,
            Adres = klinik.Adres,
            Telefon = klinik.Telefon
        };
        return View(form);
    }

    // POST /Admin/Klinik/Duzenle/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, KlinikFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return View(form);
        }

        var sonuc = await _klinikService.GuncelleAsync(id, form.Ad, form.Adres, form.Telefon);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }
        if (!sonuc.BasariliMi)
        {
            ModelState.AddModelError("", sonuc.HataMesaji!);
            return View(form);
        }

        TempData["Mesaj"] = "Klinik güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET /Admin/Klinik/Sil/5 : önce onay ekranı ("X randevu iptal edilecek, emin misiniz?")
    [HttpGet]
    public async Task<IActionResult> Sil(int id)
    {
        var klinik = await _klinikService.GetirAsync(id);
        if (klinik == null)
        {
            return NotFound();
        }

        var model = new KlinikSilViewModel
        {
            Id = klinik.Id,
            Ad = klinik.Ad,
            IptalEdilecekRandevuSayisi = await _klinikService.IleriTarihliRandevuSayisiAsync(id)
        };
        return View(model);
    }

    // POST /Admin/Klinik/Sil/5 : onaylandıktan sonra pasif yapar.
    // ActionName("Sil"): GET ve POST metotlarının parametreleri aynı olduğu için
    // C# iki metoda aynı adı veremez; adres yine /Sil olur.
    [HttpPost]
    [ActionName("Sil")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnayla(int id)
    {
        // Durum geçmişine "kim iptal etti" yazılabilmesi için işlemi yapan kişi
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);

        var sonuc = await _klinikService.PasifYapAsync(id, istekSahibi);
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
            ? $"Klinik kaldırıldı, {sonuc.Veri} ileri tarihli randevu iptal edildi."
            : "Klinik kaldırıldı.";
        return RedirectToAction(nameof(Index));
    }

    // =============================================================
    // KLİNİK DETAY SAYFASI: Bilgiler + Hizmetler
    // =============================================================

    // GET /Admin/Klinik/Detay/5
    [HttpGet]
    public async Task<IActionResult> Detay(int id)
    {
        var klinik = await _klinikService.DetayGetirAsync(id);
        if (klinik == null)
        {
            return NotFound();
        }

        // Açılır listede sadece klinikte henüz olmayan hizmetler görünsün
        var mevcutHizmetIdleri = klinik.Hizmetler.Select(kh => kh.HizmetId).ToList();
        var tumHizmetler = await _hizmetService.ListeleAsync();

        var model = new KlinikDetayViewModel
        {
            Klinik = klinik,
            YeniHizmet = new KlinikHizmetEkleViewModel { KlinikId = id },
            CalismaSaatleri = await _calismaSaatiService.KlinikSaatleriAsync(id),
            YeniSaat = new CalismaSaatiEkleViewModel { SahipId = id },
            KapaliGunler = await _kapaliGunService.KlinikKapaliGunleriAsync(id),
            YeniKapaliGun = new KapaliGunEkleViewModel { SahipId = id },
            EklenebilirHizmetler = tumHizmetler
                .Where(h => !mevcutHizmetIdleri.Contains(h.Id))
                .Select(h => new SelectListItem(h.Ad, h.Id.ToString()))
                .ToList()
        };
        return View(model);
    }

    // POST /Admin/Klinik/HizmetEkle
    // Detay sayfası birkaç formdan oluştuğu için hata olursa sayfayı yeniden çizmek yerine
    // hatayı TempData ile taşıyıp detay sayfasına geri dönüyoruz.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HizmetEkle([Bind(Prefix = "YeniHizmet")] KlinikHizmetEkleViewModel form)
    {
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = IlkHata();
            return RedirectToAction(nameof(Detay), new { id = form.KlinikId });
        }

        var sonuc = await _klinikService.HizmetEkleAsync(form.KlinikId, form.HizmetId, form.SureDakika, form.Ucret);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        if (sonuc.BasariliMi)
            TempData["Mesaj"] = "Hizmet kliniğe eklendi.";
        else
            TempData["Hata"] = sonuc.HataMesaji;

        return RedirectToAction(nameof(Detay), new { id = form.KlinikId });
    }

    // POST /Admin/Klinik/HizmetGuncelle
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HizmetGuncelle(KlinikHizmetGuncelleViewModel form)
    {
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = IlkHata();
            return RedirectToAction(nameof(Detay), new { id = form.KlinikId });
        }

        var sonuc = await _klinikService.HizmetGuncelleAsync(form.KlinikHizmetId, form.SureDakika, form.Ucret);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        TempData["Mesaj"] = "Süre ve ücret güncellendi. Mevcut randevuların ücreti değişmez.";
        return RedirectToAction(nameof(Detay), new { id = form.KlinikId });
    }

    // POST /Admin/Klinik/HizmetKaldir
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HizmetKaldir(int klinikHizmetId, int klinikId)
    {
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);

        var sonuc = await _klinikService.HizmetKaldirAsync(klinikHizmetId, istekSahibi);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        if (sonuc.BasariliMi)
        {
            TempData["Mesaj"] = sonuc.Veri > 0
                ? $"Hizmet kaldırıldı, {sonuc.Veri} ileri tarihli randevu iptal edildi."
                : "Hizmet kaldırıldı.";
        }
        else
        {
            TempData["Hata"] = sonuc.HataMesaji;
        }

        return RedirectToAction(nameof(Detay), new { id = klinikId });
    }

    // =============================================================
    // ÇALIŞMA SAATLERİ (aralık aralık ekleme / silme)
    // =============================================================

    // POST /Admin/Klinik/SaatEkle
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaatEkle([Bind(Prefix = "YeniSaat")] CalismaSaatiEkleViewModel form)
    {
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = IlkHata();
            return RedirectToAction(nameof(Detay), new { id = form.SahipId });
        }

        var sonuc = await _calismaSaatiService.KlinikSaatiEkleAsync(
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

    // POST /Admin/Klinik/SaatSil
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaatSil(int saatId, int klinikId)
    {
        var sonuc = await _calismaSaatiService.SilAsync(saatId);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        TempData["Mesaj"] = "Çalışma aralığı silindi.";
        return RedirectToAction(nameof(Detay), new { id = klinikId });
    }

    // =============================================================
    // KAPALI GÜNLER (tatiller) - iki adımlı: önce onay, sonra ekleme
    // =============================================================

    // POST /Admin/Klinik/KapaliGunEkle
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

        // 1. adım: o tarihlerde randevu varsa ve henüz onaylanmadıysa onay ekranını göster
        if (!form.Onaylandi)
        {
            int sayi = await _kapaliGunService.KlinikIcinEtkilenecekSayiAsync(form.SahipId, baslangic, bitis);
            if (sayi > 0)
            {
                var klinik = await _klinikService.GetirAsync(form.SahipId);
                if (klinik == null)
                {
                    return NotFound();
                }

                form.EtkilenecekRandevuSayisi = sayi;
                form.SahipAdi = klinik.Ad;
                form.GeriDonusController = "Klinik";
                return View("KapaliGunOnay", form);
            }
        }

        // 2. adım: ekle (varsa randevuları iptal ederek)
        var istekSahibi = await _istekSahibiService.OlusturAsync(User);
        var sonuc = await _kapaliGunService.KlinikIcinEkleAsync(
            form.SahipId, baslangic, bitis, form.Aciklama, istekSahibi);

        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        if (sonuc.BasariliMi)
        {
            TempData["Mesaj"] = sonuc.Veri > 0
                ? $"Kapalı gün eklendi, {sonuc.Veri} randevu iptal edildi."
                : "Kapalı gün eklendi.";
        }
        else
        {
            TempData["Hata"] = sonuc.HataMesaji;
        }

        return RedirectToAction(nameof(Detay), new { id = form.SahipId });
    }

    // POST /Admin/Klinik/KapaliGunSil
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> KapaliGunSil(int kapaliGunId, int klinikId)
    {
        var sonuc = await _kapaliGunService.SilAsync(kapaliGunId);
        if (sonuc.BulunamadiMi)
        {
            return NotFound();
        }

        TempData["Mesaj"] = "Kapalı gün silindi. Bu tarihler yeniden randevuya açıldı.";
        return RedirectToAction(nameof(Detay), new { id = klinikId });
    }

    // ModelState'teki ilk hata mesajı (TempData ile göstermek için)
    private string IlkHata()
    {
        return ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .FirstOrDefault() ?? "Form geçersiz.";
    }
}
