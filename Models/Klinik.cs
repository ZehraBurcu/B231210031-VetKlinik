using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models;

// Bir veteriner kliniği. Sistemde birden fazla klinik tanımlanabilir.
public class Klinik
{
    public int Id { get; set; }

    // Pasif yapma (soft delete): "silinen" kayıt gerçekten silinmez, AktifMi=false olur.
    // Böylece geçmiş randevular ve raporlar bozulmaz.
    public bool AktifMi { get; set; } = true;

    [Required]
    [StringLength(100)]
    public string Ad { get; set; } = "";

    [Required]
    [StringLength(250)]
    public string Adres { get; set; } = "";

    [StringLength(20)]
    public string? Telefon { get; set; }

    // Klinikte çalışan hekimler
    public List<Veteriner> Veterinerler { get; set; } = new();

    // Kliniğin verdiği hizmetler (süre ve ücretleriyle birlikte)
    public List<KlinikHizmet> Hizmetler { get; set; } = new();

    // Kliniğin haftalık açık olduğu saatler (CalismaSaati tablosunda KlinikId dolu satırlar)
    public List<CalismaSaati> CalismaSaatleri { get; set; } = new();

    // Kliniğin tatil günleri (KapaliGun tablosunda KlinikId dolu satırlar)
    public List<KapaliGun> KapaliGunler { get; set; } = new();
}
