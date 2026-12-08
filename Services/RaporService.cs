using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Admin "Özet" sayfasının sayıları ve ciro raporu (sadece okuma).
//
// CİRO KURALI: Sadece "Tamamlandı" randevular sayılır ve randevuya KOPYALANAN Ucret toplanır.
// Klinik fiyatı sonradan değişse ya da hizmet katalogdan kaldırılsa bile geçmiş ciro değişmez.
public class RaporService
{
    private readonly VetKlinikDbContext _db;

    public RaporService(VetKlinikDbContext db)
    {
        _db = db;
    }

    public async Task<OzetSayilari> SayilarAsync()
    {
        var bugun = DateTime.Today;
        var yarin = bugun.AddDays(1);

        // Üye sayısı: "Uye" rolündeki kullanıcılar
        int uyeSayisi = await (
            from ur in _db.UserRoles
            join r in _db.Roles on ur.RoleId equals r.Id
            where r.Name == Roller.Uye
            select ur.UserId).CountAsync();

        return new OzetSayilari(
            AktifKlinik: await _db.Klinikler.CountAsync(k => k.AktifMi),
            AktifHekim: await _db.Veterinerler.CountAsync(v => v.AktifMi),
            Uye: uyeSayisi,
            OnayBekleyen: await _db.Randevular.CountAsync(r => r.Durum == RandevuDurumu.Bekliyor && r.Baslangic > DateTime.Now),
            BugunkuRandevu: await _db.Randevular.CountAsync(r =>
                r.Baslangic >= bugun && r.Baslangic < yarin
                && (r.Durum == RandevuDurumu.Onaylandi || r.Durum == RandevuDurumu.Tamamlandi)));
    }

    // Klinik + hizmet bazında ciro. GroupBy ve Sum SQL'de çalışır (tek sorgu).
    // baslangic ve bitis günleri DAHİL.
    public async Task<List<CiroSatiri>> CiroAsync(DateOnly baslangic, DateOnly bitis)
    {
        var ilk = baslangic.ToDateTime(TimeOnly.MinValue);
        var son = bitis.AddDays(1).ToDateTime(TimeOnly.MinValue);

        return await _db.Randevular
            .Where(r => r.Durum == RandevuDurumu.Tamamlandi && r.Baslangic >= ilk && r.Baslangic < son)
            .GroupBy(r => new { Klinik = r.KlinikHizmet.Klinik.Ad, Hizmet = r.KlinikHizmet.Hizmet.Ad })
            // Sıralama Select'ten ÖNCE, gruplar üzerinde yapılır: EF Core bir record'un
            // içindeki alana göre sıralamayı SQL'e çeviremez.
            .OrderBy(g => g.Key.Klinik)
            .ThenByDescending(g => g.Sum(r => r.Ucret))
            .Select(g => new CiroSatiri(g.Key.Klinik, g.Key.Hizmet, g.Count(), g.Sum(r => r.Ucret)))
            .ToListAsync();
    }
}

public record OzetSayilari(int AktifKlinik, int AktifHekim, int Uye, int OnayBekleyen, int BugunkuRandevu);

public record CiroSatiri(string Klinik, string Hizmet, int RandevuSayisi, decimal Toplam);
