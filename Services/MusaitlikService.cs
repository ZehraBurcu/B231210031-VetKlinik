using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// "Hangi hekim, hangi gün, saat kaçta boş?" sorusunun cevabı (iş bazlı servis).
// Randevu ALMAZ, sadece hesaplar. Hem randevu sayfası (boş saatleri listelemek için)
// hem RandevuAlmaService (kaydetmeden önce son kontrol için) bu servisi kullanır;
// böylece "boş saat" kuralı tek yerde durur. MCP'deki uygun_saatler aracı da bunu çağıracak.
//
// KURALLAR (mimari kararlar):
//   5a) Klinik ve hekim için haftalık saatler, bir günde birden fazla aralık olabilir.
//   5b) Aday başlangıç saatleri 15 dakikada bir üretilir.
//   5c) "Bekliyor" ve "Onaylandı" randevular saati doldurur; reddedilen / iptal edilen boşaltır.
//   5e) Klinik saati ile hekim saatinin KESİŞİMİ alınır: klinik kapalıyken randevu verilmez.
//   + Klinik tatili veya hekim izni olan gün tamamen kapalıdır.
//   + Çakışma hizmet süresiyle hesaplanır: 09:00'da 30 dk'lık randevu 09:00-09:30'u doldurur.
public class MusaitlikService
{
    public const int AdimDakika = 15;
    public const int EnFazlaKacGunSonrasi = 30;

    private readonly VetKlinikDbContext _db;

    public MusaitlikService(VetKlinikDbContext db)
    {
        _db = db;
    }

    // Randevu alınabilen tüm hizmetler: klinik, hizmet ve klinik-hizmet satırı aktif olmalı.
    public async Task<List<KlinikHizmet>> RandevuyaAcikHizmetlerAsync()
    {
        return await _db.KlinikHizmetler
            .Include(kh => kh.Klinik)
            .Include(kh => kh.Hizmet)
            .Where(kh => kh.AktifMi && kh.Klinik.AktifMi && kh.Hizmet.AktifMi)
            .OrderBy(kh => kh.Klinik.Ad)
            .ThenBy(kh => kh.Hizmet.Ad)
            .ToListAsync();
    }

    // Hekimin verebildiği hizmetler: kendi kliniğinin hizmetleri, uzmanlık gerekiyorsa sahip olduğu
    public async Task<List<KlinikHizmet>> HekiminHizmetleriAsync(int veterinerId)
    {
        var hekim = await _db.Veterinerler
            .Include(v => v.Uzmanliklar)
            .FirstOrDefaultAsync(v => v.Id == veterinerId && v.AktifMi);
        if (hekim == null)
        {
            return new List<KlinikHizmet>();
        }

        var uzmanlikIdleri = hekim.Uzmanliklar.Select(u => u.Id).ToList();

        return await _db.KlinikHizmetler
            .Include(kh => kh.Hizmet)
            .Where(kh => kh.KlinikId == hekim.KlinikId
                && kh.AktifMi && kh.Klinik.AktifMi && kh.Hizmet.AktifMi
                && (kh.Hizmet.GerekenUzmanlikId == null || uzmanlikIdleri.Contains(kh.Hizmet.GerekenUzmanlikId.Value)))
            .OrderBy(kh => kh.Hizmet.Ad)
            .ToListAsync();
    }

    public async Task<KlinikHizmet?> KlinikHizmetGetirAsync(int klinikHizmetId)
    {
        return await _db.KlinikHizmetler
            .Include(kh => kh.Klinik)
            .Include(kh => kh.Hizmet)
            .FirstOrDefaultAsync(kh => kh.Id == klinikHizmetId
                && kh.AktifMi && kh.Klinik.AktifMi && kh.Hizmet.AktifMi);
    }

    // Bu hizmeti verebilen hekimler:
    //   - o klinikte çalışan aktif hekimler
    //   - hizmet bir uzmanlık gerektiriyorsa, sadece o uzmanlığa sahip olanlar
    public async Task<List<Veteriner>> UygunHekimlerAsync(int klinikHizmetId)
    {
        var kh = await KlinikHizmetGetirAsync(klinikHizmetId);
        if (kh == null)
        {
            return new List<Veteriner>();
        }

        int? gerekenUzmanlikId = kh.Hizmet.GerekenUzmanlikId;

        return await _db.Veterinerler
            .Include(v => v.Kullanici)
            .Where(v => v.AktifMi && v.KlinikId == kh.KlinikId)
            .Where(v => gerekenUzmanlikId == null || v.Uzmanliklar.Any(u => u.Id == gerekenUzmanlikId))
            .OrderBy(v => v.Kullanici.Ad)
            .ToListAsync();
    }

    // Bir hizmet için o gün boş saati olan TÜM hekimler ve saatleri
    // (MCP uygun_saatler ve GET /api/musaitlik hekim seçilmeden çağrılınca).
    // Her hekim için aşağıdaki BosSaatlerAsync kullanılır; kural tek yerde kalır.
    public async Task<IslemSonucu<List<HekiminBosSaatleri>>> TumHekimlerinBosSaatleriAsync(int klinikHizmetId, DateOnly gun)
    {
        if (await KlinikHizmetGetirAsync(klinikHizmetId) == null)
        {
            return IslemSonucu<List<HekiminBosSaatleri>>.Bulunamadi("Hizmet bulunamadı.");
        }

        var sonuc = new List<HekiminBosSaatleri>();
        foreach (var hekim in await UygunHekimlerAsync(klinikHizmetId))
        {
            var saatler = await BosSaatlerAsync(klinikHizmetId, hekim.Id, gun);
            if (!saatler.BasariliMi)
            {
                // Gün kuralı (geçmiş / 30 günden sonrası) tüm hekimler için aynıdır: hatayı aynen döndür
                return IslemSonucu<List<HekiminBosSaatleri>>.Hata(saatler.HataMesaji!);
            }
            if (saatler.Veri!.Count > 0)
            {
                sonuc.Add(new HekiminBosSaatleri(
                    hekim.Id,
                    $"Dr. {hekim.Kullanici.Ad} {hekim.Kullanici.Soyad}",
                    saatler.Veri.Select(s => s.ToString("HH:mm")).ToList()));
            }
        }
        return IslemSonucu<List<HekiminBosSaatleri>>.Basarili(sonuc);
    }

    // Bir hekimin bir gündeki BOŞ başlangıç saatleri (bu hizmetin süresine göre).
    // haricRandevuId: saati değiştirilen randevunun KENDİ yeri dolu sayılmaz
    // (yoksa 10:00'daki randevu 10:15'e kaydırılamazdı, kendisiyle çakışırdı).
    public async Task<IslemSonucu<List<DateTime>>> BosSaatlerAsync(int klinikHizmetId, int veterinerId, DateOnly gun, int? haricRandevuId = null)
    {
        // --- 1) Hizmet ve hekim geçerli mi? ---
        var kh = await KlinikHizmetGetirAsync(klinikHizmetId);
        if (kh == null)
        {
            return IslemSonucu<List<DateTime>>.Hata("Bu hizmet artık randevuya açık değil.");
        }

        var hekimler = await UygunHekimlerAsync(klinikHizmetId);
        if (!hekimler.Any(v => v.Id == veterinerId))
        {
            return IslemSonucu<List<DateTime>>.Hata("Seçilen hekim bu hizmeti vermiyor.");
        }

        // --- 2) Gün, randevu alınabilecek aralıkta mı? ---
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        if (gun < bugun || gun > bugun.AddDays(EnFazlaKacGunSonrasi))
        {
            return IslemSonucu<List<DateTime>>.Hata(
                $"Randevu bugünden itibaren en fazla {EnFazlaKacGunSonrasi} gün sonrası için alınabilir.");
        }

        var bosSaatler = new List<DateTime>();

        // --- 3) Klinik tatili veya hekim izni var mı? Varsa gün tamamen kapalı. ---
        bool kapali = await _db.KapaliGunler.AnyAsync(k =>
            (k.KlinikId == kh.KlinikId || k.VeterinerId == veterinerId) &&
            k.BaslangicTarihi <= gun && k.BitisTarihi >= gun);
        if (kapali)
        {
            return IslemSonucu<List<DateTime>>.Basarili(bosSaatler);
        }

        // --- 4) O günün klinik saatleri ve hekim saatleri ---
        var klinikSaatleri = await _db.CalismaSaatleri
            .Where(s => s.KlinikId == kh.KlinikId && s.Gun == gun.DayOfWeek)
            .ToListAsync();
        var hekimSaatleri = await _db.CalismaSaatleri
            .Where(s => s.VeterinerId == veterinerId && s.Gun == gun.DayOfWeek)
            .ToListAsync();

        // --- 5) Hekimin o gün saat dolduran randevuları (kural 5c) ---
        var gunBasi = gun.ToDateTime(TimeOnly.MinValue);
        var ertesiGun = gunBasi.AddDays(1);
        var doluAraliklar = await _db.Randevular
            .Where(r => r.VeterinerId == veterinerId
                && r.Id != haricRandevuId
                && r.Baslangic < ertesiGun && r.Bitis > gunBasi
                && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi))
            .Select(r => new { r.Baslangic, r.Bitis })
            .ToListAsync();

        var simdi = DateTime.Now;

        // --- 6) Her (klinik aralığı x hekim aralığı) kesişiminde 15 dk'da bir aday üret ---
        foreach (var klinikAraligi in klinikSaatleri)
        {
            foreach (var hekimAraligi in hekimSaatleri)
            {
                // Kesişim (kural 5e): geç başlayanın başı, erken bitenin sonu
                var kesisimBas = klinikAraligi.Baslangic > hekimAraligi.Baslangic ? klinikAraligi.Baslangic : hekimAraligi.Baslangic;
                var kesisimBit = klinikAraligi.Bitis < hekimAraligi.Bitis ? klinikAraligi.Bitis : hekimAraligi.Bitis;
                if (kesisimBas >= kesisimBit)
                {
                    continue; // bu iki aralık hiç örtüşmüyor
                }

                var aday = gun.ToDateTime(kesisimBas);
                var sinir = gun.ToDateTime(kesisimBit);

                // Hizmet bu aralığın içinde bitmeli
                while (aday.AddMinutes(kh.SureDakika) <= sinir)
                {
                    var adayBitis = aday.AddMinutes(kh.SureDakika);

                    // Çakışma formülü: yeniBas < mevcutBit VE yeniBit > mevcutBas
                    bool cakisiyor = doluAraliklar.Any(d => aday < d.Bitis && adayBitis > d.Baslangic);

                    if (aday > simdi && !cakisiyor)
                    {
                        bosSaatler.Add(aday);
                    }

                    aday = aday.AddMinutes(AdimDakika);
                }
            }
        }

        bosSaatler.Sort();
        return IslemSonucu<List<DateTime>>.Basarili(bosSaatler);
    }

    // RandevuAlmaService kaydetmeden hemen önce bunu çağırır: seçilen saat hâlâ boş mu?
    // Kural tekrar yazılmaz; "boş saatler listesinde var mı?" diye bakılır.
    public async Task<IslemSonucu> SaatUygunMuAsync(int klinikHizmetId, int veterinerId, DateTime baslangic, int? haricRandevuId = null)
    {
        var sonuc = await BosSaatlerAsync(klinikHizmetId, veterinerId, DateOnly.FromDateTime(baslangic), haricRandevuId);
        if (!sonuc.BasariliMi)
        {
            return IslemSonucu.Hata(sonuc.HataMesaji!);
        }

        if (!sonuc.Veri!.Contains(baslangic))
        {
            return IslemSonucu.Hata("Seçilen saat artık boş değil. Lütfen başka bir saat seçin.");
        }

        return IslemSonucu.Basarili();
    }
}
