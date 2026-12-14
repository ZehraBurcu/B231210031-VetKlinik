namespace VetKlinik.ViewModels;

// Hizmeti katalogdan kaldırma onay ekranında gösterilen bilgiler
public class HizmetSilViewModel
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";

    // "Bu işlem X randevuyu iptal edecek" uyarısı için
    public int IptalEdilecekRandevuSayisi { get; set; }
}
