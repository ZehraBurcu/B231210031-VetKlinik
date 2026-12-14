using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinik.ViewModels;

// Hizmet kataloğu ekleme / düzenleme formu
public class HizmetFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(100, ErrorMessage = "En fazla 100 karakter.")]
    [Display(Name = "Hizmet adı")]
    public string Ad { get; set; } = "";

    [StringLength(500, ErrorMessage = "En fazla 500 karakter.")]
    [Display(Name = "Açıklama")]
    public string? Aciklama { get; set; }

    // Boş bırakılırsa hizmeti kliniğin tüm hekimleri verebilir
    [Display(Name = "Gereken uzmanlık")]
    public int? GerekenUzmanlikId { get; set; }

    // Açılır listenin seçenekleri (formdan geri gelmez, controller her seferinde doldurur)
    public List<SelectListItem> UzmanlikSecenekleri { get; set; } = new();
}
