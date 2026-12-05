using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Klinik ve kliniğe ait ayarların (hizmetler, süre ve ücretler) işlemleri.
// Kliniği yalnızca Admin yönetir; bu yetki controller'daki [Authorize] ile sağlanır.
public class KlinikService
{
    private readonly VetKlinikDbContext _db;
    private readonly RandevuOnayService _randevuOnayService;

    public KlinikService(VetKlinikDbContext db, RandevuOnayService randevuOnayService)
    {
        _db = db;
        _randevuOnayService = randevuOnayService;
    }

    // =============================================================
    // KLİNİK
    // =============================================================

    // Aktif klinikleri ada göre sıralı getirir (pasif yapılanlar görünmez)
    public async Task<List<Klinik>> ListeleAsync()
    {
        return await _db.Klinikler
            .Where(k => k.AktifMi)
            .OrderBy(k => k.Ad)
            .ToListAsync();
    }

    // Tek bir aktif kliniği getirir; yoksa null
    public async Task<Klinik?> GetirAsync(int id)
    {
        return await _db.Klinikler
            .FirstOrDefaultAsync(k => k.Id == id && k.AktifMi);
    }

    // Detay sayfası için: klinik + aktif hizmetleri (hizmet adlarıyla birlikte)
    public async Task<Klinik?> DetayGetirAsync(int id)
    {
        return await _db.Klinikler
            .Include(k => k.Hizmetler.Where(kh => kh.AktifMi))
                .ThenInclude(kh => kh.Hizmet)
            .FirstOrDefaultAsync(k => k.Id == id && k.AktifMi);
    }

    public async Task<IslemSonucu<Klinik>> EkleAsync(string ad, string adres, string? telefon)
    {
        var klinik = new Klinik
        {
            Ad = ad.Trim(),
            Adres = adres.Trim(),
            Telefon = telefon?.Trim()
        };

        _db.Klinikler.Add(klinik);
        await _db.SaveChangesAsync();

        return IslemSonucu<Klinik>.Basarili(klinik);
    }

    public async Task<IslemSonucu> GuncelleAsync(int id, string ad, string adres, string? telefon)
    {
        var klinik = await GetirAsync(id);
        if (klinik == null)
        {
            return IslemSonucu.Bulunamadi("Klinik bulunamadı.");
        }

        klinik.Ad = ad.Trim();
        klinik.Adres = adres.Trim();
        klinik.Telefon = telefon?.Trim();

        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Onay ekranında "X randevu iptal edilecek" yazmak için
    public async Task<int> IleriTarihliRandevuSayisiAsync(int klinikId)
    {
        return await _randevuOnayService.IleriTarihliAktifRandevular()
            .Where(r => r.KlinikHizmet.KlinikId == klinikId)
            .CountAsync();
    }

    // KARAR: Klinik silinmez, pasif yapılır (soft delete).
    // KARAR: İleri tarihli randevuları otomatik "IptalEdildi" olur ve her biri için
    //        durum geçmişine "Klinik kapatıldı" kaydı düşülür.
    // Tüm değişiklikler TEK SaveChanges ile kaydedilir: ya hepsi olur ya hiçbiri.
    public async Task<IslemSonucu<int>> PasifYapAsync(int id, IstekSahibi istekSahibi)
    {
        var klinik = await GetirAsync(id);
        if (klinik == null)
        {
            return IslemSonucu<int>.Bulunamadi("Klinik bulunamadı.");
        }

        var iptalEdilecekler = await _randevuOnayService.IleriTarihliAktifRandevular()
            .Where(r => r.KlinikHizmet.KlinikId == id)
            .ToListAsync();

        var iptal = _randevuOnayService.TopluIptalEt(iptalEdilecekler, istekSahibi,
            $"\"{klinik.Ad}\" kliniği admin tarafından kapatıldı.");
        if (!iptal.BasariliMi)
        {
            return IslemSonucu<int>.Hata(iptal.HataMesaji!);
        }

        klinik.AktifMi = false;
        await _db.SaveChangesAsync();

        // Kaç randevunun iptal edildiğini döndür (ekranda göstermek için)
        return IslemSonucu<int>.Basarili(iptalEdilecekler.Count);
    }

    // =============================================================
    // KLİNİĞİN HİZMETLERİ (KlinikHizmet: süre ve ücret)
    // =============================================================

    // Kliniğe katalogdan bir hizmet ekler.
    // Bu hizmet daha önce klinikten kaldırılmışsa (pasif satır varsa) yeni satır açılmaz,
    // eski satır yeni süre/ücretle tekrar aktif yapılır. (KlinikId+HizmetId benzersiz olduğu için)
    public async Task<IslemSonucu> HizmetEkleAsync(int klinikId, int hizmetId, int sureDakika, decimal ucret)
    {
        if (await GetirAsync(klinikId) == null)
        {
            return IslemSonucu.Bulunamadi("Klinik bulunamadı.");
        }

        bool hizmetVar = await _db.Hizmetler.AnyAsync(h => h.Id == hizmetId && h.AktifMi);
        if (!hizmetVar)
        {
            return IslemSonucu.Hata("Seçilen hizmet bulunamadı.");
        }

        var mevcut = await _db.KlinikHizmetler
            .FirstOrDefaultAsync(kh => kh.KlinikId == klinikId && kh.HizmetId == hizmetId);

        if (mevcut != null && mevcut.AktifMi)
        {
            return IslemSonucu.Hata("Bu hizmet klinikte zaten tanımlı. Süre veya ücreti değiştirmek için listeden güncelleyin.");
        }

        if (mevcut != null)
        {
            // Daha önce kaldırılmış hizmeti geri getir
            mevcut.AktifMi = true;
            mevcut.SureDakika = sureDakika;
            mevcut.Ucret = ucret;
        }
        else
        {
            _db.KlinikHizmetler.Add(new KlinikHizmet
            {
                KlinikId = klinikId,
                HizmetId = hizmetId,
                SureDakika = sureDakika,
                Ucret = ucret
            });
        }

        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Süre veya ücret değişir.
    // KARAR 5d sayesinde mevcut randevular ETKİLENMEZ: onların ücreti randevu anında kopyalanmıştı.
    public async Task<IslemSonucu> HizmetGuncelleAsync(int klinikHizmetId, int sureDakika, decimal ucret)
    {
        var klinikHizmet = await _db.KlinikHizmetler
            .FirstOrDefaultAsync(kh => kh.Id == klinikHizmetId && kh.AktifMi);

        if (klinikHizmet == null)
        {
            return IslemSonucu.Bulunamadi("Klinik hizmeti bulunamadı.");
        }

        klinikHizmet.SureDakika = sureDakika;
        klinikHizmet.Ucret = ucret;

        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Hizmeti klinikten kaldırır (pasif yapar). Klinik kapatmayla AYNI KURAL:
    // bu hizmetin ileri tarihli randevuları otomatik iptal edilir.
    public async Task<IslemSonucu<int>> HizmetKaldirAsync(int klinikHizmetId, IstekSahibi istekSahibi)
    {
        var klinikHizmet = await _db.KlinikHizmetler
            .Include(kh => kh.Hizmet)
            .FirstOrDefaultAsync(kh => kh.Id == klinikHizmetId && kh.AktifMi);

        if (klinikHizmet == null)
        {
            return IslemSonucu<int>.Bulunamadi("Klinik hizmeti bulunamadı.");
        }

        var iptalEdilecekler = await _randevuOnayService.IleriTarihliAktifRandevular()
            .Where(r => r.KlinikHizmetId == klinikHizmetId)
            .ToListAsync();

        var iptal = _randevuOnayService.TopluIptalEt(iptalEdilecekler, istekSahibi,
            $"\"{klinikHizmet.Hizmet.Ad}\" hizmeti klinikten kaldırıldı.");
        if (!iptal.BasariliMi)
        {
            return IslemSonucu<int>.Hata(iptal.HataMesaji!);
        }

        klinikHizmet.AktifMi = false;
        await _db.SaveChangesAsync();

        return IslemSonucu<int>.Basarili(iptalEdilecekler.Count);
    }

}
