using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinik.ViewModels;

// Üyenin randevu alma formu.
// Hekim listesi ve boş saatler sayfada jQuery ile (AJAX) doldurulur.
public class RandevuAlViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Bir hayvan seçin.")]
    [Display(Name = "Hayvan")]
    public int HayvanId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Bir hizmet seçin.")]
    [Display(Name = "Klinik ve hizmet")]
    public int KlinikHizmetId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Bir hekim seçin.")]
    [Display(Name = "Hekim")]
    public int VeterinerId { get; set; }

    [Required(ErrorMessage = "Bir gün seçin.")]
    [Display(Name = "Gün")]
    public DateOnly? Gun { get; set; }

    [Required(ErrorMessage = "Bir saat seçin.")]
    [Display(Name = "Saat")]
    public TimeOnly? Saat { get; set; }

    public List<SelectListItem> HayvanSecenekleri { get; set; } = new();
    public List<SelectListItem> HizmetSecenekleri { get; set; } = new();
}

// Hekimin muayene notu formu
public class MuayeneNotuViewModel
{
    public int RandevuId { get; set; }

    [Required(ErrorMessage = "Bulgular zorunludur.")]
    [StringLength(1000, ErrorMessage = "En fazla 1000 karakter.")]
    public string Bulgular { get; set; } = "";

    [StringLength(300, ErrorMessage = "En fazla 300 karakter.")]
    [Display(Name = "Teşhis")]
    public string? Teshis { get; set; }

    [StringLength(1000, ErrorMessage = "En fazla 1000 karakter.")]
    [Display(Name = "Tedavi / reçete")]
    public string? Tedavi { get; set; }

    [Range(0.01, 200, ErrorMessage = "Kilo 0.01 ile 200 kg arasında olmalıdır.")]
    [Display(Name = "Ölçülen kilo (kg)")]
    public decimal? OlculenKilo { get; set; }

    // Sadece gösterim (sayfa başlığı)
    public string Ozet { get; set; } = "";
    public decimal MevcutKilo { get; set; }
}

// Hekimin randevu verme formu. Hekim seçilmez: her zaman kendisidir.
// Önce sahibin e-postası girilir, o üyenin hayvanları listelenir.
public class HekimRandevuViewModel
{
    [Required(ErrorMessage = "Sahibin e-postasını girin.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta girin.")]
    [Display(Name = "Sahibin e-postası")]
    public string? SahipEposta { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Bir hayvan seçin.")]
    [Display(Name = "Hayvan")]
    public int HayvanId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Bir hizmet seçin.")]
    [Display(Name = "Hizmet")]
    public int KlinikHizmetId { get; set; }

    [Required(ErrorMessage = "Bir gün seçin.")]
    [Display(Name = "Gün")]
    public DateOnly? Gun { get; set; }

    [Required(ErrorMessage = "Bir saat seçin.")]
    [Display(Name = "Saat")]
    public TimeOnly? Saat { get; set; }

    // E-posta bulunamazsa gösterilecek mesaj
    public string? SahipHatasi { get; set; }

    public List<SelectListItem> HayvanSecenekleri { get; set; } = new();
    public List<SelectListItem> HizmetSecenekleri { get; set; } = new();
}

// Randevu saatini değiştirme formu (sadece gün ve saat değişir)
public class RandevuGuncelleViewModel
{
    public int RandevuId { get; set; }

    [Required(ErrorMessage = "Gün seçin.")]
    [Display(Name = "Yeni gün")]
    public DateOnly? Gun { get; set; }

    [Required(ErrorMessage = "Boş saatlerden birini seçin.")]
    public TimeOnly? Saat { get; set; }

    // Sadece gösterim ve boş saat sorgusu için (formdan gelen değere güvenilmez, sunucuda tekrar okunur)
    public int KlinikHizmetId { get; set; }
    public int VeterinerId { get; set; }
    public string Ozet { get; set; } = "";
    public DateTime MevcutBaslangic { get; set; }
}
