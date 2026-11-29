using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VetKlinik.Models;

// Ara tablo: hangi klinik hangi hizmeti, kaç dakikada ve kaç liraya veriyor.
// Örnek: Patiköy - Aşı - 20 dk - 300 TL
//        Mırmır  - Aşı - 15 dk - 350 TL
public class KlinikHizmet
{
    public int Id { get; set; }

    // Pasif yapma (soft delete): silinmez, AktifMi=false olur
    public bool AktifMi { get; set; } = true;

    public int KlinikId { get; set; }
    public Klinik Klinik { get; set; } = null!;

    public int HizmetId { get; set; }
    public Hizmet Hizmet { get; set; } = null!;

    // Hizmetin süresi (dakika). Randevu çakışma hesabında kullanılır.
    [Range(5, 480)]
    public int SureDakika { get; set; }

    // Para için decimal kullanıyoruz (double kuruşlarda yuvarlama hatası yapar)
    [Range(0, 100000)]
    [Column(TypeName = "decimal(10,2)")]
    public decimal Ucret { get; set; }
}
