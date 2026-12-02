namespace VetKlinik.Models;

// Veteriner hekimin klinikle ilgili bilgileri.
// Giriş bilgileri (e-posta, şifre) Kullanici tablosunda durur,
// bu tablo ona KullaniciId ile bire bir bağlanır.
public class Veteriner
{
    public int Id { get; set; }

    // Pasif yapma (soft delete): silinmez, AktifMi=false olur
    public bool AktifMi { get; set; } = true;

    // Hekimin giriş hesabı
    public string KullaniciId { get; set; } = "";
    public Kullanici Kullanici { get; set; } = null!;

    // Her hekim tek bir kliniğe bağlıdır (proje kararı)
    public int KlinikId { get; set; }
    public Klinik Klinik { get; set; } = null!;

    // Hekimin uzmanlıkları (bir hekimin birden fazla uzmanlığı olabilir).
    // Çoka çok ilişki: EF Core ara tabloyu (UzmanlikVeteriner) kendisi oluşturur.
    public List<Uzmanlik> Uzmanliklar { get; set; } = new();

    // Hekimin haftalık çalışma saatleri (CalismaSaati tablosunda VeterinerId dolu satırlar)
    public List<CalismaSaati> CalismaSaatleri { get; set; } = new();

    // Hekimin izinli olduğu tarih aralıkları (KapaliGun tablosunda VeterinerId dolu satırlar)
    public List<KapaliGun> KapaliGunler { get; set; } = new();

    // Hekimin randevuları (çakışma kontrolü bunlar üzerinden yapılır)
    public List<Randevu> Randevular { get; set; } = new();
}
