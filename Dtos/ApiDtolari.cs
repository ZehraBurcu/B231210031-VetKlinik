using System.ComponentModel.DataAnnotations;
using VetKlinik.Models;

namespace VetKlinik.Dtos;

// REST API ve MCP'nin dışarıya döndürdüğü nesneler (DTO = Data Transfer Object).
//
// NEDEN entity'yi doğrudan döndürmüyoruz?
//   - Hayvan entity'si Sahip (Kullanici) nesnesini taşır: şifre özeti, güvenlik damgası gibi
//     alanlar JSON'a sızardı.
//   - Randevu -> Hayvan -> Randevular -> ... döngüsü JSON'u sonsuz yapardı.
//   - DTO ile "dışarıya ne verdiğimiz" tek yerde ve açıkça yazılı olur.
// Her DTO'nun "Olustur" metodu entity'den DTO'ya elle dönüştürür (AutoMapper kullanmadık).

public record HayvanDto(int Id, string Ad, string Tur, string? Irk, DateOnly DogumTarihi, decimal Kilo)
{
    public static HayvanDto Olustur(Hayvan h) =>
        new(h.Id, h.Ad, h.Tur.Ad, h.Irk, h.DogumTarihi, h.Kilo);
}

public record AsiKaydiDto(int Id, string Asi, DateOnly YapildigiTarih, DateOnly? SonrakiDozTarihi, string? Hekim)
{
    public static AsiKaydiDto Olustur(AsiKaydi k) =>
        new(k.Id, k.Asi.Ad, k.YapildigiTarih, k.SonrakiDozTarihi,
            k.Veteriner == null ? null : $"Dr. {k.Veteriner.Kullanici.Ad} {k.Veteriner.Kullanici.Soyad}");
}

public record KlinikHizmetDto(int KlinikHizmetId, string Hizmet, int SureDakika, decimal Ucret);

public record KlinikDto(int Id, string Ad, string Adres, string? Telefon, List<KlinikHizmetDto> Hizmetler);

public record HekimDto(int Id, string AdSoyad);

public record BosSaatlerDto(DateOnly Gun, int KlinikHizmetId, int VeterinerId, List<string> Saatler);

public record RandevuDto(
    int Id,
    DateTime Baslangic,
    DateTime Bitis,
    RandevuDurumu Durum,
    decimal Ucret,
    int HayvanId,
    string Hayvan,
    string Klinik,
    string Hizmet,
    string Hekim,
    string? SonAciklama) // örn. ret nedeni
{
    public static RandevuDto Olustur(Randevu r) =>
        new(r.Id, r.Baslangic, r.Bitis, r.Durum, r.Ucret,
            r.HayvanId, r.Hayvan.Ad,
            r.KlinikHizmet.Klinik.Ad, r.KlinikHizmet.Hizmet.Ad,
            $"Dr. {r.Veteriner.Kullanici.Ad} {r.Veteriner.Kullanici.Soyad}",
            r.DurumGecmisi.OrderByDescending(g => g.Id).FirstOrDefault()?.Aciklama);
}

// POST /api/randevular gövdesi. [ApiController] bu kurallara uymayan isteği otomatik 400 ile geri çevirir.
public class RandevuOlusturDto
{
    [Range(1, int.MaxValue, ErrorMessage = "hayvanId zorunludur.")]
    public int HayvanId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "klinikHizmetId zorunludur.")]
    public int KlinikHizmetId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "veterinerId zorunludur.")]
    public int VeterinerId { get; set; }

    [Required(ErrorMessage = "baslangic zorunludur (örn. 2026-12-21T10:00).")]
    public DateTime? Baslangic { get; set; }
}

// Hata cevaplarının tek tip gövdesi: { "hata": "..." }
public record HataDto(string Hata);
