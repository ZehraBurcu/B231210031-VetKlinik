using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Hayvanlara yapılan aşıların kaydı ve takibi (iş bazlı servis).
//
// KURALLAR:
//   1) Aşı kaydını SADECE HEKİM girer (karar a). Kayıtta aşıyı yapan hekim yazar.
//   2) Hekim sadece görebildiği hayvana aşı girer. "Görebildiği" kuralı HayvanService'te,
//      burada tekrar yazılmaz: önce HayvanService.GetirAsync çağrılır.
//   3) Sadece hayvanın TÜRÜNE uygun aşılar girilebilir (kediye köpek aşısı girilemez).
//   4) Sonraki doz boş bırakılırsa otomatik: yapıldığı tarih + aşının tekrar aralığı.
//   5) Kaydı sadece onu GİREN hekim düzeltebilir / silebilir.
public class AsiTakipService
{
    private readonly VetKlinikDbContext _db;
    private readonly HayvanService _hayvanService;

    public AsiTakipService(VetKlinikDbContext db, HayvanService hayvanService)
    {
        _db = db;
        _hayvanService = hayvanService;
    }

    // Bir hayvanın aşı geçmişi (en yeni üstte). Hayvanı göremeyen kişi için "bulunamadı".
    public async Task<IslemSonucu<List<AsiKaydi>>> HayvaninKayitlariAsync(int hayvanId, IstekSahibi istekSahibi)
    {
        var hayvan = await _hayvanService.GetirAsync(hayvanId, istekSahibi);
        if (hayvan == null)
        {
            return IslemSonucu<List<AsiKaydi>>.Bulunamadi("Hayvan bulunamadı.");
        }

        var kayitlar = await _db.AsiKayitlari
            .Include(k => k.Asi)
            .Include(k => k.Veteriner!).ThenInclude(v => v.Kullanici)
            .Where(k => k.HayvanId == hayvanId)
            .OrderByDescending(k => k.YapildigiTarih)
            .ToListAsync();

        return IslemSonucu<List<AsiKaydi>>.Basarili(kayitlar);
    }

    // AŞI TAKVİMİ (MCP "asi_takvimi" aracı): görebildiği hayvanların YAKLAŞAN/GECİKMİŞ dozları.
    // Her hayvan + aşı çifti için sadece EN SON yapılan kayda bakılır; eski bir kaydın
    // "sonraki doz" tarihi, o doz zaten yapıldıysa artık önemsizdir.
    public async Task<List<AsiTakvimiSatiri>> AsiTakvimiAsync(IstekSahibi istekSahibi, int? hayvanId = null)
    {
        var hayvanlar = await _hayvanService.ListeleAsync(istekSahibi);
        if (hayvanId != null)
        {
            hayvanlar = hayvanlar.Where(h => h.Id == hayvanId).ToList();
        }
        var hayvanIdleri = hayvanlar.Select(h => h.Id).ToList();

        var kayitlar = await _db.AsiKayitlari
            .Include(k => k.Asi)
            .Include(k => k.Hayvan)
            .Where(k => hayvanIdleri.Contains(k.HayvanId))
            .ToListAsync();

        var bugun = DateOnly.FromDateTime(DateTime.Today);

        return kayitlar
            .GroupBy(k => new { k.HayvanId, k.AsiId })
            .Select(g => g.OrderByDescending(k => k.YapildigiTarih).First()) // en son doz
            .Where(k => k.SonrakiDozTarihi != null)
            .Select(k => new AsiTakvimiSatiri(
                k.HayvanId,
                k.Hayvan.Ad,
                k.Asi.Ad,
                k.YapildigiTarih,
                k.SonrakiDozTarihi!.Value,
                k.SonrakiDozTarihi < bugun ? "gecikti"
                    : k.SonrakiDozTarihi <= bugun.AddDays(30) ? "yaklasiyor"
                    : "planli"))
            .OrderBy(s => s.SonrakiDoz)
            .ToList();
    }

    // Bir türe uygulanabilen aktif aşılar (hekimin açılır listesi için)
    public async Task<List<Asi>> UygunAsilarAsync(int turId)
    {
        return await _db.Asilar
            .Where(a => a.AktifMi && a.Turler.Any(t => t.Id == turId))
            .OrderBy(a => a.Ad)
            .ToListAsync();
    }

    public async Task<IslemSonucu<AsiKaydi>> EkleAsync(
        int hayvanId, int asiId, DateOnly yapildigiTarih, DateOnly? sonrakiDozTarihi, IstekSahibi istekSahibi)
    {
        if (!istekSahibi.VeterinerMi)
        {
            return IslemSonucu<AsiKaydi>.Hata("Aşı kaydını sadece hekim girebilir.");
        }

        var hayvan = await _hayvanService.GetirAsync(hayvanId, istekSahibi);
        if (hayvan == null)
        {
            return IslemSonucu<AsiKaydi>.Bulunamadi("Hayvan bulunamadı.");
        }

        // Kural 3: aşı bu hayvanın türüne uygun mu?
        var asi = await _db.Asilar.FirstOrDefaultAsync(a =>
            a.Id == asiId && a.AktifMi && a.Turler.Any(t => t.Id == hayvan.TurId));
        if (asi == null)
        {
            return IslemSonucu<AsiKaydi>.Hata($"Bu aşı {hayvan.Tur.Ad} türü için uygun değil.");
        }

        // Kural 4: sonraki doz boşsa otomatik hesapla
        if (sonrakiDozTarihi == null && asi.TekrarAraligiGun != null)
        {
            sonrakiDozTarihi = yapildigiTarih.AddDays(asi.TekrarAraligiGun.Value);
        }

        var tarihKontrol = TarihKontrol(yapildigiTarih, sonrakiDozTarihi);
        if (!tarihKontrol.BasariliMi)
        {
            return IslemSonucu<AsiKaydi>.Hata(tarihKontrol.HataMesaji!);
        }

        var kayit = new AsiKaydi
        {
            HayvanId = hayvanId,
            AsiId = asiId,
            YapildigiTarih = yapildigiTarih,
            SonrakiDozTarihi = sonrakiDozTarihi,
            VeterinerId = istekSahibi.VeterinerId   // Kural 1: aşıyı yapan hekim
        };
        _db.AsiKayitlari.Add(kayit);
        await _db.SaveChangesAsync();

        return IslemSonucu<AsiKaydi>.Basarili(kayit);
    }

    // Kural 5: sadece kaydı giren hekim. Başkasının kaydı için "bulunamadı".
    public async Task<AsiKaydi?> KendiKaydiniGetirAsync(int kayitId, IstekSahibi istekSahibi)
    {
        if (!istekSahibi.VeterinerMi)
        {
            return null;
        }

        return await _db.AsiKayitlari
            .Include(k => k.Asi)
            .Include(k => k.Hayvan)
            .FirstOrDefaultAsync(k => k.Id == kayitId && k.VeterinerId == istekSahibi.VeterinerId);
    }

    // Düzeltmede sadece tarihler değişir; aşı yanlış seçildiyse kayıt silinip yeniden girilir.
    public async Task<IslemSonucu> GuncelleAsync(
        int kayitId, DateOnly yapildigiTarih, DateOnly? sonrakiDozTarihi, IstekSahibi istekSahibi)
    {
        var kayit = await KendiKaydiniGetirAsync(kayitId, istekSahibi);
        if (kayit == null)
        {
            return IslemSonucu.Bulunamadi("Aşı kaydı bulunamadı.");
        }

        if (sonrakiDozTarihi == null && kayit.Asi.TekrarAraligiGun != null)
        {
            sonrakiDozTarihi = yapildigiTarih.AddDays(kayit.Asi.TekrarAraligiGun.Value);
        }

        var tarihKontrol = TarihKontrol(yapildigiTarih, sonrakiDozTarihi);
        if (!tarihKontrol.BasariliMi)
        {
            return tarihKontrol;
        }

        kayit.YapildigiTarih = yapildigiTarih;
        kayit.SonrakiDozTarihi = sonrakiDozTarihi;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Yanlış girilmiş kaydı düzeltmek için GERÇEKTEN silinir (ana kayıt değil, hata düzeltmesi).
    // Dönen değer: kaydın ait olduğu hayvanın Id'si (sayfaya geri dönmek için)
    public async Task<IslemSonucu<int>> SilAsync(int kayitId, IstekSahibi istekSahibi)
    {
        var kayit = await KendiKaydiniGetirAsync(kayitId, istekSahibi);
        if (kayit == null)
        {
            return IslemSonucu<int>.Bulunamadi("Aşı kaydı bulunamadı.");
        }

        _db.AsiKayitlari.Remove(kayit);
        await _db.SaveChangesAsync();
        return IslemSonucu<int>.Basarili(kayit.HayvanId);
    }

    private static IslemSonucu TarihKontrol(DateOnly yapildigiTarih, DateOnly? sonrakiDozTarihi)
    {
        if (yapildigiTarih > DateOnly.FromDateTime(DateTime.Today))
        {
            return IslemSonucu.Hata("Aşının yapıldığı tarih ileri bir tarih olamaz.");
        }

        if (sonrakiDozTarihi != null && sonrakiDozTarihi <= yapildigiTarih)
        {
            return IslemSonucu.Hata("Sonraki doz tarihi, aşının yapıldığı tarihten sonra olmalıdır.");
        }

        return IslemSonucu.Basarili();
    }
}

// Aşı takviminin bir satırı. Durum: "gecikti" (tarihi geçti), "yaklasiyor" (30 gün içinde), "planli"
public record AsiTakvimiSatiri(int HayvanId, string Hayvan, string Asi, DateOnly SonYapilan, DateOnly SonrakiDoz, string Durum);
