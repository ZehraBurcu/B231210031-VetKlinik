namespace VetKlinik.ViewModels;

// Klinik silme (pasif yapma) onay ekranında gösterilen bilgiler
public class KlinikSilViewModel
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";

    // "Bu işlem X randevuyu iptal edecek" uyarısı için
    public int IptalEdilecekRandevuSayisi { get; set; }
}
