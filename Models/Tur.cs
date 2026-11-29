using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models;

// Hayvan türü: "Kedi", "Köpek", "Kuş", "Tavşan" gibi. Admin panelinden yeni tür eklenebilir.
//
// PROJE KURALI: Her aşı belirli türler için geçerlidir.
// Hekim bir hayvana aşı girerken listede sadece o hayvanın türüne uygun aşılar görünür;
// böylece kediye köpek aşısı girilemez.
public class Tur
{
    public int Id { get; set; }

    // Pasif yapma (soft delete): silinmez, AktifMi=false olur
    public bool AktifMi { get; set; } = true;

    [Required]
    [StringLength(50)]
    public string Ad { get; set; } = "";

    // Bu türdeki hayvanlar
    public List<Hayvan> Hayvanlar { get; set; } = new();

    // Bu türe uygulanabilen aşılar (çoka çok ilişki)
    public List<Asi> Asilar { get; set; } = new();
}
