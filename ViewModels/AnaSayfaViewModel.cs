using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.ViewModels;

// Ana sayfa: herkesin gördüğü klinik/fiyat listesi + giriş yapana rolüne göre kişisel özet.
public class AnaSayfaViewModel
{
    // --- Herkes ---
    // Randevuya açık hizmetler, kliniğe göre gruplanmış
    public List<IGrouping<Klinik, KlinikHizmet>> Klinikler { get; set; } = new();

    // --- Giriş yapan ---
    public string? Ad { get; set; }

    // Üye: yaklaşan randevular ve dikkat isteyen aşılar (gecikti / yaklaşıyor)
    public List<Randevu> YaklasanRandevular { get; set; } = new();
    public List<AsiTakvimiSatiri> AsiUyarilari { get; set; } = new();

    // Hekim: bugünkü randevular ve onay bekleyen sayısı
    public List<Randevu> BugunkuRandevular { get; set; } = new();
    public int OnayBekleyenSayisi { get; set; }
}
