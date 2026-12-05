using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Aşı kataloğu (varlık bazlı küçük servis): ad, tekrar aralığı, uygulandığı türler.
// Hayvanlara yapılan aşı KAYITLARI ise AsiTakipService'te.
public class AsiService
{
    private readonly VetKlinikDbContext _db;

    public AsiService(VetKlinikDbContext db)
    {
        _db = db;
    }

    public async Task<List<Asi>> ListeleAsync()
    {
        return await _db.Asilar
            .Include(a => a.Turler)
            .Where(a => a.AktifMi)
            .OrderBy(a => a.Ad)
            .ToListAsync();
    }

    public async Task<Asi?> GetirAsync(int id)
    {
        return await _db.Asilar
            .Include(a => a.Turler)
            .FirstOrDefaultAsync(a => a.Id == id && a.AktifMi);
    }

    public async Task<IslemSonucu<Asi>> EkleAsync(string ad, int? tekrarAraligiGun, List<int> turIdleri)
    {
        var kontrol = await KontrolEtAsync(null, ad, turIdleri);
        if (!kontrol.BasariliMi)
        {
            return IslemSonucu<Asi>.Hata(kontrol.HataMesaji!);
        }

        var asi = new Asi
        {
            Ad = ad.Trim(),
            TekrarAraligiGun = tekrarAraligiGun,
            Turler = await TurleriGetirAsync(turIdleri)
        };
        _db.Asilar.Add(asi);
        await _db.SaveChangesAsync();

        return IslemSonucu<Asi>.Basarili(asi);
    }

    // Not: türlerden biri çıkarılırsa eski aşı kayıtları silinmez,
    // sadece o türe yeni aşı kaydı girilirken bu aşı artık listelenmez.
    public async Task<IslemSonucu> GuncelleAsync(int id, string ad, int? tekrarAraligiGun, List<int> turIdleri)
    {
        var asi = await GetirAsync(id);
        if (asi == null)
        {
            return IslemSonucu.Bulunamadi("Aşı bulunamadı.");
        }

        var kontrol = await KontrolEtAsync(id, ad, turIdleri);
        if (!kontrol.BasariliMi)
        {
            return kontrol;
        }

        asi.Ad = ad.Trim();
        asi.TekrarAraligiGun = tekrarAraligiGun;

        // Tür listesini baştan kur (EF Core ara tablodaki satırları ekler / siler)
        asi.Turler.Clear();
        asi.Turler.AddRange(await TurleriGetirAsync(turIdleri));

        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    private async Task<List<Tur>> TurleriGetirAsync(List<int> turIdleri)
    {
        return await _db.Turler
            .Where(t => turIdleri.Contains(t.Id) && t.AktifMi)
            .ToListAsync();
    }

    // guncellenenId: düzenlemede kaydın kendisiyle "aynı ad" çakışması sayılmasın diye
    private async Task<IslemSonucu> KontrolEtAsync(int? guncellenenId, string ad, List<int> turIdleri)
    {
        string arananAd = ad.Trim().ToLower();
        bool ayniAdVar = await _db.Asilar.AnyAsync(a =>
            a.AktifMi && a.Id != guncellenenId && a.Ad.ToLower() == arananAd);
        if (ayniAdVar)
        {
            return IslemSonucu.Hata("Bu adla bir aşı zaten var.");
        }

        bool enAzBirTur = await _db.Turler.AnyAsync(t => turIdleri.Contains(t.Id) && t.AktifMi);
        if (!enAzBirTur)
        {
            return IslemSonucu.Hata("Aşının uygulandığı en az bir tür seçin.");
        }

        return IslemSonucu.Basarili();
    }
}
