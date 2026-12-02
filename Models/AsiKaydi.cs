using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models;

// Bir hayvana yapılmış tek bir aşı.
// Örnek: Pamuk - Kuduz - 10.01.2026 yapıldı - sonraki doz 10.01.2027
public class AsiKaydi : IValidatableObject
{
    public int Id { get; set; }

    public int HayvanId { get; set; }
    public Hayvan Hayvan { get; set; } = null!;

    // Katalogdan seçilen aşı
    public int AsiId { get; set; }
    public Asi Asi { get; set; } = null!;

    public DateOnly YapildigiTarih { get; set; }

    // Varsayılan olarak servis tarafından hesaplanır:
    // YapildigiTarih + Asi.TekrarAraligiGun. Hekim isterse değiştirebilir.
    // Tek seferlik aşılarda boştur.
    public DateOnly? SonrakiDozTarihi { get; set; }

    // Aşıyı yapan hekim. Sistem dışında (başka yerde) yapılmış eski aşılar
    // da girilebilsin diye boş bırakılabilir.
    public int? VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SonrakiDozTarihi != null && SonrakiDozTarihi <= YapildigiTarih)
        {
            yield return new ValidationResult(
                "Sonraki doz tarihi, aşının yapıldığı tarihten sonra olmalıdır.",
                new[] { nameof(SonrakiDozTarihi) });
        }
    }
}
