using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Ortak hizmet kataloğu ("Muayene", "Aşı", "Kısırlaştırma"...) - varlık bazlı küçük servis.
// Kliniğe göre değişen süre ve ücret burada DEĞİL, KlinikService'te (KlinikHizmet) yönetilir.
public class HizmetService
{
    private readonly VetKlinikDbContext _db;
    private readonly RandevuOnayService _randevuOnayService;

    public HizmetService(VetKlinikDbContext db, RandevuOnayService randevuOnayService)
    {
        _db = db;
        _randevuOnayService = randevuOnayService;
    }

    // Aktif hizmetler, gereken uzmanlık bilgisiyle birlikte
    public async Task<List<Hizmet>> ListeleAsync()
    {
        return await _db.Hizmetler
            .Include(h => h.GerekenUzmanlik)
            .Where(h => h.AktifMi)
            .OrderBy(h => h.Ad)
            .ToListAsync();
    }

    public async Task<Hizmet?> GetirAsync(int id)
    {
        return await _db.Hizmetler
            .FirstOrDefaultAsync(h => h.Id == id && h.AktifMi);
    }

    public async Task<IslemSonucu<Hizmet>> EkleAsync(string ad, string? aciklama, int? gerekenUzmanlikId)
    {
        var kontrol = await KontrolEtAsync(ad, gerekenUzmanlikId, haricId: null);
        if (!kontrol.BasariliMi)
        {
            return IslemSonucu<Hizmet>.Hata(kontrol.HataMesaji!);
        }

        var hizmet = new Hizmet
        {
            Ad = ad.Trim(),
            Aciklama = aciklama?.Trim(),
            GerekenUzmanlikId = gerekenUzmanlikId
        };

        _db.Hizmetler.Add(hizmet);
        await _db.SaveChangesAsync();
        return IslemSonucu<Hizmet>.Basarili(hizmet);
    }

    public async Task<IslemSonucu> GuncelleAsync(int id, string ad, string? aciklama, int? gerekenUzmanlikId)
    {
        var hizmet = await GetirAsync(id);
        if (hizmet == null)
        {
            return IslemSonucu.Bulunamadi("Hizmet bulunamadı.");
        }

        var kontrol = await KontrolEtAsync(ad, gerekenUzmanlikId, haricId: id);
        if (!kontrol.BasariliMi)
        {
            return kontrol;
        }

        hizmet.Ad = ad.Trim();
        hizmet.Aciklama = aciklama?.Trim();
        hizmet.GerekenUzmanlikId = gerekenUzmanlikId;

        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Onay ekranında "X randevu iptal edilecek" yazmak için
    public async Task<int> IleriTarihliRandevuSayisiAsync(int hizmetId)
    {
        return await _randevuOnayService.IleriTarihliAktifRandevular()
            .Where(r => r.KlinikHizmet.HizmetId == hizmetId)
            .CountAsync();
    }

    // KARAR (b): Hizmet katalogdan kaldırılınca (klinik ve hekim kaldırmadaki kuralla AYNI)
    //   1) hizmet silinmez, pasif yapılır (geçmiş randevular ve ciro raporu bozulmaz),
    //   2) bütün kliniklerdeki fiyat/süre satırları (KlinikHizmet) da pasif olur,
    //   3) bu hizmete alınmış ileri tarihli randevular iptal edilir; neden durum geçmişine yazılır.
    // Hepsi TEK SaveChanges: ya hepsi ya hiçbiri.
    public async Task<IslemSonucu<int>> PasifYapAsync(int id, IstekSahibi istekSahibi)
    {
        var hizmet = await _db.Hizmetler
            .Include(h => h.Klinikler)
            .FirstOrDefaultAsync(h => h.Id == id && h.AktifMi);
        if (hizmet == null)
        {
            return IslemSonucu<int>.Bulunamadi("Hizmet bulunamadı.");
        }

        var iptalEdilecekler = await _randevuOnayService.IleriTarihliAktifRandevular()
            .Where(r => r.KlinikHizmet.HizmetId == id)
            .ToListAsync();

        var iptal = _randevuOnayService.TopluIptalEt(iptalEdilecekler, istekSahibi,
            $"\"{hizmet.Ad}\" hizmeti artık verilmiyor.");
        if (!iptal.BasariliMi)
        {
            return IslemSonucu<int>.Hata(iptal.HataMesaji!);
        }

        hizmet.AktifMi = false;
        foreach (var kh in hizmet.Klinikler)
        {
            kh.AktifMi = false;
        }

        await _db.SaveChangesAsync();
        return IslemSonucu<int>.Basarili(iptalEdilecekler.Count);
    }

    // Ekleme ve güncellemede ortak kurallar:
    //  1) Aynı adla ikinci bir aktif hizmet olamaz ("Aşı" ve "aşı" aynı sayılır)
    //  2) Seçilen uzmanlık gerçekten var ve aktif olmalı
    // haricId: güncellemede hizmetin kendisi "aynı ad" kontrolüne takılmasın diye
    private async Task<IslemSonucu> KontrolEtAsync(string ad, int? gerekenUzmanlikId, int? haricId)
    {
        string arananAd = ad.Trim().ToLower();

        bool ayniAdVar = await _db.Hizmetler.AnyAsync(h =>
            h.AktifMi &&
            h.Id != haricId &&
            h.Ad.ToLower() == arananAd);

        if (ayniAdVar)
        {
            return IslemSonucu.Hata("Bu adla bir hizmet zaten var.");
        }

        if (gerekenUzmanlikId != null)
        {
            bool uzmanlikVar = await _db.Uzmanliklar.AnyAsync(u => u.Id == gerekenUzmanlikId && u.AktifMi);
            if (!uzmanlikVar)
            {
                return IslemSonucu.Hata("Seçilen uzmanlık bulunamadı.");
            }
        }

        return IslemSonucu.Basarili();
    }
}
