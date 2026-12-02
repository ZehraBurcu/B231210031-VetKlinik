using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VetKlinik.Models;

// Bir üyenin (hayvan sahibinin) evcil hayvanı. Bir üyenin birden fazla hayvanı olabilir.
public class Hayvan
{
    public int Id { get; set; }

    // Pasif yapma (soft delete): sahibi hayvanı "silince" geçmiş randevu ve aşıları kaybolmaz
    public bool AktifMi { get; set; } = true;

    [Required]
    [StringLength(50)]
    public string Ad { get; set; } = "";

    // Hayvanın sahibi. YETKİ KURALI: Üye sadece SahipId'si kendisi olan hayvanları görebilir.
    public string SahipId { get; set; } = "";
    public Kullanici Sahip { get; set; } = null!;

    // Hayvanın türü (Kedi, Köpek...). Aşı seçerken bu türe uygun aşılar listelenir.
    public int TurId { get; set; }
    public Tur Tur { get; set; } = null!;

    [StringLength(50)]
    public string? Irk { get; set; }

    public DateOnly DogumTarihi { get; set; }

    // Kilo (kg). Örnek: 4.35
    [Range(0.01, 200)]
    [Column(TypeName = "decimal(5,2)")]
    public decimal Kilo { get; set; }

    // İsteğe bağlı fotoğraf: wwwroot altındaki dosyanın yolu
    [StringLength(200)]
    public string? FotografYolu { get; set; }

    // Hayvanın aşı geçmişi
    public List<AsiKaydi> AsiKayitlari { get; set; } = new();

    // Hayvanın randevuları
    public List<Randevu> Randevular { get; set; } = new();
}
