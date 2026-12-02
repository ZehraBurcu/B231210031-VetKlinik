using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VetKlinik.Models;

// Hekimin randevu sonunda girdiği muayene kaydı. Her randevunun EN FAZLA BİR notu olur (bire bir).
//
// PROJE KURALI (servis katmanında uygulanır):
// Hekim notu kaydettiğinde
//   1) randevu "Tamamlandi" durumuna geçer ve bu geçiş durum geçmişine yazılır,
//   2) OlculenKilo girildiyse hayvanın kilosu otomatik güncellenir.
public class MuayeneNotu
{
    public int Id { get; set; }

    // Bire bir ilişki: her not tek bir randevuya aittir
    public int RandevuId { get; set; }
    public Randevu Randevu { get; set; } = null!;

    [Required]
    [StringLength(1000)]
    public string Bulgular { get; set; } = "";

    [StringLength(300)]
    public string? Teshis { get; set; }

    // Tedavi ve reçete bilgisi
    [StringLength(1000)]
    public string? Tedavi { get; set; }

    // Muayenede ölçülen kilo (kg). Boş bırakılırsa hayvanın kilosu değişmez.
    [Range(0.01, 200)]
    [Column(TypeName = "decimal(5,2)")]
    public decimal? OlculenKilo { get; set; }

    public DateTime OlusturmaTarihi { get; set; }
}
