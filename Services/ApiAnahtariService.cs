using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Kişisel API anahtarlarını oluşturur, listeler, iptal eder ve gelen anahtarı doğrular.
public class ApiAnahtariService
{
    // Bir kullanıcının aynı anda en fazla kaç aktif anahtarı olabilir
    public const int EnFazlaAktifAnahtar = 5;

    private readonly VetKlinikDbContext _db;

    public ApiAnahtariService(VetKlinikDbContext db)
    {
        _db = db;
    }

    public async Task<List<ApiAnahtari>> ListeleAsync(string kullaniciId)
    {
        return await _db.ApiAnahtarlari
            .Where(a => a.KullaniciId == kullaniciId)
            .OrderBy(a => a.IptalEdildiMi)
            .ThenByDescending(a => a.OlusturmaTarihi)
            .ToListAsync();
    }

    // Yeni anahtar üretir. Dönen metin anahtarın KENDİSİDİR; sadece bu an gösterilir,
    // veritabanına yalnızca özeti yazılır.
    public async Task<IslemSonucu<string>> OlusturAsync(string kullaniciId, string ad)
    {
        int aktifSayisi = await _db.ApiAnahtarlari
            .CountAsync(a => a.KullaniciId == kullaniciId && !a.IptalEdildiMi);
        if (aktifSayisi >= EnFazlaAktifAnahtar)
        {
            return IslemSonucu<string>.Hata(
                $"En fazla {EnFazlaAktifAnahtar} aktif anahtarınız olabilir. Kullanmadığınız birini iptal edin.");
        }

        // 32 rastgele bayt -> 64 karakter hex. Başına "vk_" (VetKlinik) eklenir, böylece
        // bir yerde görülünce bunun bir VetKlinik anahtarı olduğu anlaşılır.
        string anahtar = "vk_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

        _db.ApiAnahtarlari.Add(new ApiAnahtari
        {
            KullaniciId = kullaniciId,
            Ad = ad.Trim(),
            Ozet = OzetAl(anahtar),
            Onek = anahtar[..10],
            OlusturmaTarihi = DateTime.Now
        });
        await _db.SaveChangesAsync();

        return IslemSonucu<string>.Basarili(anahtar);
    }

    // Sadece kendi anahtarını iptal edebilir (başkasının Id'si -> bulunamadı)
    public async Task<IslemSonucu> IptalEtAsync(int id, string kullaniciId)
    {
        var anahtar = await _db.ApiAnahtarlari
            .FirstOrDefaultAsync(a => a.Id == id && a.KullaniciId == kullaniciId);
        if (anahtar == null)
        {
            return IslemSonucu.Bulunamadi("Anahtar bulunamadı.");
        }

        anahtar.IptalEdildiMi = true;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Gelen anahtarın sahibini bulur (iptal edilmişse null). Son kullanım zamanını da günceller.
    public async Task<Kullanici?> SahibiniBulAsync(string anahtar)
    {
        string ozet = OzetAl(anahtar);
        var kayit = await _db.ApiAnahtarlari
            .Include(a => a.Kullanici)
            .FirstOrDefaultAsync(a => a.Ozet == ozet && !a.IptalEdildiMi);
        if (kayit == null)
        {
            return null;
        }

        kayit.SonKullanim = DateTime.Now;
        await _db.SaveChangesAsync();
        return kayit.Kullanici;
    }

    private static string OzetAl(string anahtar)
    {
        byte[] ozet = SHA256.HashData(Encoding.UTF8.GetBytes(anahtar));
        return Convert.ToHexString(ozet).ToLowerInvariant();
    }
}
