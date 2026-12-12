using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Models;

namespace VetKlinik.ViewModels;

// Admin: aşı kataloğu formu
public class AsiFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(100, ErrorMessage = "En fazla 100 karakter.")]
    [Display(Name = "Aşı adı")]
    public string Ad { get; set; } = "";

    [Range(1, 3650, ErrorMessage = "1 ile 3650 gün arasında olmalıdır.")]
    [Display(Name = "Tekrar aralığı (gün)")]
    public int? TekrarAraligiGun { get; set; }

    // İşaretlenen türler (onay kutuları)
    public List<int> TurIdleri { get; set; } = new();

    public List<SelectListItem> TurSecenekleri { get; set; } = new();
}

// Hekim: hayvana aşı kaydı ekleme / düzenleme formu
public class AsiKaydiFormViewModel
{
    public int Id { get; set; }
    public int HayvanId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Bir aşı seçin.")]
    [Display(Name = "Aşı")]
    public int AsiId { get; set; }

    [Required(ErrorMessage = "Yapıldığı tarih zorunludur.")]
    [Display(Name = "Yapıldığı tarih")]
    public DateOnly? YapildigiTarih { get; set; }

    // Boş bırakılırsa servis otomatik hesaplar (yapıldığı tarih + tekrar aralığı)
    [Display(Name = "Sonraki doz")]
    public DateOnly? SonrakiDozTarihi { get; set; }

    // Düzenleme sayfasında sadece gösterim
    public string AsiAdi { get; set; } = "";
    public string HayvanAdi { get; set; } = "";
}

// Hayvan detay sayfası: bilgiler + aşı geçmişi (+ hekim için aşı ekleme formu)
public class HayvanDetayViewModel
{
    public Hayvan Hayvan { get; set; } = null!;
    public List<AsiKaydi> AsiKayitlari { get; set; } = new();

    // Muayene notu olan (tamamlanmış) randevular
    public List<Randevu> Muayeneler { get; set; } = new();

    public bool VeterinerMi { get; set; }

    // Giriş yapan hekimin Id'si: "bu kaydı ben mi girdim?" kontrolü için
    public int? BenimVeterinerId { get; set; }

    // Sadece hayvanın türüne uygun aşılar (hekim formu için)
    public List<Asi> UygunAsilar { get; set; } = new();
    public AsiKaydiFormViewModel YeniAsi { get; set; } = new();
}
