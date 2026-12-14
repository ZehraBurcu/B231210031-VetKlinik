using System.ComponentModel.DataAnnotations;

namespace VetKlinik.ViewModels;

// Kapalı gün ekleme formu (klinik tatili / hekim izni ortak kullanır).
// İki adımlı çalışır:
//   1) Form gönderilir. O tarihlerde randevu varsa onay ekranı gösterilir (Onaylandi=false).
//   2) Admin "Evet" derse form aynı bilgilerle Onaylandi=true olarak tekrar gönderilir.
public class KapaliGunEkleViewModel
{
    public int SahipId { get; set; }

    [Required(ErrorMessage = "Başlangıç tarihi zorunludur.")]
    [Display(Name = "Başlangıç")]
    public DateOnly? BaslangicTarihi { get; set; }

    [Required(ErrorMessage = "Bitiş tarihi zorunludur.")]
    [Display(Name = "Bitiş")]
    public DateOnly? BitisTarihi { get; set; }

    [StringLength(200, ErrorMessage = "En fazla 200 karakter.")]
    [Display(Name = "Açıklama")]
    public string? Aciklama { get; set; }

    // Onay ekranından "Evet" ile gelindi mi?
    public bool Onaylandi { get; set; }

    // Onay ekranında gösterilecek sayı
    public int EtkilenecekRandevuSayisi { get; set; }

    // Onay ekranında başlık için (klinik adı veya hekim adı)
    public string SahipAdi { get; set; } = "";

    // Ortak onay ekranı formu hangi controller'a geri göndereceğini bilsin diye ("Klinik" / "Veteriner")
    public string GeriDonusController { get; set; } = "";
}
