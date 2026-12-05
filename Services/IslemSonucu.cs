namespace VetKlinik.Services;

// Servis metotlarının ortak dönüş tipi (Result pattern).
// Servis hata durumunda exception FIRLATMAZ; bu nesneyi döndürür.
// Aynı sonuç üç yerde farklı gösterilir:
//   MVC  -> ModelState.AddModelError ile forma uyarı
//   API  -> BulunamadiMi ise 404, değilse 400 + JSON
//   MCP  -> HataMesaji doğrudan yapay zekâya metin olarak
public class IslemSonucu
{
    public bool BasariliMi { get; protected set; }
    public string? HataMesaji { get; protected set; }

    // Kayıt yok YA DA kayıt başka kullanıcıya ait.
    // İkisi bilerek aynı cevabı alır: id deneyen biri hangi kayıtların var olduğunu öğrenemez.
    public bool BulunamadiMi { get; protected set; }

    public static IslemSonucu Basarili() =>
        new IslemSonucu { BasariliMi = true };

    public static IslemSonucu Hata(string mesaj) =>
        new IslemSonucu { BasariliMi = false, HataMesaji = mesaj };

    public static IslemSonucu Bulunamadi(string mesaj = "Kayıt bulunamadı.") =>
        new IslemSonucu { BasariliMi = false, BulunamadiMi = true, HataMesaji = mesaj };
}

// Veri de döndüren sürüm: başarılıysa Veri dolu gelir.
// Örnek: IslemSonucu<Randevu> -> oluşturulan randevu
public class IslemSonucu<T> : IslemSonucu
{
    public T? Veri { get; private set; }

    public static IslemSonucu<T> Basarili(T veri) =>
        new IslemSonucu<T> { BasariliMi = true, Veri = veri };

    public static new IslemSonucu<T> Hata(string mesaj) =>
        new IslemSonucu<T> { BasariliMi = false, HataMesaji = mesaj };

    public static new IslemSonucu<T> Bulunamadi(string mesaj = "Kayıt bulunamadı.") =>
        new IslemSonucu<T> { BasariliMi = false, BulunamadiMi = true, HataMesaji = mesaj };
}
