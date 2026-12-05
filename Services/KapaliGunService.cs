using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Kapalı günler (klinik tatilleri ve hekim izinleri). KapaliGun TEK tablo olduğu için
// ikisi de bu TEK servisten yönetilir (CalismaSaatiService ile aynı desen).
//
// KARAR: Kapalı gün eklenince o tarihlerdeki ileri tarihli randevular otomatik iptal edilir
//        ve durum geçmişine nedeni yazılır (klinik kapatma ile aynı kural).
public class KapaliGunService
{
    private readonly VetKlinikDbContext _db;
    private readonly RandevuOnayService _randevuOnayService;

    public KapaliGunService(VetKlinikDbContext db, RandevuOnayService randevuOnayService)
    {
        _db = db;
        _randevuOnayService = randevuOnayService;
    }

    public async Task<List<KapaliGun>> KlinikKapaliGunleriAsync(int klinikId)
    {
        return await _db.KapaliGunler
            .Where(g => g.KlinikId == klinikId)
            .OrderBy(g => g.BaslangicTarihi)
            .ToListAsync();
    }

    public async Task<List<KapaliGun>> VeterinerKapaliGunleriAsync(int veterinerId)
    {
        return await _db.KapaliGunler
            .Where(g => g.VeterinerId == veterinerId)
            .OrderBy(g => g.BaslangicTarihi)
            .ToListAsync();
    }

    // ---------------- ONAY EKRANI İÇİN: kaç randevu iptal edilecek? ----------------

    public async Task<int> KlinikIcinEtkilenecekSayiAsync(int klinikId, DateOnly baslangic, DateOnly bitis)
    {
        return await KlinikRandevulari(klinikId, baslangic, bitis).CountAsync();
    }

    public async Task<int> VeterinerIcinEtkilenecekSayiAsync(int veterinerId, DateOnly baslangic, DateOnly bitis)
    {
        return await VeterinerRandevulari(veterinerId, baslangic, bitis).CountAsync();
    }

    // ---------------- EKLEME ----------------

    public async Task<IslemSonucu<int>> KlinikIcinEkleAsync(
        int klinikId, DateOnly baslangic, DateOnly bitis, string? aciklama, IstekSahibi istekSahibi)
    {
        var klinik = await _db.Klinikler.FirstOrDefaultAsync(k => k.Id == klinikId && k.AktifMi);
        if (klinik == null)
        {
            return IslemSonucu<int>.Bulunamadi("Klinik bulunamadı.");
        }

        var mevcutlar = await KlinikKapaliGunleriAsync(klinikId);
        var kontrol = TarihKontrol(baslangic, bitis, mevcutlar);
        if (!kontrol.BasariliMi)
        {
            return IslemSonucu<int>.Hata(kontrol.HataMesaji!);
        }

        var iptalEdilecekler = await KlinikRandevulari(klinikId, baslangic, bitis).ToListAsync();
        string neden = $"\"{klinik.Ad}\" kliniği {baslangic:dd.MM.yyyy}-{bitis:dd.MM.yyyy} tarihlerinde kapalı"
                       + (string.IsNullOrWhiteSpace(aciklama) ? "." : $" ({aciklama.Trim()}).");

        var iptal = _randevuOnayService.TopluIptalEt(iptalEdilecekler, istekSahibi, neden);
        if (!iptal.BasariliMi)
        {
            return IslemSonucu<int>.Hata(iptal.HataMesaji!);
        }

        _db.KapaliGunler.Add(new KapaliGun
        {
            KlinikId = klinikId,
            BaslangicTarihi = baslangic,
            BitisTarihi = bitis,
            Aciklama = aciklama?.Trim()
        });

        // Kapalı gün + tüm iptaller TEK seferde kaydedilir
        await _db.SaveChangesAsync();
        return IslemSonucu<int>.Basarili(iptalEdilecekler.Count);
    }

    public async Task<IslemSonucu<int>> VeterinerIcinEkleAsync(
        int veterinerId, DateOnly baslangic, DateOnly bitis, string? aciklama, IstekSahibi istekSahibi)
    {
        bool veterinerVar = await _db.Veterinerler.AnyAsync(v => v.Id == veterinerId && v.AktifMi);
        if (!veterinerVar)
        {
            return IslemSonucu<int>.Bulunamadi("Hekim bulunamadı.");
        }

        var mevcutlar = await VeterinerKapaliGunleriAsync(veterinerId);
        var kontrol = TarihKontrol(baslangic, bitis, mevcutlar);
        if (!kontrol.BasariliMi)
        {
            return IslemSonucu<int>.Hata(kontrol.HataMesaji!);
        }

        var iptalEdilecekler = await VeterinerRandevulari(veterinerId, baslangic, bitis).ToListAsync();
        string neden = $"Hekim {baslangic:dd.MM.yyyy}-{bitis:dd.MM.yyyy} tarihlerinde izinli"
                       + (string.IsNullOrWhiteSpace(aciklama) ? "." : $" ({aciklama.Trim()}).");

        var iptal = _randevuOnayService.TopluIptalEt(iptalEdilecekler, istekSahibi, neden);
        if (!iptal.BasariliMi)
        {
            return IslemSonucu<int>.Hata(iptal.HataMesaji!);
        }

        _db.KapaliGunler.Add(new KapaliGun
        {
            VeterinerId = veterinerId,
            BaslangicTarihi = baslangic,
            BitisTarihi = bitis,
            Aciklama = aciklama?.Trim()
        });

        await _db.SaveChangesAsync();
        return IslemSonucu<int>.Basarili(iptalEdilecekler.Count);
    }

    // Kapalı gün gerçekten silinir. Daha önce iptal edilen randevular geri gelmez
    // (iptal son durumdur); sadece o tarihler yeniden randevuya açılır.
    public async Task<IslemSonucu> SilAsync(int id)
    {
        var kapaliGun = await _db.KapaliGunler.FindAsync(id);
        if (kapaliGun == null)
        {
            return IslemSonucu.Bulunamadi("Kapalı gün bulunamadı.");
        }

        _db.KapaliGunler.Remove(kapaliGun);
        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // ---------------- YARDIMCILAR ----------------

    // Kliniğin bu tarih aralığındaki ileri tarihli aktif randevuları
    private IQueryable<Randevu> KlinikRandevulari(int klinikId, DateOnly baslangic, DateOnly bitis)
    {
        var (aralikBasi, aralikSonu) = GunAraligi(baslangic, bitis);

        return _randevuOnayService.IleriTarihliAktifRandevular()
            .Where(r => r.KlinikHizmet.KlinikId == klinikId &&
                        r.Baslangic >= aralikBasi &&
                        r.Baslangic < aralikSonu);
    }

    // Hekimin bu tarih aralığındaki ileri tarihli aktif randevuları
    private IQueryable<Randevu> VeterinerRandevulari(int veterinerId, DateOnly baslangic, DateOnly bitis)
    {
        var (aralikBasi, aralikSonu) = GunAraligi(baslangic, bitis);

        return _randevuOnayService.IleriTarihliAktifRandevular()
            .Where(r => r.VeterinerId == veterinerId &&
                        r.Baslangic >= aralikBasi &&
                        r.Baslangic < aralikSonu);
    }

    // 30.03 - 01.04 aralığı -> 30.03 00:00 (dahil) ile 02.04 00:00 (hariç) arası
    private static (DateTime, DateTime) GunAraligi(DateOnly baslangic, DateOnly bitis)
    {
        return (baslangic.ToDateTime(TimeOnly.MinValue),
                bitis.AddDays(1).ToDateTime(TimeOnly.MinValue));
    }

    // Tarihler geçerli mi, aynı sahibin başka bir kapalı günüyle çakışıyor mu?
    private static IslemSonucu TarihKontrol(DateOnly baslangic, DateOnly bitis, List<KapaliGun> mevcutlar)
    {
        if (bitis < baslangic)
        {
            return IslemSonucu.Hata("Bitiş tarihi başlangıç tarihinden önce olamaz.");
        }

        if (baslangic < DateOnly.FromDateTime(DateTime.Today))
        {
            return IslemSonucu.Hata("Geçmiş bir tarih için kapalı gün eklenemez.");
        }

        // Tarih aralıkları için de aynı çakışma mantığı (günler dahil olduğu için <= kullanılır)
        var cakisan = mevcutlar.FirstOrDefault(g => baslangic <= g.BitisTarihi && bitis >= g.BaslangicTarihi);
        if (cakisan != null)
        {
            return IslemSonucu.Hata(
                $"Bu tarihler mevcut {cakisan.BaslangicTarihi:dd.MM.yyyy}-{cakisan.BitisTarihi:dd.MM.yyyy} kapalı günüyle çakışıyor.");
        }

        return IslemSonucu.Basarili();
    }
}
