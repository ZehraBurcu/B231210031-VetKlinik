using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Hayvan türleri (varlık bazlı küçük servis): "Kedi", "Köpek", "Kuş"...
public class TurService
{
    private readonly VetKlinikDbContext _db;

    public TurService(VetKlinikDbContext db)
    {
        _db = db;
    }

    public async Task<List<Tur>> ListeleAsync()
    {
        return await _db.Turler
            .Where(t => t.AktifMi)
            .OrderBy(t => t.Ad)
            .ToListAsync();
    }

    public async Task<IslemSonucu> EkleAsync(string ad)
    {
        string arananAd = ad.Trim().ToLower();

        bool ayniAdVar = await _db.Turler.AnyAsync(t => t.AktifMi && t.Ad.ToLower() == arananAd);
        if (ayniAdVar)
        {
            return IslemSonucu.Hata("Bu adla bir tür zaten var.");
        }

        _db.Turler.Add(new Tur { Ad = ad.Trim() });
        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }
}
