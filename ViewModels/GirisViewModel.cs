using System.ComponentModel.DataAnnotations;

namespace VetKlinik.ViewModels;

// Giriş formunun verisi. Entity değil; sadece formdan gelen bilgiyi taşır.
// Buradaki [Required] gibi etiketler hem sunucuda (ModelState) hem de
// tarayıcıda (jQuery Validation) kontrol edilir.
public class GirisViewModel
{
    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta girin.")]
    [Display(Name = "E-posta")]
    public string Eposta { get; set; } = "";

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string Sifre { get; set; } = "";

    [Display(Name = "Beni hatırla")]
    public bool BeniHatirla { get; set; }

    // Giriş sonrası kullanıcının gitmek istediği sayfa (örn. korumalı bir sayfadan yönlendirildiyse)
    public string? DonusAdresi { get; set; }
}
