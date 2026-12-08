using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Randevu durum değişikliklerinin TEK merkezi.
// Bir randevunun durumu nereden değişirse değişsin (onay sayfası, klinik kapatma,
// hayvan sahibinin iptali) bu servisten geçer; böylece:
//   - geçersiz geçişler (örn. Reddedildi -> Onaylandi) her yerde aynı şekilde engellenir,
//   - her değişiklik RandevuDurumGecmisi tablosuna mutlaka yazılır.
//
// ONAY KURALI (karar a): Bekleyen randevuyu SADECE o randevunun hekimi veya admin
// onaylar / reddeder. Başka hekimin randevusu "bulunamadı" döner.
public class RandevuOnayService
{
    private readonly VetKlinikDbContext _db;

    public RandevuOnayService(VetKlinikDbContext db)
    {
        _db = db;
    }

    // Hangi durumdan hangi durumlara geçilebilir (RandevuDurumu.cs'teki şemanın kod hali)
    private static readonly Dictionary<RandevuDurumu, RandevuDurumu[]> IzinliGecisler = new()
    {
        [RandevuDurumu.Bekliyor] = new[] { RandevuDurumu.Onaylandi, RandevuDurumu.Reddedildi, RandevuDurumu.IptalEdildi },
        [RandevuDurumu.Onaylandi] = new[] { RandevuDurumu.Tamamlandi, RandevuDurumu.IptalEdildi },
        [RandevuDurumu.Reddedildi] = Array.Empty<RandevuDurumu>(),   // son durum
        [RandevuDurumu.IptalEdildi] = Array.Empty<RandevuDurumu>(),  // son durum
        [RandevuDurumu.Tamamlandi] = Array.Empty<RandevuDurumu>()    // son durum
    };

    public static bool GecisGecerliMi(RandevuDurumu eski, RandevuDurumu yeni)
    {
        return IzinliGecisler[eski].Contains(yeni);
    }

    // Kullanıcıya gösterilen mesajlar için durumun Türkçe adı
    public static string DurumAdi(RandevuDurumu durum)
    {
        return durum switch
        {
            RandevuDurumu.Bekliyor => "Onay bekliyor",
            RandevuDurumu.Onaylandi => "Onaylandı",
            RandevuDurumu.Reddedildi => "Reddedildi",
            RandevuDurumu.IptalEdildi => "İptal edildi",
            RandevuDurumu.Tamamlandi => "Tamamlandı",
            _ => durum.ToString()
        };
    }

    // Randevunun durumunu değiştirir ve geçmişe bir satır ekler.
    // DİKKAT: SaveChanges ÇAĞIRMAZ. Çağıran taraf birden fazla değişikliği
    // tek seferde kaydeder; böylece ya hepsi kaydedilir ya hiçbiri (örn. klinik kapatma).
    public IslemSonucu DurumuDegistir(Randevu randevu, RandevuDurumu yeniDurum, IstekSahibi istekSahibi, string? aciklama)
    {
        if (!GecisGecerliMi(randevu.Durum, yeniDurum))
        {
            return IslemSonucu.Hata(
                $"Randevu \"{DurumAdi(randevu.Durum)}\" durumundan \"{DurumAdi(yeniDurum)}\" durumuna geçirilemez.");
        }

        _db.RandevuDurumGecmisleri.Add(new RandevuDurumGecmisi
        {
            Randevu = randevu,
            EskiDurum = randevu.Durum,
            YeniDurum = yeniDurum,
            DegistirenKullaniciId = istekSahibi.KullaniciId,
            Tarih = DateTime.Now,
            Aciklama = aciklama
        });

        randevu.Durum = yeniDurum;
        return IslemSonucu.Basarili();
    }

    // =============================================================
    // PROJE KURALI: "Bir şey kapanırsa, ona bağlı ileri tarihli randevular iptal edilir
    // ve nedeni durum geçmişine yazılır."
    // Kullanan yerler: klinik kapatma, klinikten hizmet kaldırma, kapalı gün ekleme.
    // =============================================================

    // İleri tarihli ve hâlâ geçerli (Bekliyor / Onaylandi) randevular.
    // Çağıran taraf kendi filtresini ekler (klinik, hizmet, hekim, tarih aralığı...).
    public IQueryable<Randevu> IleriTarihliAktifRandevular()
    {
        var simdi = DateTime.Now;

        return _db.Randevular.Where(r =>
            r.Baslangic > simdi &&
            (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi));
    }

    // =============================================================
    // ONAY / RET (hekim kendi randevuları, admin hepsi)
    // =============================================================

    // Bu kişinin karar verebileceği randevular (henüz veritabanına gitmeyen sorgu)
    private IQueryable<Randevu> YetkiliOlduguRandevular(IstekSahibi istekSahibi)
    {
        if (istekSahibi.AdminMi)
        {
            return _db.Randevular;
        }

        if (istekSahibi.VeterinerMi)
        {
            return _db.Randevular.Where(r => r.VeterinerId == istekSahibi.VeterinerId);
        }

        return _db.Randevular.Where(r => false);
    }

    // Hekimin takvimi / admin listesi.
    // sadeceBu: verilirse sadece o durumdakiler. Son 7 gün ve sonrası listelenir.
    public async Task<List<Randevu>> ListeleAsync(IstekSahibi istekSahibi, RandevuDurumu? sadeceBu = null)
    {
        var baslangicSiniri = DateTime.Today.AddDays(-7);

        var sorgu = YetkiliOlduguRandevular(istekSahibi)
            .Include(r => r.Hayvan).ThenInclude(h => h.Sahip)
            .Include(r => r.Hayvan).ThenInclude(h => h.Tur)
            .Include(r => r.Veteriner).ThenInclude(v => v.Kullanici)
            .Include(r => r.KlinikHizmet).ThenInclude(kh => kh.Klinik)
            .Include(r => r.KlinikHizmet).ThenInclude(kh => kh.Hizmet)
            .Where(r => r.Baslangic >= baslangicSiniri);

        if (sadeceBu != null)
        {
            sorgu = sorgu.Where(r => r.Durum == sadeceBu);
        }

        return await sorgu.OrderBy(r => r.Baslangic).ToListAsync();
    }

    public async Task<IslemSonucu> OnaylaAsync(int randevuId, IstekSahibi istekSahibi)
    {
        var randevu = await YetkiliOlduguRandevular(istekSahibi).FirstOrDefaultAsync(r => r.Id == randevuId);
        if (randevu == null)
        {
            return IslemSonucu.Bulunamadi("Randevu bulunamadı.");
        }

        if (randevu.Baslangic <= DateTime.Now)
        {
            return IslemSonucu.Hata("Saati geçmiş bir randevu onaylanamaz.");
        }

        // Not: Saat tekrar kontrol edilmez. "Bekliyor" randevu zaten saati dolduruyordu (karar 5c),
        // yani onaylanırken araya başka randevu girmiş olamaz.
        var sonuc = DurumuDegistir(randevu, RandevuDurumu.Onaylandi, istekSahibi, "Randevu onaylandı.");
        if (!sonuc.BasariliMi)
        {
            return sonuc;
        }

        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Ret nedeni zorunlu: hayvan sahibi "Randevularım" sayfasında görür.
    public async Task<IslemSonucu> ReddetAsync(int randevuId, IstekSahibi istekSahibi, string? neden)
    {
        if (string.IsNullOrWhiteSpace(neden))
        {
            return IslemSonucu.Hata("Ret nedenini yazın (hayvan sahibi görecek).");
        }

        var randevu = await YetkiliOlduguRandevular(istekSahibi).FirstOrDefaultAsync(r => r.Id == randevuId);
        if (randevu == null)
        {
            return IslemSonucu.Bulunamadi("Randevu bulunamadı.");
        }

        var sonuc = DurumuDegistir(randevu, RandevuDurumu.Reddedildi, istekSahibi, neden.Trim());
        if (!sonuc.BasariliMi)
        {
            return sonuc;
        }

        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Verilen randevuların hepsini aynı açıklamayla iptal eder.
    // SaveChanges'i ÇAĞIRAN yapar (tüm değişiklikler tek seferde kaydedilsin diye).
    public IslemSonucu TopluIptalEt(List<Randevu> randevular, IstekSahibi istekSahibi, string aciklama)
    {
        foreach (var randevu in randevular)
        {
            var sonuc = DurumuDegistir(randevu, RandevuDurumu.IptalEdildi, istekSahibi, aciklama);
            if (!sonuc.BasariliMi)
            {
                return sonuc;
            }
        }
        return IslemSonucu.Basarili();
    }
}
