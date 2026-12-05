using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Uzmanlık kayıtları (varlık bazlı küçük servis): "Küçük hayvan", "Cerrahi", "Dermatoloji"...
public class UzmanlikService
{
    private readonly VetKlinikDbContext _db;

    public UzmanlikService(VetKlinikDbContext db)
    {
        _db = db;
    }

    public async Task<List<Uzmanlik>> ListeleAsync()
    {
        return await _db.Uzmanliklar
            .Where(u => u.AktifMi)
            .OrderBy(u => u.Ad)
            .ToListAsync();
    }

    public async Task<IslemSonucu> EkleAsync(string ad)
    {
        string arananAd = ad.Trim().ToLower();

        bool ayniAdVar = await _db.Uzmanliklar.AnyAsync(u => u.AktifMi && u.Ad.ToLower() == arananAd);
        if (ayniAdVar)
        {
            return IslemSonucu.Hata("Bu adla bir uzmanlık zaten var.");
        }

        _db.Uzmanliklar.Add(new Uzmanlik { Ad = ad.Trim() });
        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }
}
