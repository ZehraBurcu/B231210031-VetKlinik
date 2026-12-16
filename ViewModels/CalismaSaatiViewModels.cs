using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Services;

namespace VetKlinik.ViewModels;

// Çalışma aralığı ekleme formu (klinik ve hekim sayfaları ortak kullanır)
public class CalismaSaatiEkleViewModel
{
    // Formun hangi sayfaya ait olduğu (klinik detay -> KlinikId dolu)
    public int SahipId { get; set; }

    [Display(Name = "Gün")]
    public DayOfWeek Gun { get; set; } = DayOfWeek.Monday;

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    [Display(Name = "Başlangıç")]
    public TimeOnly? Baslangic { get; set; }

    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    [Display(Name = "Bitiş")]
    public TimeOnly? Bitis { get; set; }

    // Pazartesi'den Pazar'a Türkçe gün adlarıyla açılır liste
    public static List<SelectListItem> GunSecenekleri()
    {
        return Enum.GetValues<DayOfWeek>()
            .OrderBy(CalismaSaatiService.GunSirasi)
            .Select(g => new SelectListItem(
                CultureInfo.CurrentCulture.DateTimeFormat.GetDayName(g),
                ((int)g).ToString()))
            .ToList();
    }
}
