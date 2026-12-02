using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models;

// Randevunun her durum değişikliğinin kaydı.
// Örnek: 12.01 14:05 - Dr. Ayşe - Bekliyor -> Reddedildi - "O saatte ameliyat var"
// Bu kayıtlar sadece servis katmanında yazılır:
// ilk kayıt (Bekliyor) RandevuAlmaService'te, sonraki değişiklikler RandevuOnayService'te.
public class RandevuDurumGecmisi
{
    public int Id { get; set; }

    public int RandevuId { get; set; }
    public Randevu Randevu { get; set; } = null!;

    // Randevu ilk oluşturulduğunda eski durum yoktur, bu yüzden boş olabilir.
    public RandevuDurumu? EskiDurum { get; set; }
    public RandevuDurumu YeniDurum { get; set; }

    // Değişikliği yapan kişi (üye, hekim veya admin)
    public string DegistirenKullaniciId { get; set; } = "";
    public Kullanici DegistirenKullanici { get; set; } = null!;

    public DateTime Tarih { get; set; }

    // Neden? Ret veya iptal gerekçesi.
    [StringLength(300)]
    public string? Aciklama { get; set; }
}
