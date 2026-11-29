using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models;

// Ortak hizmet kataloğu: "Muayene", "Aşı", "Kısırlaştırma" gibi.
// Her hizmet burada BİR KEZ yazılır; kliniğe göre değişen süre ve ücret
// KlinikHizmet tablosunda tutulur. Böylece "hizmet türüne göre ciro"
// raporu tek bir Hizmet kaydı üzerinden kolayca alınır.
public class Hizmet
{
    public int Id { get; set; }

    // Pasif yapma (soft delete): silinmez, AktifMi=false olur
    public bool AktifMi { get; set; } = true;

    [Required]
    [StringLength(100)]
    public string Ad { get; set; } = "";

    [StringLength(500)]
    public string? Aciklama { get; set; }

    // Bu hizmeti verebilmek için gereken uzmanlık.
    // Boş (null) ise kliniğin tüm hekimleri bu hizmeti verebilir.
    // Örnek: Kısırlaştırma -> Cerrahi, Muayene -> null
    public int? GerekenUzmanlikId { get; set; }
    public Uzmanlik? GerekenUzmanlik { get; set; }

    // Bu hizmeti veren klinikler
    public List<KlinikHizmet> Klinikler { get; set; } = new();
}
