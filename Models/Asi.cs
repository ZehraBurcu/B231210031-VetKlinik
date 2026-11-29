using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models;

// Aşı kataloğu: "Kuduz", "Karma", "İç parazit" gibi.
// Hekim aşı kaydı girerken aşıyı bu listeden seçer, adı elle yazılmaz.
// Böylece "kuduz" / "Kuduz aşısı" gibi farklı yazımlar oluşmaz.
public class Asi
{
    public int Id { get; set; }

    // Pasif yapma (soft delete): silinmez, AktifMi=false olur
    public bool AktifMi { get; set; } = true;

    [Required]
    [StringLength(100)]
    public string Ad { get; set; } = "";

    // Aşının kaç günde bir tekrarlanacağı. Örnek: Kuduz 365, İç parazit 90.
    // Tek seferlik aşılarda boş (null) bırakılır, o zaman sonraki doz olmaz.
    // PROJE KURALI: Aşı kaydı girilirken sonraki doz tarihi
    // "yapıldığı tarih + TekrarAraligiGun" olarak otomatik hesaplanır.
    [Range(1, 3650)]
    public int? TekrarAraligiGun { get; set; }

    // Bu aşının uygulanabildiği türler (çoka çok ilişki).
    // Örnek: Karma aşı -> Kedi, Köpek ; Kuduz -> Kedi, Köpek
    public List<Tur> Turler { get; set; } = new();

    // Bu aşının yapıldığı tüm kayıtlar
    public List<AsiKaydi> Kayitlar { get; set; } = new();
}
