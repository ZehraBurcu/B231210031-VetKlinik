using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Haftalık çalışma aralıkları. Saatler TEK tabloda durduğu için (CalismaSaati)
// klinik ve hekim saatleri de bu TEK servisten yönetilir.
//
// Kurallar:
//  1) Bitiş saati başlangıçtan sonra olmalı
//  2) Aynı sahibin aynı günündeki aralıklar çakışamaz
//  3) KARAR 5e (kayıt anı): hekimin aralığı, kliniğin o günkü saatlerinden birinin İÇİNDE olmalı
//     (Randevu hesabında ayrıca klinik ve hekim saatlerinin kesişimi alınacak.)
public class CalismaSaatiService
{
    private readonly VetKlinikDbContext _db;

    public CalismaSaatiService(VetKlinikDbContext db)
    {
        _db = db;
    }

    // Haftanın Pazartesi'den başlayan sırası (C#'ta DayOfWeek Pazar=0 ile başlar)
    public static int GunSirasi(DayOfWeek gun) => ((int)gun + 6) % 7;

    public async Task<List<CalismaSaati>> KlinikSaatleriAsync(int klinikId)
    {
        var saatler = await _db.CalismaSaatleri
            .Where(s => s.KlinikId == klinikId)
            .ToListAsync();

        return Sirala(saatler);
    }

    public async Task<List<CalismaSaati>> VeterinerSaatleriAsync(int veterinerId)
    {
        var saatler = await _db.CalismaSaatleri
            .Where(s => s.VeterinerId == veterinerId)
            .ToListAsync();

        return Sirala(saatler);
    }

    public async Task<IslemSonucu> KlinikSaatiEkleAsync(int klinikId, DayOfWeek gun, TimeOnly baslangic, TimeOnly bitis)
    {
        bool klinikVar = await _db.Klinikler.AnyAsync(k => k.Id == klinikId && k.AktifMi);
        if (!klinikVar)
        {
            return IslemSonucu.Bulunamadi("Klinik bulunamadı.");
        }

        var ayniGundekiler = await _db.CalismaSaatleri
            .Where(s => s.KlinikId == klinikId && s.Gun == gun)
            .ToListAsync();

        var kontrol = AralikKontrol(baslangic, bitis, ayniGundekiler);
        if (!kontrol.BasariliMi)
        {
            return kontrol;
        }

        _db.CalismaSaatleri.Add(new CalismaSaati
        {
            KlinikId = klinikId,
            Gun = gun,
            Baslangic = baslangic,
            Bitis = bitis
        });
        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    public async Task<IslemSonucu> VeterinerSaatiEkleAsync(int veterinerId, DayOfWeek gun, TimeOnly baslangic, TimeOnly bitis)
    {
        var veteriner = await _db.Veterinerler
            .FirstOrDefaultAsync(v => v.Id == veterinerId && v.AktifMi);
        if (veteriner == null)
        {
            return IslemSonucu.Bulunamadi("Hekim bulunamadı.");
        }

        var ayniGundekiler = await _db.CalismaSaatleri
            .Where(s => s.VeterinerId == veterinerId && s.Gun == gun)
            .ToListAsync();

        var kontrol = AralikKontrol(baslangic, bitis, ayniGundekiler);
        if (!kontrol.BasariliMi)
        {
            return kontrol;
        }

        // KARAR 5e (güncellendi): hekim aralığı kliniğin o günkü AÇILIŞ-KAPANIŞ sınırı içinde olmalı.
        // Öğle arası gibi boşluklar SORUN DEĞİL: hekim "09:00-18:00" girebilir; boş saat hesabı
        // (MusaitlikService) zaten klinik ∩ hekim kesişimini aldığı için 12:00-13:00'e randevu verilmez.
        var klinikAraliklari = await _db.CalismaSaatleri
            .Where(s => s.KlinikId == veteriner.KlinikId && s.Gun == gun)
            .ToListAsync();

        if (klinikAraliklari.Count == 0)
        {
            return IslemSonucu.Hata("Klinik bu gün kapalı; önce kliniğin o günkü çalışma saatini girin.");
        }

        var acilis = klinikAraliklari.Min(k => k.Baslangic);
        var kapanis = klinikAraliklari.Max(k => k.Bitis);
        if (baslangic < acilis || bitis > kapanis)
        {
            return IslemSonucu.Hata(
                $"Hekimin çalışma aralığı, kliniğin o günkü açılış-kapanış saatleri ({acilis:HH\\:mm}-{kapanis:HH\\:mm}) içinde olmalıdır.");
        }

        _db.CalismaSaatleri.Add(new CalismaSaati
        {
            VeterinerId = veterinerId,
            Gun = gun,
            Baslangic = baslangic,
            Bitis = bitis
        });
        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Aralık gerçekten silinir (karar: CalismaSaati ana kayıt değil, pasif yapılmaz).
    // Mevcut randevular etkilenmez; yeni randevu hesabı güncel saatlere göre yapılır.
    public async Task<IslemSonucu> SilAsync(int id)
    {
        var saat = await _db.CalismaSaatleri.FindAsync(id);
        if (saat == null)
        {
            return IslemSonucu.Bulunamadi("Çalışma aralığı bulunamadı.");
        }

        _db.CalismaSaatleri.Remove(saat);
        await _db.SaveChangesAsync();
        return IslemSonucu.Basarili();
    }

    // Kural 1 ve 2: geçerli aralık mı, aynı gündeki diğer aralıklarla çakışıyor mu?
    private static IslemSonucu AralikKontrol(TimeOnly baslangic, TimeOnly bitis, List<CalismaSaati> ayniGundekiler)
    {
        if (bitis <= baslangic)
        {
            return IslemSonucu.Hata("Bitiş saati başlangıç saatinden sonra olmalıdır.");
        }

        // İki aralık şu durumda çakışır: yeniBaslangic < mevcutBitis VE yeniBitis > mevcutBaslangic
        // (Randevu çakışmasında da AYNI formül kullanılacak.)
        var cakisan = ayniGundekiler.FirstOrDefault(s => baslangic < s.Bitis && bitis > s.Baslangic);
        if (cakisan != null)
        {
            return IslemSonucu.Hata(
                $"Bu aralık mevcut {cakisan.Baslangic:HH\\:mm}-{cakisan.Bitis:HH\\:mm} aralığıyla çakışıyor.");
        }

        return IslemSonucu.Basarili();
    }

    private static List<CalismaSaati> Sirala(List<CalismaSaati> saatler)
    {
        return saatler
            .OrderBy(s => GunSirasi(s.Gun))
            .ThenBy(s => s.Baslangic)
            .ToList();
    }
}
