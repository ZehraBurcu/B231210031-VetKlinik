using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models;

// Kişisel API anahtarı (GitHub "Personal Access Token" mantığı).
// REST API ve MCP istekleri "X-Api-Anahtari" başlığıyla bu anahtarı gönderir.
//
// GÜVENLİK: Anahtarın KENDİSİ veritabanında TUTULMAZ, sadece SHA-256 özeti (Ozet) tutulur.
// Veritabanı ele geçse bile anahtarlar kullanılamaz. Anahtar kullanıcıya oluşturulduğu an
// bir kez gösterilir; kaybederse iptal edip yenisini oluşturur.
public class ApiAnahtari
{
    public int Id { get; set; }

    public string KullaniciId { get; set; } = "";
    public Kullanici Kullanici { get; set; } = null!;

    // Kullanıcının verdiği isim, örn. "Claude Desktop"
    [Required]
    [StringLength(50)]
    public string Ad { get; set; } = "";

    // SHA-256 özeti (64 karakter hex). Gelen anahtar bununla karşılaştırılır.
    [Required]
    [StringLength(64)]
    public string Ozet { get; set; } = "";

    // Listede anahtarı tanımak için ilk birkaç karakteri, örn. "vk_3fa91c..."
    [StringLength(10)]
    public string Onek { get; set; } = "";

    public DateTime OlusturmaTarihi { get; set; }
    public DateTime? SonKullanim { get; set; }

    // İptal edilen anahtar silinmez, artık çalışmaz (ne zaman kullanıldığı görülebilsin)
    public bool IptalEdildiMi { get; set; }
}
