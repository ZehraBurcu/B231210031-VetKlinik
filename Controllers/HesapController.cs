using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

// Kendi yazdığımız giriş / kayıt / çıkış sayfaları.
// Şifre saklama ve oturum (cookie) işlerini Identity'nin hazır sınıfları yapar:
//   UserManager   -> kullanıcı oluşturma, rol ekleme
//   SignInManager -> giriş, çıkış
public class HesapController : Controller
{
    private readonly UserManager<Kullanici> _kullaniciYoneticisi;
    private readonly SignInManager<Kullanici> _girisYoneticisi;

    public HesapController(UserManager<Kullanici> kullaniciYoneticisi, SignInManager<Kullanici> girisYoneticisi)
    {
        _kullaniciYoneticisi = kullaniciYoneticisi;
        _girisYoneticisi = girisYoneticisi;
    }

    // ---------------- GİRİŞ ----------------

    [HttpGet]
    public IActionResult Giris(string? returnUrl = null)
    {
        return View(new GirisViewModel { DonusAdresi = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Giris(GirisViewModel model)
    {
        // Sunucu tarafı doğrulama: tarayıcı kontrolü atlanmış olsa bile burada yakalanır
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // Kullanıcı adı olarak e-postayı kullanıyoruz.
        // lockoutOnFailure: true -> çok sayıda yanlış şifrede hesap geçici olarak kilitlenir
        var sonuc = await _girisYoneticisi.PasswordSignInAsync(
            model.Eposta, model.Sifre, model.BeniHatirla, lockoutOnFailure: true);

        if (sonuc.IsLockedOut)
        {
            // İki sebep olabilir: çok fazla hatalı şifre (geçici kilit)
            // veya admin hekimi kaldırdı (kalıcı kilit). Mesaj ikisini de kapsıyor.
            ModelState.AddModelError("", "Hesabınız kilitli. Çok fazla hatalı deneme yaptıysanız birkaç dakika sonra tekrar deneyin; değilse klinik yönetimiyle iletişime geçin.");
            return View(model);
        }

        if (!sonuc.Succeeded)
        {
            // Hangisinin yanlış olduğunu (e-posta mı şifre mi) bilerek söylemiyoruz
            ModelState.AddModelError("", "E-posta veya şifre hatalı.");
            return View(model);
        }

        // Güvenlik: sadece kendi sitemizdeki bir adrese geri dön (başka siteye yönlendirme saldırısını engeller)
        if (!string.IsNullOrEmpty(model.DonusAdresi) && Url.IsLocalUrl(model.DonusAdresi))
        {
            return Redirect(model.DonusAdresi);
        }

        return RedirectToAction("Index", "Home");
    }

    // ---------------- KAYIT (ÜYE OLMA) ----------------

    [HttpGet]
    public IActionResult Kayit()
    {
        return View(new KayitViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Kayit(KayitViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var kullanici = new Kullanici
        {
            UserName = model.Eposta,
            Email = model.Eposta,
            Ad = model.Ad,
            Soyad = model.Soyad
        };

        // Identity şifreyi düz metin olarak değil, özetini (hash) alarak saklar
        var sonuc = await _kullaniciYoneticisi.CreateAsync(kullanici, model.Sifre);

        if (!sonuc.Succeeded)
        {
            foreach (var hata in sonuc.Errors)
            {
                ModelState.AddModelError("", IdentityHatalari.Turkcelestir(hata));
            }
            return View(model);
        }

        // Kendi kendine kayıt olan herkes "Uye" (hayvan sahibi) rolündedir
        await _kullaniciYoneticisi.AddToRoleAsync(kullanici, Roller.Uye);

        // Kayıttan sonra tekrar giriş yaptırmadan oturumu aç
        await _girisYoneticisi.SignInAsync(kullanici, isPersistent: false);

        return RedirectToAction("Index", "Home");
    }

    // ---------------- ÇIKIŞ ----------------

    // Çıkış POST ile yapılır: başka bir sitenin bir linkle kullanıcıyı çıkış yaptırmasını engeller
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> Cikis()
    {
        await _girisYoneticisi.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    // ---------------- ERİŞİM ENGELLENDİ ----------------

    // Giriş yapmış ama yetkisi olmayan biri (örn. Üye, admin sayfasına girerse) buraya gelir
    [HttpGet]
    public IActionResult ErisimEngellendi()
    {
        return View();
    }
}
