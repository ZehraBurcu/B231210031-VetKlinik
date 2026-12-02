using System.ComponentModel.DataAnnotations.Schema;

namespace VetKlinik.Models;

// Bir hayvan için, bir hekimden, bir klinik hizmeti için alınmış randevu.
public class Randevu
{
    public int Id { get; set; }

    public int HayvanId { get; set; }
    public Hayvan Hayvan { get; set; } = null!;

    public int VeterinerId { get; set; }
    public Veteriner Veteriner { get; set; } = null!;

    // Hangi kliniğin hangi hizmeti (süre ve ücret buradan alınır)
    public int KlinikHizmetId { get; set; }
    public KlinikHizmet KlinikHizmet { get; set; } = null!;

    // Randevunun başlangıç ve bitiş zamanı.
    // Bitis = Baslangic + hizmet süresi; randevu oluşturulurken servis hesaplar.
    // Çakışma kontrolü bu iki alanla yapılır.
    public DateTime Baslangic { get; set; }
    public DateTime Bitis { get; set; }

    // KARAR 5d: Ücret randevu anında KOPYALANIR.
    // Admin yarın hizmet ücretini değiştirse bile bu randevunun ücreti
    // ve ciro raporu değişmez. (Süre de Baslangic-Bitis farkı olarak saklanmış olur.)
    [Column(TypeName = "decimal(10,2)")]
    public decimal Ucret { get; set; }

    // Son durum. Her değişiklik ayrıca RandevuDurumGecmisi tablosuna yazılır.
    public RandevuDurumu Durum { get; set; } = RandevuDurumu.Bekliyor;

    public DateTime OlusturmaTarihi { get; set; }

    // Süre veritabanında ayrı sütun değil; başlangıç ile bitiş arasından hesaplanır.
    [NotMapped]
    public int SureDakika => (int)(Bitis - Baslangic).TotalMinutes;

    // Hekimin muayene kaydı (bire bir). Randevu tamamlanana kadar boştur.
    public MuayeneNotu? MuayeneNotu { get; set; }

    // Durum değişikliklerinin tamamı (kim, ne zaman, neden)
    public List<RandevuDurumGecmisi> DurumGecmisi { get; set; } = new();
}
