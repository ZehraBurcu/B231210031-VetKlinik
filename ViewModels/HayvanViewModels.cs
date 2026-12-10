using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinik.ViewModels;

// Hayvan ekleme / düzenleme formu.
// SahipId formda YOK: sahibi her zaman giriş yapan üyedir (overposting koruması).
public class HayvanFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "En fazla 50 karakter.")]
    public string Ad { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Bir tür seçin.")]
    [Display(Name = "Tür")]
    public int TurId { get; set; }

    [StringLength(50, ErrorMessage = "En fazla 50 karakter.")]
    [Display(Name = "Irk")]
    public string? Irk { get; set; }

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [Display(Name = "Doğum tarihi")]
    public DateOnly? DogumTarihi { get; set; }

    [Required(ErrorMessage = "Kilo zorunludur.")]
    [Range(0.01, 200, ErrorMessage = "Kilo 0.01 ile 200 kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal? Kilo { get; set; }

    // Sadece HEKİM eklerken doldurulur: kayıtlı üyenin e-postası.
    // Üye eklerken bu alan gösterilmez ve servis tarafından dikkate alınmaz.
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta girin.")]
    [Display(Name = "Sahibin e-postası")]
    public string? SahipEposta { get; set; }

    // Sayfa, sahip e-postası alanını göstersin mi? (controller doldurur)
    public bool VeterinerMi { get; set; }

    public List<SelectListItem> TurSecenekleri { get; set; } = new();
}

// Hayvan kaldırma onay ekranı
public class HayvanSilViewModel
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";
    public int IptalEdilecekRandevuSayisi { get; set; }
}
