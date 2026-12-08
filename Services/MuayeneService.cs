using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Muayene notu yazma ve muayene geçmişi (iş bazlı servis).
//
// KURALLAR:
//   - Notu SADECE randevunun hekimi yazar.
//   - Sadece "Onaylandı" randevuya yazılır (durum makinesi: Onaylandı -> Tamamlandı).
//   - Randevu GÜNÜNDEN itibaren yazılabilir (karar b); unutulan not sonradan da girilebilir.
//   - Kaydedince: randevu "Tamamlandı" olur + ölçülen kilo girildiyse hayvanın kilosu güncellenir.
//     Üçü (not, durum, kilo) TEK SaveChanges ile kaydedilir: ya hepsi ya hiçbiri.
public class MuayeneService
{
    private readonly VetKlinikDbContext _db;
    private readonly RandevuOnayService _randevuOnayService;
    private readonly HayvanService _hayvanService;

    public MuayeneService(VetKlinikDbContext db, RandevuOnayService randevuOnayService, HayvanService hayvanService)
    {
        _db = db;
        _randevuOnayService = randevuOnayService;
        _hayvanService = hayvanService;
    }

    // Not yazılabilecek randevuyu getirir (yukarıdaki kurallar). Uymuyorsa hata mesajıyla döner.
    public async Task<IslemSonucu<Randevu>> NotYazilabilirMiAsync(int randevuId, IstekSahibi istekSahibi)
    {
        if (!istekSahibi.VeterinerMi)
        {
            return IslemSonucu<Randevu>.Hata("Muayene notunu sadece hekim yazar.");
        }

        var randevu = await _db.Randevular
            .Include(r => r.Hayvan).ThenInclude(h => h.Tur)
            .Include(r => r.KlinikHizmet).ThenInclude(kh => kh.Hizmet)
            .FirstOrDefaultAsync(r => r.Id == randevuId && r.VeterinerId == istekSahibi.VeterinerId);
        if (randevu == null)
        {
            return IslemSonucu<Randevu>.Bulunamadi("Randevu bulunamadı.");
        }

        if (randevu.Durum != RandevuDurumu.Onaylandi)
        {
            return IslemSonucu<Randevu>.Hata(
                $"Sadece onaylı randevuya not yazılabilir (bu randevu: {RandevuOnayService.DurumAdi(randevu.Durum)}).");
        }

        if (randevu.Baslangic.Date > DateTime.Today)
        {
            return IslemSonucu<Randevu>.Hata("Muayene notu randevu gününden önce yazılamaz.");
        }

        return IslemSonucu<Randevu>.Basarili(randevu);
    }

    public async Task<IslemSonucu> KaydetAsync(
        int randevuId, string bulgular, string? teshis, string? tedavi, decimal? olculenKilo, IstekSahibi istekSahibi)
    {
        var kontrol = await NotYazilabilirMiAsync(randevuId, istekSahibi);
        if (!kontrol.BasariliMi)
        {
            return kontrol.BulunamadiMi
                ? IslemSonucu.Bulunamadi(kontrol.HataMesaji!)
                : IslemSonucu.Hata(kontrol.HataMesaji!);
        }

        var randevu = kontrol.Veri!;

        // 1) Not
        _db.MuayeneNotlari.Add(new MuayeneNotu
        {
            RandevuId = randevu.Id,
            Bulgular = bulgular.Trim(),
            Teshis = string.IsNullOrWhiteSpace(teshis) ? null : teshis.Trim(),
            Tedavi = string.IsNullOrWhiteSpace(tedavi) ? null : tedavi.Trim(),
            OlculenKilo = olculenKilo,
            OlusturmaTarihi = DateTime.Now
        });

        // 2) Durum: Onaylandı -> Tamamlandı (geçmişe de yazılır)
        var durum = _randevuOnayService.DurumuDegistir(
            randevu, RandevuDurumu.Tamamlandi, istekSahibi, "Muayene tamamlandı.");
        if (!durum.BasariliMi)
        {
            return durum;
        }

        // 3) Kilo güncelle
        if (olculenKilo != null)
        {
            randevu.Hayvan.Kilo = olculenKilo.Value;
        }

        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Bir hayvanın muayene geçmişi (en yeni üstte). Görme kuralı HayvanService'ten gelir.
    public async Task<List<Randevu>> HayvaninMuayeneleriAsync(int hayvanId, IstekSahibi istekSahibi)
    {
        var hayvan = await _hayvanService.GetirAsync(hayvanId, istekSahibi);
        if (hayvan == null)
        {
            return new List<Randevu>();
        }

        return await _db.Randevular
            .Include(r => r.MuayeneNotu)
            .Include(r => r.Veteriner).ThenInclude(v => v.Kullanici)
            .Include(r => r.KlinikHizmet).ThenInclude(kh => kh.Hizmet)
            .Where(r => r.HayvanId == hayvanId && r.MuayeneNotu != null)
            .OrderByDescending(r => r.Baslangic)
            .ToListAsync();
    }
}
