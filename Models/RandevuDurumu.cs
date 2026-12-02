namespace VetKlinik.Models;

// Randevunun durumları ve izin verilen geçişler:
//
//   Bekliyor ──► Onaylandi ──► Tamamlandi   (hekim muayene notunu girer)
//      │  │          │
//      │  └──────────┴──► IptalEdildi       (hayvan sahibi vazgeçer / klinik ya da hekim pasif yapılır)
//      ▼
//   Reddedildi                              (admin veya hekim reddeder)
//
// Bu geçişler kodda RandevuOnayService.IzinliGecisler içinde tanımlıdır.
// Bekliyor ve Onaylandi durumundaki randevular hekimin o saatini DOLDURUR (karar 5c).
// Reddedildi ve IptalEdildi olanlar saati boşaltır.
public enum RandevuDurumu
{
    Bekliyor,
    Onaylandi,
    Reddedildi,
    IptalEdildi,
    Tamamlandi
}
