using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Models;

namespace VetKlinik.ViewModels;

// Klinik detay sayfasının tamamı: klinik bilgileri + hizmetleri + "hizmet ekle" formu
public class KlinikDetayViewModel
{
    public Klinik Klinik { get; set; } = null!;

    // "Hizmet ekle" formundaki açılır liste: klinikte henüz OLMAYAN aktif hizmetler
    public List<SelectListItem> EklenebilirHizmetler { get; set; } = new();

    // "Hizmet ekle" formunun boş hali
    public KlinikHizmetEkleViewModel YeniHizmet { get; set; } = new();

    // Kliniğin haftalık çalışma aralıkları (Pazartesi'den sıralı)
    public List<CalismaSaati> CalismaSaatleri { get; set; } = new();

    // "Aralık ekle" formunun boş hali
    public CalismaSaatiEkleViewModel YeniSaat { get; set; } = new();

    // Kliniğin tatil günleri
    public List<KapaliGun> KapaliGunler { get; set; } = new();

    // "Kapalı gün ekle" formunun boş hali
    public KapaliGunEkleViewModel YeniKapaliGun { get; set; } = new();
}

// Kliniğe hizmet ekleme formu
public class KlinikHizmetEkleViewModel
{
    public int KlinikId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Bir hizmet seçin.")]
    [Display(Name = "Hizmet")]
    public int HizmetId { get; set; }

    [Range(5, 480, ErrorMessage = "Süre 5 ile 480 dakika arasında olmalıdır.")]
    [Display(Name = "Süre (dk)")]
    public int SureDakika { get; set; } = 30;

    [Range(0, 100000, ErrorMessage = "Ücret 0 ile 100000 arasında olmalıdır.")]
    [Display(Name = "Ücret (₺)")]
    public decimal Ucret { get; set; }
}

// Listede bir hizmetin süre / ücretini güncelleme formu
public class KlinikHizmetGuncelleViewModel
{
    public int KlinikId { get; set; }
    public int KlinikHizmetId { get; set; }

    [Range(5, 480, ErrorMessage = "Süre 5 ile 480 dakika arasında olmalıdır.")]
    public int SureDakika { get; set; }

    [Range(0, 100000, ErrorMessage = "Ücret 0 ile 100000 arasında olmalıdır.")]
    public decimal Ucret { get; set; }
}
