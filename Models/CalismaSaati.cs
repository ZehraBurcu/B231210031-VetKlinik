using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models;

// Haftalık tekrarlayan çalışma aralığı. Hem klinik hem hekim saatleri bu TEK tabloda durur.
// Örnek satırlar:
//   KlinikId=1,    VeterinerId=null, Pazartesi 09:00-18:00  -> kliniğin saati
//   KlinikId=null, VeterinerId=3,    Pazartesi 09:00-12:00  -> hekimin sabah aralığı
//   KlinikId=null, VeterinerId=3,    Pazartesi 13:00-17:00  -> hekimin öğleden sonrası
// Bir gün için birden fazla satır olabilir (öğle arası gibi).
//
// KURAL: Bir satırda KlinikId veya VeterinerId'den TAM OLARAK BİRİ dolu olmalı.
// Bu kural aşağıdaki Validate metodunda kontrol edilir.
public class CalismaSaati : IValidatableObject
{
    public int Id { get; set; }

    // Satır bir kliniğe aitse dolu
    public int? KlinikId { get; set; }
    public Klinik? Klinik { get; set; }

    // Satır bir hekime aitse dolu
    public int? VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    // Haftanın günü (DayOfWeek.Monday = Pazartesi ...)
    public DayOfWeek Gun { get; set; }

    // TimeOnly: sadece saat tutar, tarih yok (09:00 gibi)
    public TimeOnly Baslangic { get; set; }
    public TimeOnly Bitis { get; set; }

    // Sunucu tarafı kontrol: model doğrulanırken ASP.NET bu metodu otomatik çağırır.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        bool klinikDolu = KlinikId != null;
        bool veterinerDolu = VeterinerId != null;

        if (klinikDolu == veterinerDolu)
        {
            yield return new ValidationResult(
                "Çalışma saati ya bir kliniğe ya da bir hekime ait olmalıdır.");
        }

        if (Bitis <= Baslangic)
        {
            yield return new ValidationResult(
                "Bitiş saati başlangıç saatinden sonra olmalıdır.",
                new[] { nameof(Bitis) });
        }
    }
}
