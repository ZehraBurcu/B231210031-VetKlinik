using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Veteriner hekim kayıtları (varlık bazlı servis).
// KARAR: Admin hekim eklerken giriş hesabını da açar (ad, e-posta, geçici şifre).
//        Kullanici (hesap) + Veteriner (klinik bilgisi) TEK İŞLEMDE (transaction) oluşturulur.
public class VeterinerService
{
    private readonly VetKlinikDbContext _db;
    private readonly UserManager<Kullanici> _kullaniciYoneticisi;
    private readonly RandevuOnayService _randevuOnayService;

    public VeterinerService(
        VetKlinikDbContext db,
        UserManager<Kullanici> kullaniciYoneticisi,
        RandevuOnayService randevuOnayService)
    {
        _db = db;
        _kullaniciYoneticisi = kullaniciYoneticisi;
        _randevuOnayService = randevuOnayService;
    }

    // Aktif hekimler: hesap bilgisi, kliniği ve uzmanlıklarıyla birlikte
    public async Task<List<Veteriner>> ListeleAsync()
    {
        return await _db.Veterinerler
            .Include(v => v.Kullanici)
            .Include(v => v.Klinik)
            .Include(v => v.Uzmanliklar)
            .Where(v => v.AktifMi)
            .OrderBy(v => v.Kullanici.Ad)
            .ThenBy(v => v.Kullanici.Soyad)
            .ToListAsync();
    }

    public async Task<Veteriner?> GetirAsync(int id)
    {
        return await _db.Veterinerler
            .Include(v => v.Kullanici)
            .Include(v => v.Klinik)
            .Include(v => v.Uzmanliklar)
            .FirstOrDefaultAsync(v => v.Id == id && v.AktifMi);
    }

    public async Task<IslemSonucu<Veteriner>> EkleAsync(
        string ad, string soyad, string eposta, string geciciSifre, int klinikId, List<int> uzmanlikIdleri)
    {
        bool klinikVar = await _db.Klinikler.AnyAsync(k => k.Id == klinikId && k.AktifMi);
        if (!klinikVar)
        {
            return IslemSonucu<Veteriner>.Hata("Seçilen klinik bulunamadı.");
        }

        var uzmanliklar = await _db.Uzmanliklar
            .Where(u => uzmanlikIdleri.Contains(u.Id) && u.AktifMi)
            .ToListAsync();

        // TRANSACTION: aşağıdaki üç adımın hepsi başarılı olursa kaydedilir (Commit).
        // Arada bir hata olursa metottan Commit'e ulaşmadan çıkılır ve
        // "using" bloğu bitince her şey otomatik geri alınır (Rollback).
        await using var islem = await _db.Database.BeginTransactionAsync();

        // 1) Giriş hesabı
        var kullanici = new Kullanici
        {
            UserName = eposta.Trim(),
            Email = eposta.Trim(),
            EmailConfirmed = true,
            Ad = ad.Trim(),
            Soyad = soyad.Trim()
        };

        var hesapSonucu = await _kullaniciYoneticisi.CreateAsync(kullanici, geciciSifre);
        if (!hesapSonucu.Succeeded)
        {
            return IslemSonucu<Veteriner>.Hata(IdentityHatalari.Turkcelestir(hesapSonucu.Errors.First()));
        }

        // 2) Veteriner rolü
        var rolSonucu = await _kullaniciYoneticisi.AddToRoleAsync(kullanici, Roller.Veteriner);
        if (!rolSonucu.Succeeded)
        {
            return IslemSonucu<Veteriner>.Hata("Hesaba veteriner rolü verilemedi.");
        }

        // 3) Veteriner kaydı (klinik + uzmanlıklar)
        var veteriner = new Veteriner
        {
            KullaniciId = kullanici.Id,
            KlinikId = klinikId,
            Uzmanliklar = uzmanliklar
        };
        _db.Veterinerler.Add(veteriner);
        await _db.SaveChangesAsync();

        await islem.CommitAsync();
        return IslemSonucu<Veteriner>.Basarili(veteriner);
    }

    // KARAR: Klinik düzenlemede DEĞİŞTİRİLEMEZ (çalışma saatleri o kliniğin saatlerine göre girilmiştir).
    public async Task<IslemSonucu> GuncelleAsync(int id, string ad, string soyad, List<int> uzmanlikIdleri)
    {
        var veteriner = await GetirAsync(id);
        if (veteriner == null)
        {
            return IslemSonucu.Bulunamadi("Hekim bulunamadı.");
        }

        veteriner.Kullanici.Ad = ad.Trim();
        veteriner.Kullanici.Soyad = soyad.Trim();

        // Uzmanlık listesini baştan kur: eskileri çıkar, seçilenleri ekle.
        // EF Core ara tablodaki (UzmanlikVeteriner) satırları buna göre ekler / siler.
        var yeniUzmanliklar = await _db.Uzmanliklar
            .Where(u => uzmanlikIdleri.Contains(u.Id) && u.AktifMi)
            .ToListAsync();

        veteriner.Uzmanliklar.Clear();
        veteriner.Uzmanliklar.AddRange(yeniUzmanliklar);

        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Onay ekranında "X randevu iptal edilecek" yazmak için
    public async Task<int> IleriTarihliRandevuSayisiAsync(int id)
    {
        return await _randevuOnayService.IleriTarihliAktifRandevular()
            .Where(r => r.VeterinerId == id)
            .CountAsync();
    }

    // KARAR: Hekim silinmez, pasif yapılır. Klinik kapatmayla AYNI KURAL:
    //        ileri tarihli randevuları iptal edilir ve nedeni geçmişe yazılır.
    // Ayrıca hesabı kilitlenir: pasif hekim sisteme giriş yapamaz.
    public async Task<IslemSonucu<int>> PasifYapAsync(int id, IstekSahibi istekSahibi)
    {
        var veteriner = await GetirAsync(id);
        if (veteriner == null)
        {
            return IslemSonucu<int>.Bulunamadi("Hekim bulunamadı.");
        }

        await using var islem = await _db.Database.BeginTransactionAsync();

        var iptalEdilecekler = await _randevuOnayService.IleriTarihliAktifRandevular()
            .Where(r => r.VeterinerId == id)
            .ToListAsync();

        var iptal = _randevuOnayService.TopluIptalEt(iptalEdilecekler, istekSahibi,
            $"Dr. {veteriner.Kullanici.Ad} {veteriner.Kullanici.Soyad} artık klinikte görev yapmıyor.");
        if (!iptal.BasariliMi)
        {
            return IslemSonucu<int>.Hata(iptal.HataMesaji!);
        }

        veteriner.AktifMi = false;
        await _db.SaveChangesAsync();

        // Hesabı süresiz kilitle ve açık oturumlarını geçersiz kıl
        await _kullaniciYoneticisi.SetLockoutEnabledAsync(veteriner.Kullanici, true);
        await _kullaniciYoneticisi.SetLockoutEndDateAsync(veteriner.Kullanici, DateTimeOffset.MaxValue);
        await _kullaniciYoneticisi.UpdateSecurityStampAsync(veteriner.Kullanici);

        await islem.CommitAsync();
        return IslemSonucu<int>.Basarili(iptalEdilecekler.Count);
    }
}
