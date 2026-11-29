using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models;

// Hekim uzmanlık alanı: "Küçük hayvan", "Egzotik hayvan", "Cerrahi", "Dermatoloji" gibi.
// Admin panelinden yeni uzmanlık eklenebilir.
//
// PROJE KURALI: Hekimin verebildiği hizmetler uzmanlığından çıkar.
// - Bir hizmet bir uzmanlık gerektiriyorsa (Kısırlaştırma -> Cerrahi),
//   o hizmeti sadece bu uzmanlığa sahip hekimler verebilir.
// - Uzmanlık gerektirmeyen hizmetleri (Muayene, Aşı) kliniğin tüm hekimleri verebilir.
public class Uzmanlik
{
    public int Id { get; set; }

    // Pasif yapma (soft delete): silinmez, AktifMi=false olur
    public bool AktifMi { get; set; } = true;

    [Required]
    [StringLength(50)]
    public string Ad { get; set; } = "";

    // Bu uzmanlığa sahip hekimler (çoka çok ilişki)
    public List<Veteriner> Veterinerler { get; set; } = new();

    // Bu uzmanlığı gerektiren hizmetler
    public List<Hizmet> GerektirenHizmetler { get; set; } = new();
}
