using System.Data;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Randevu oluşturma ve hayvan sahibinin kendi randevuları (iş bazlı servis).
//
// Randevu oluştururken sıra:
//   1) Hayvan bu kişinin mi?           -> HayvanService (sahiplik kuralı orada)
//   2) Seçilen saat hâlâ boş mu?       -> MusaitlikService (boş saat kuralı orada)
//   3) Aynı hayvanın o saatte başka randevusu var mı?
//   4) Ücret ve bitiş saati KOPYALANIR (karar 5d), ilk satır durum geçmişine yazılır.
//      Üyenin randevusu "Bekliyor", hekimin verdiği randevu "Onaylandı" başlar.
public class RandevuAlmaService
{
    private readonly VetKlinikDbContext _db;
    private readonly HayvanService _hayvanService;
    private readonly MusaitlikService _musaitlikService;
    private readonly RandevuOnayService _randevuOnayService;

    public RandevuAlmaService(
        VetKlinikDbContext db,
        HayvanService hayvanService,
        MusaitlikService musaitlikService,
        RandevuOnayService randevuOnayService)
    {
        _db = db;
        _hayvanService = hayvanService;
        _musaitlikService = musaitlikService;
        _randevuOnayService = randevuOnayService;
    }

    // ÜYE randevu alır: hekimi kendisi seçer, randevu "Bekliyor" başlar (hekim onaylayacak).
    public async Task<IslemSonucu<Randevu>> OlusturAsync(
        int hayvanId, int klinikHizmetId, int veterinerId, DateTime baslangic, IstekSahibi istekSahibi)
    {
        if (!istekSahibi.UyeMi)
        {
            return IslemSonucu<Randevu>.Hata("Bu yolla randevuyu sadece hayvan sahibi alabilir (hekimler Takvim > Randevu Ver kullanır).");
        }

        // 1) Sahiplik
        var hayvan = await _hayvanService.GetirAsync(hayvanId, istekSahibi);
        if (hayvan == null)
        {
            return IslemSonucu<Randevu>.Bulunamadi("Hayvan bulunamadı.");
        }

        return await KaydetAsync(hayvan, klinikHizmetId, veterinerId, baslangic,
            RandevuDurumu.Bekliyor, "Randevu oluşturuldu.", istekSahibi);
    }

    // HEKİM randevu verir (karar a): sadece KENDİ takvimine, randevu doğrudan "Onaylandı" başlar.
    // Hayvan, sahibin e-postası + hayvan Id'si BİRLİKTE doğrulanarak bulunur
    // (sadece Id ile bulunsaydı hekim adresteki Id'yi değiştirerek herhangi bir hayvana randevu verebilirdi).
    public async Task<IslemSonucu<Randevu>> HekimOlusturAsync(
        string? sahipEposta, int hayvanId, int klinikHizmetId, DateTime baslangic, IstekSahibi istekSahibi)
    {
        if (!istekSahibi.VeterinerMi)
        {
            return IslemSonucu<Randevu>.Hata("Bu işlem sadece hekimler içindir.");
        }

        var hayvanlar = await _hayvanService.SahibinHayvanlariAsync(sahipEposta, istekSahibi);
        if (!hayvanlar.BasariliMi)
        {
            return IslemSonucu<Randevu>.Hata(hayvanlar.HataMesaji!);
        }

        var hayvan = hayvanlar.Veri!.FirstOrDefault(h => h.Id == hayvanId);
        if (hayvan == null)
        {
            return IslemSonucu<Randevu>.Hata("Seçilen hayvan bu üyeye ait değil.");
        }

        return await KaydetAsync(hayvan, klinikHizmetId, istekSahibi.VeterinerId!.Value, baslangic,
            RandevuDurumu.Onaylandi, "Hekim tarafından oluşturuldu (onaylı).", istekSahibi);
    }

    // Üye ve hekim için ORTAK kayıt adımları: saat kontrolü, çakışma, kopyalama, geçmiş.
    private async Task<IslemSonucu<Randevu>> KaydetAsync(
        Hayvan hayvan, int klinikHizmetId, int veterinerId, DateTime baslangic,
        RandevuDurumu ilkDurum, string aciklama, IstekSahibi istekSahibi)
    {
        int hayvanId = hayvan.Id;

        var kh = await _musaitlikService.KlinikHizmetGetirAsync(klinikHizmetId);
        if (kh == null)
        {
            return IslemSonucu<Randevu>.Hata("Bu hizmet artık randevuya açık değil.");
        }

        var bitis = baslangic.AddMinutes(kh.SureDakika);

        // SERIALIZABLE işlem: kontrol ile kayıt arasında başka biri aynı saate randevu ekleyemez.
        // İki kişi aynı anda aynı saate basarsa veritabanı birini bekletir / geri çevirir;
        // böylece aynı hekime aynı saatte iki randevu asla yazılmaz.
        await using var islem = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            // 2) Saat hâlâ boş mu? (sayfada gördüğü liste eskimiş olabilir)
            var saatKontrol = await _musaitlikService.SaatUygunMuAsync(klinikHizmetId, veterinerId, baslangic);
            if (!saatKontrol.BasariliMi)
            {
                return IslemSonucu<Randevu>.Hata(saatKontrol.HataMesaji!);
            }

            // 3) Aynı hayvan aynı anda iki yerde olamaz
            bool hayvanMesgul = await _db.Randevular.AnyAsync(r =>
                r.HayvanId == hayvanId
                && baslangic < r.Bitis && bitis > r.Baslangic
                && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi));
            if (hayvanMesgul)
            {
                return IslemSonucu<Randevu>.Hata($"{hayvan.Ad} için bu saatlerde zaten bir randevu var.");
            }

            // 4) Kayıt
            var randevu = new Randevu
            {
                HayvanId = hayvanId,
                VeterinerId = veterinerId,
                KlinikHizmetId = klinikHizmetId,
                Baslangic = baslangic,
                Bitis = bitis,                 // süre kopyalandı
                Ucret = kh.Ucret,              // ücret kopyalandı (5d)
                Durum = ilkDurum,              // üye: Bekliyor, hekim: Onaylandi
                OlusturmaTarihi = DateTime.Now
            };
            _db.Randevular.Add(randevu);

            // Durum geçmişinin ilk satırı (eski durum yok)
            _db.RandevuDurumGecmisleri.Add(new RandevuDurumGecmisi
            {
                Randevu = randevu,
                EskiDurum = null,
                YeniDurum = ilkDurum,
                DegistirenKullaniciId = istekSahibi.KullaniciId,
                Tarih = DateTime.Now,
                Aciklama = aciklama
            });

            await _db.SaveChangesAsync();
            await islem.CommitAsync();
            return IslemSonucu<Randevu>.Basarili(randevu);
        }
        catch (Exception ex) when (ex is DbUpdateException || ex is Microsoft.Data.SqlClient.SqlException)
        {
            // Aynı anda gelen diğer istek kazandı (kilitlenme / çakışma)
            return IslemSonucu<Randevu>.Hata("Seçilen saat az önce doldu. Lütfen başka bir saat seçin.");
        }
    }

    // Hayvan sahibinin tüm randevuları (yeni tarih en üstte)
    public async Task<List<Randevu>> SahibininRandevulariAsync(IstekSahibi istekSahibi)
    {
        return await _db.Randevular
            .Include(r => r.Hayvan)
            .Include(r => r.Veteriner).ThenInclude(v => v.Kullanici)
            .Include(r => r.KlinikHizmet).ThenInclude(kh => kh.Klinik)
            .Include(r => r.KlinikHizmet).ThenInclude(kh => kh.Hizmet)
            .Include(r => r.DurumGecmisi)
            .Where(r => r.Hayvan.SahipId == istekSahibi.KullaniciId)
            .OrderByDescending(r => r.Baslangic)
            .ToListAsync();
    }

    // ARAMA (REST API ve MCP): rolüne göre görebildiği randevular + isteğe bağlı filtreler.
    //   Üye  -> kendi hayvanlarının randevuları
    //   Hekim-> kendi takvimi
    //   Admin-> hepsi
    // LINQ sorgusu adım adım kurulur; sadece dolu gelen filtreler eklenir ve
    // hepsi TEK bir SQL sorgusuna dönüşür (filtreleme veritabanında yapılır, bellekte değil).
    public async Task<List<Randevu>> AraAsync(
        IstekSahibi istekSahibi,
        RandevuDurumu? durum = null,
        DateOnly? baslangic = null,
        DateOnly? bitis = null,
        int? hayvanId = null,
        int? randevuId = null)
    {
        IQueryable<Randevu> sorgu = _db.Randevular;

        // 1) Sahiplik
        if (istekSahibi.UyeMi)
        {
            sorgu = sorgu.Where(r => r.Hayvan.SahipId == istekSahibi.KullaniciId);
        }
        else if (istekSahibi.VeterinerMi)
        {
            sorgu = sorgu.Where(r => r.VeterinerId == istekSahibi.VeterinerId);
        }
        else if (!istekSahibi.AdminMi)
        {
            return new List<Randevu>();
        }

        // 2) Filtreler (boş olanlar sorguya hiç eklenmez)
        if (randevuId != null)
        {
            sorgu = sorgu.Where(r => r.Id == randevuId);
        }
        if (durum != null)
        {
            sorgu = sorgu.Where(r => r.Durum == durum);
        }
        if (hayvanId != null)
        {
            sorgu = sorgu.Where(r => r.HayvanId == hayvanId);
        }
        if (baslangic != null)
        {
            var ilk = baslangic.Value.ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.Baslangic >= ilk);
        }
        if (bitis != null)
        {
            // bitiş günü DAHİL: o günün sonuna kadar
            var son = bitis.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.Baslangic < son);
        }

        // 3) DTO için gereken ilişkiler + sıralama
        return await sorgu
            .Include(r => r.Hayvan)
            .Include(r => r.Veteriner).ThenInclude(v => v.Kullanici)
            .Include(r => r.KlinikHizmet).ThenInclude(kh => kh.Klinik)
            .Include(r => r.KlinikHizmet).ThenInclude(kh => kh.Hizmet)
            .Include(r => r.DurumGecmisi)
            .OrderBy(r => r.Baslangic)
            .ToListAsync();
    }

    // Hayvan sahibi ileri tarihli randevusunu iptal eder.
    // Durum geçişinin geçerli olup olmadığına RandevuOnayService karar verir.
    public async Task<IslemSonucu> SahibiIptalEtAsync(int randevuId, IstekSahibi istekSahibi)
    {
        var randevu = await _db.Randevular
            .FirstOrDefaultAsync(r => r.Id == randevuId && r.Hayvan.SahipId == istekSahibi.KullaniciId);
        if (randevu == null)
        {
            return IslemSonucu.Bulunamadi("Randevu bulunamadı.");
        }

        if (randevu.Baslangic <= DateTime.Now)
        {
            return IslemSonucu.Hata("Geçmiş bir randevu iptal edilemez.");
        }

        var sonuc = _randevuOnayService.DurumuDegistir(
            randevu, RandevuDurumu.IptalEdildi, istekSahibi, "Hayvan sahibi iptal etti.");
        if (!sonuc.BasariliMi)
        {
            return sonuc;
        }

        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // =============================================================
    // GÜNCELLE: randevunun gün/saatini değiştirme
    // KARAR: sadece sahibi, sadece "Bekliyor" ve ileri tarihli randevu.
    //   Onaylanmış randevu değişirse hekimin onayı anlamsızlaşır; o zaman iptal edip yenisi alınır.
    //   Hayvan, hizmet ve hekim aynı kalır; değişen sadece zaman.
    // =============================================================

    // Saati değiştirilebilecek randevu (değilse null). Sayfa ve JSON uç noktası bunu kullanır.
    public async Task<Randevu?> GuncellenebilirRandevuAsync(int randevuId, IstekSahibi istekSahibi)
    {
        if (!istekSahibi.UyeMi)
        {
            return null;
        }

        return await _db.Randevular
            .Include(r => r.Hayvan)
            .Include(r => r.KlinikHizmet).ThenInclude(kh => kh.Hizmet)
            .Include(r => r.KlinikHizmet).ThenInclude(kh => kh.Klinik)
            .Include(r => r.Veteriner).ThenInclude(v => v.Kullanici)
            .FirstOrDefaultAsync(r => r.Id == randevuId
                && r.Hayvan.SahipId == istekSahibi.KullaniciId     // sahiplik
                && r.Durum == RandevuDurumu.Bekliyor
                && r.Baslangic > DateTime.Now);
    }

    public async Task<IslemSonucu> GuncelleAsync(int randevuId, DateTime yeniBaslangic, IstekSahibi istekSahibi)
    {
        var randevu = await GuncellenebilirRandevuAsync(randevuId, istekSahibi);
        if (randevu == null)
        {
            return IslemSonucu.Bulunamadi("Değiştirilebilecek bir randevu bulunamadı. (Sadece onay bekleyen ileri tarihli randevunun saati değişir.)");
        }

        if (yeniBaslangic == randevu.Baslangic)
        {
            return IslemSonucu.Hata("Yeni saat eskisiyle aynı.");
        }

        var kh = await _musaitlikService.KlinikHizmetGetirAsync(randevu.KlinikHizmetId);
        if (kh == null)
        {
            return IslemSonucu.Hata("Bu hizmet artık randevuya açık değil.");
        }
        var yeniBitis = yeniBaslangic.AddMinutes(kh.SureDakika);

        // Oluşturmadaki gibi SERIALIZABLE: kontrol ile kayıt arasında saat kapılmasın
        await using var islem = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            // Aynı kurallar: hekimin boş saati mi? (kendi eski yeri hariç)
            var saatKontrol = await _musaitlikService.SaatUygunMuAsync(
                randevu.KlinikHizmetId, randevu.VeterinerId, yeniBaslangic, haricRandevuId: randevu.Id);
            if (!saatKontrol.BasariliMi)
            {
                return saatKontrol;
            }

            // Hayvanın o saatte başka randevusu var mı? (kendisi hariç)
            bool hayvanMesgul = await _db.Randevular.AnyAsync(r =>
                r.Id != randevu.Id
                && r.HayvanId == randevu.HayvanId
                && yeniBaslangic < r.Bitis && yeniBitis > r.Baslangic
                && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi));
            if (hayvanMesgul)
            {
                return IslemSonucu.Hata($"{randevu.Hayvan.Ad} için bu saatlerde zaten bir randevu var.");
            }

            var eskiBaslangic = randevu.Baslangic;
            randevu.Baslangic = yeniBaslangic;
            randevu.Bitis = yeniBitis;

            // Durum değişmedi ama geçmişe not düşülür: hekim neyin değiştiğini görür
            _db.RandevuDurumGecmisleri.Add(new RandevuDurumGecmisi
            {
                RandevuId = randevu.Id,
                EskiDurum = RandevuDurumu.Bekliyor,
                YeniDurum = RandevuDurumu.Bekliyor,
                DegistirenKullaniciId = istekSahibi.KullaniciId,
                Tarih = DateTime.Now,
                Aciklama = $"Saat değiştirildi: {eskiBaslangic:dd.MM.yyyy HH:mm} → {yeniBaslangic:dd.MM.yyyy HH:mm}"
            });

            await _db.SaveChangesAsync();
            await islem.CommitAsync();
            return IslemSonucu.Basarili();
        }
        catch (Exception ex) when (ex is DbUpdateException || ex is Microsoft.Data.SqlClient.SqlException)
        {
            return IslemSonucu.Hata("Seçilen saat az önce doldu. Lütfen başka bir saat seçin.");
        }
    }
}
