using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Evcil hayvan kayıtları.
//
// SAHİPLİK KURALI (servis katmanında, karar S-b):
//   Üye      -> sadece SahipId'si kendisi olan hayvanlar
//   Veteriner-> sadece KENDİ KLİNİĞİNDE randevusu olmuş hayvanlar
//   Admin    -> hepsi
// Kural dışı bir Id istenirse "bulunamadı" döner (yetkin yok demeyiz;
// böylece başkasına ait bir hayvanın var olduğu bile anlaşılmaz).
//
// MVC, REST API ve MCP bu servisi aynı şekilde çağırır, kural tek yerde durur.
public class HayvanService
{
    private readonly VetKlinikDbContext _db;
    private readonly RandevuOnayService _randevuOnayService;
    private readonly UserManager<Kullanici> _kullaniciYoneticisi;
    private readonly IWebHostEnvironment _ortam;

    // Fotoğraf kuralları: sadece resim uzantıları, en fazla 2 MB
    private static readonly string[] IzinliUzantilar = { ".jpg", ".jpeg", ".png", ".webp" };
    private const long EnFazlaBoyut = 2 * 1024 * 1024;

    public HayvanService(
        VetKlinikDbContext db,
        RandevuOnayService randevuOnayService,
        UserManager<Kullanici> kullaniciYoneticisi,
        IWebHostEnvironment ortam)
    {
        _db = db;
        _randevuOnayService = randevuOnayService;
        _kullaniciYoneticisi = kullaniciYoneticisi;
        _ortam = ortam;
    }

    // Bu isteği yapan kişinin görebileceği hayvanlar (henüz veritabanına gitmeyen sorgu).
    // Diğer tüm metotlar bunun üzerine kurulur.
    private async Task<IQueryable<Hayvan>> GorebilecekleriAsync(IstekSahibi istekSahibi)
    {
        var sorgu = _db.Hayvanlar.Where(h => h.AktifMi);

        if (istekSahibi.AdminMi)
        {
            return sorgu;
        }

        if (istekSahibi.UyeMi)
        {
            return sorgu.Where(h => h.SahipId == istekSahibi.KullaniciId);
        }

        if (istekSahibi.VeterinerMi)
        {
            int klinikId = await _db.Veterinerler
                .Where(v => v.Id == istekSahibi.VeterinerId)
                .Select(v => v.KlinikId)
                .FirstOrDefaultAsync();

            return sorgu.Where(h => h.Randevular.Any(r => r.Veteriner.KlinikId == klinikId));
        }

        // Tanınmayan rol: hiçbir şey göremez
        return sorgu.Where(h => false);
    }

    public async Task<List<Hayvan>> ListeleAsync(IstekSahibi istekSahibi)
    {
        var sorgu = await GorebilecekleriAsync(istekSahibi);

        return await sorgu
            .Include(h => h.Tur)
            .Include(h => h.Sahip)
            .OrderBy(h => h.Ad)
            .ToListAsync();
    }

    public async Task<Hayvan?> GetirAsync(int id, IstekSahibi istekSahibi)
    {
        var sorgu = await GorebilecekleriAsync(istekSahibi);

        return await sorgu
            .Include(h => h.Tur)
            .Include(h => h.Sahip)
            .FirstOrDefaultAsync(h => h.Id == id);
    }

    // Hayvanı kim ekleyebilir? (karar: üye ve hekim)
    //   Üye    -> sahibi HER ZAMAN kendisidir; sahipEposta dikkate alınmaz
    //             (formdan SahipId alınmaz, yoksa üye başkası adına hayvan ekleyebilirdi).
    //   Hekim  -> sahibin e-postasını yazar. KARAR: sahip önceden ÜYE OLMALI;
    //             hekim hesap açmaz, sadece kayıtlı bir üyeyi bulur.
    public async Task<IslemSonucu<Hayvan>> EkleAsync(
        IstekSahibi istekSahibi, string? sahipEposta,
        string ad, int turId, string? irk, DateOnly dogumTarihi, decimal kilo)
    {
        string sahipId;

        if (istekSahibi.UyeMi)
        {
            sahipId = istekSahibi.KullaniciId;
        }
        else if (istekSahibi.VeterinerMi)
        {
            var sahipSonucu = await UyeyiBulAsync(sahipEposta);
            if (!sahipSonucu.BasariliMi)
            {
                return IslemSonucu<Hayvan>.Hata(sahipSonucu.HataMesaji!);
            }
            sahipId = sahipSonucu.Veri!.Id;
        }
        else
        {
            return IslemSonucu<Hayvan>.Hata("Hayvanı sadece sahibi veya hekim ekleyebilir.");
        }

        var kontrol = await KontrolEtAsync(turId, dogumTarihi);
        if (!kontrol.BasariliMi)
        {
            return IslemSonucu<Hayvan>.Hata(kontrol.HataMesaji!);
        }

        var hayvan = new Hayvan
        {
            SahipId = sahipId,
            Ad = ad.Trim(),
            TurId = turId,
            Irk = string.IsNullOrWhiteSpace(irk) ? null : irk.Trim(),
            DogumTarihi = dogumTarihi,
            Kilo = kilo
        };
        _db.Hayvanlar.Add(hayvan);
        await _db.SaveChangesAsync();

        return IslemSonucu<Hayvan>.Basarili(hayvan);
    }

    // Sahibi, kliniğinde randevusu olan hekim ve admin düzenleyebilir
    // (GetirAsync zaten sadece görebileceklerini döndürür).
    public async Task<IslemSonucu> GuncelleAsync(
        int id, IstekSahibi istekSahibi, string ad, int turId, string? irk, DateOnly dogumTarihi, decimal kilo)
    {
        var hayvan = await GetirAsync(id, istekSahibi);
        if (hayvan == null)
        {
            return IslemSonucu.Bulunamadi("Hayvan bulunamadı.");
        }

        var kontrol = await KontrolEtAsync(turId, dogumTarihi);
        if (!kontrol.BasariliMi)
        {
            return kontrol;
        }

        hayvan.Ad = ad.Trim();
        hayvan.TurId = turId;
        hayvan.Irk = string.IsNullOrWhiteSpace(irk) ? null : irk.Trim();
        hayvan.DogumTarihi = dogumTarihi;
        hayvan.Kilo = kilo;

        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Hayvanın fotoğrafını yükler / değiştirir. SADECE SAHİBİ yapabilir.
    // Dosya wwwroot/uploads/hayvanlar altına RASTGELE bir adla kaydedilir:
    // kullanıcının verdiği dosya adı hiç kullanılmaz (../ gibi hileler ve aynı ad çakışması olmaz).
    public async Task<IslemSonucu> FotografKaydetAsync(int id, IstekSahibi istekSahibi, IFormFile? dosya)
    {
        if (!istekSahibi.UyeMi)
        {
            return IslemSonucu.Hata("Fotoğrafı sadece hayvanın sahibi yükleyebilir.");
        }

        var hayvan = await GetirAsync(id, istekSahibi);   // üye için sadece kendi hayvanı gelir
        if (hayvan == null)
        {
            return IslemSonucu.Bulunamadi("Hayvan bulunamadı.");
        }

        if (dosya == null || dosya.Length == 0)
        {
            return IslemSonucu.Hata("Bir fotoğraf seçin.");
        }
        if (dosya.Length > EnFazlaBoyut)
        {
            return IslemSonucu.Hata("Fotoğraf en fazla 2 MB olabilir.");
        }

        string uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
        if (!IzinliUzantilar.Contains(uzanti))
        {
            return IslemSonucu.Hata("Sadece JPG, PNG veya WEBP yükleyebilirsiniz.");
        }

        string klasor = Path.Combine(_ortam.WebRootPath, "uploads", "hayvanlar");
        Directory.CreateDirectory(klasor);

        string yeniAd = $"{Guid.NewGuid():N}{uzanti}";
        using (var akis = new FileStream(Path.Combine(klasor, yeniAd), FileMode.Create))
        {
            await dosya.CopyToAsync(akis);
        }

        // Eski fotoğraf varsa diskten sil (yer kaplamasın)
        if (hayvan.FotografYolu != null)
        {
            string eski = Path.Combine(_ortam.WebRootPath, hayvan.FotografYolu.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(eski))
            {
                File.Delete(eski);
            }
        }

        hayvan.FotografYolu = $"/uploads/hayvanlar/{yeniAd}";
        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    public async Task<int> IleriTarihliRandevuSayisiAsync(int id)
    {
        return await _randevuOnayService.IleriTarihliAktifRandevular()
            .Where(r => r.HayvanId == id)
            .CountAsync();
    }

    // Hayvan kaydını kaldırma: sadece SAHİBİ (ve admin). Hekim kaldıramaz.
    // Klinik / hekim kaldırmadaki kuralın aynısı: ileri tarihli randevuları iptal edilir.
    public async Task<IslemSonucu<int>> PasifYapAsync(int id, IstekSahibi istekSahibi)
    {
        var hayvan = await GetirAsync(id, istekSahibi);
        if (hayvan == null)
        {
            return IslemSonucu<int>.Bulunamadi("Hayvan bulunamadı.");
        }

        if (istekSahibi.VeterinerMi)
        {
            return IslemSonucu<int>.Hata("Hayvan kaydını sadece sahibi kaldırabilir.");
        }

        var iptalEdilecekler = await _randevuOnayService.IleriTarihliAktifRandevular()
            .Where(r => r.HayvanId == id)
            .ToListAsync();

        var iptal = _randevuOnayService.TopluIptalEt(iptalEdilecekler, istekSahibi,
            $"\"{hayvan.Ad}\" kaydı sahibi tarafından kaldırıldı.");
        if (!iptal.BasariliMi)
        {
            return IslemSonucu<int>.Hata(iptal.HataMesaji!);
        }

        hayvan.AktifMi = false;

        // Randevu iptalleri ve pasif yapma tek SaveChanges = tek işlem
        await _db.SaveChangesAsync();
        return IslemSonucu<int>.Basarili(iptalEdilecekler.Count);
    }

    // Hekim randevu verirken: e-postası verilen ÜYENİN aktif hayvanları.
    // (Hekim yeni kaydettiği, henüz randevusu olmayan hayvanı normalde göremez;
    //  e-postayı bilmesi, sahibin kliniğe gelmiş olduğunu gösterir.)
    public async Task<IslemSonucu<List<Hayvan>>> SahibinHayvanlariAsync(string? sahipEposta, IstekSahibi istekSahibi)
    {
        if (!istekSahibi.VeterinerMi)
        {
            return IslemSonucu<List<Hayvan>>.Hata("Bu işlem sadece hekimler içindir.");
        }

        var sahip = await UyeyiBulAsync(sahipEposta);
        if (!sahip.BasariliMi)
        {
            return IslemSonucu<List<Hayvan>>.Hata(sahip.HataMesaji!);
        }

        var hayvanlar = await _db.Hayvanlar
            .Include(h => h.Tur)
            .Where(h => h.AktifMi && h.SahipId == sahip.Veri!.Id)
            .OrderBy(h => h.Ad)
            .ToListAsync();

        return IslemSonucu<List<Hayvan>>.Basarili(hayvanlar);
    }

    // Hekimin yazdığı e-postadan sahibi bulur. Sahip "Uye" rolünde olmalı:
    // hekim, admin'in veya başka bir hekimin hesabına hayvan ekleyemez.
    private async Task<IslemSonucu<Kullanici>> UyeyiBulAsync(string? eposta)
    {
        if (string.IsNullOrWhiteSpace(eposta))
        {
            return IslemSonucu<Kullanici>.Hata("Sahibin e-posta adresini girin.");
        }

        var kullanici = await _kullaniciYoneticisi.FindByEmailAsync(eposta.Trim());
        if (kullanici == null || !await _kullaniciYoneticisi.IsInRoleAsync(kullanici, Roller.Uye))
        {
            return IslemSonucu<Kullanici>.Hata(
                "Bu e-postayla kayıtlı bir üye yok. Sahibin önce siteden üye olması gerekiyor.");
        }

        return IslemSonucu<Kullanici>.Basarili(kullanici);
    }

    // Ekleme ve güncellemede ortak kurallar
    private async Task<IslemSonucu> KontrolEtAsync(int turId, DateOnly dogumTarihi)
    {
        bool turVar = await _db.Turler.AnyAsync(t => t.Id == turId && t.AktifMi);
        if (!turVar)
        {
            return IslemSonucu.Hata("Geçerli bir tür seçin.");
        }

        if (dogumTarihi > DateOnly.FromDateTime(DateTime.Today))
        {
            return IslemSonucu.Hata("Doğum tarihi ileri bir tarih olamaz.");
        }

        return IslemSonucu.Basarili();
    }
}
