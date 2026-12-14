using System.ComponentModel.DataAnnotations;

namespace VetKlinik.ViewModels;

// Klinik ekleme / düzenleme formu.
// Formda entity (Klinik) yerine bu sınıfı kullanıyoruz: böylece kullanıcı forma
// gizli alan ekleyip "AktifMi" gibi alanları değiştiremez (overposting koruması).
public class KlinikFormViewModel
{
    // Ekle formunda 0, düzenle formunda klinik Id'si
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik adı zorunludur.")]
    [StringLength(100, ErrorMessage = "En fazla 100 karakter.")]
    [Display(Name = "Klinik adı")]
    public string Ad { get; set; } = "";

    [Required(ErrorMessage = "Adres zorunludur.")]
    [StringLength(250, ErrorMessage = "En fazla 250 karakter.")]
    public string Adres { get; set; } = "";

    [StringLength(20, ErrorMessage = "En fazla 20 karakter.")]
    [Phone(ErrorMessage = "Geçerli bir telefon girin.")]
    public string? Telefon { get; set; }
}
