using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models;

// Randevu verilemeyen tarih aralığı. CalismaSaati ile AYNI DESEN:
// hem klinik tatilleri hem hekim izinleri bu TEK tabloda durur.
// Örnek satırlar:
//   KlinikId=1,    VeterinerId=null, 30.03 - 01.04  -> klinik bayramda kapalı (tüm hekimleri kapalı sayılır)
//   KlinikId=null, VeterinerId=3,    12.01 - 12.01  -> hekim 1 günlük izinli
//
// KURAL: KlinikId veya VeterinerId'den TAM OLARAK BİRİ dolu olmalı.
public class KapaliGun : IValidatableObject
{
    public int Id { get; set; }

    // Klinik tatiliyse dolu
    public int? KlinikId { get; set; }
    public Klinik? Klinik { get; set; }

    // Hekim izniyse dolu
    public int? VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    // DateOnly: sadece tarih tutar, saat yok.
    // Tek günlük kapanışta başlangıç ve bitiş aynı gün girilir.
    public DateOnly BaslangicTarihi { get; set; }
    public DateOnly BitisTarihi { get; set; }

    [StringLength(200)]
    public string? Aciklama { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        bool klinikDolu = KlinikId != null;
        bool veterinerDolu = VeterinerId != null;

        if (klinikDolu == veterinerDolu)
        {
            yield return new ValidationResult(
                "Kapalı gün ya bir kliniğe ya da bir hekime ait olmalıdır.");
        }

        if (BitisTarihi < BaslangicTarihi)
        {
            yield return new ValidationResult(
                "Bitiş tarihi başlangıç tarihinden önce olamaz.",
                new[] { nameof(BitisTarihi) });
        }
    }
}
