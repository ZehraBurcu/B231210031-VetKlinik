using VetKlinik.Data;

namespace VetKlinik.Services;

// "Servisi kim çağırıyor?" sorusunun cevabı.
// MVC controller, REST API ve MCP aracı bu nesneyi oluşturup servise verir:
//     _hayvanService.GetirAsync(id, istekSahibi)
// Servis de sahiplik kontrolünü bu bilgiyle yapar:
//   Admin     -> her şeyi görür
//   Veteriner -> kendi randevularını görür (VeterinerId ile)
//   Uye       -> sadece kendi hayvanlarını ve randevularını görür (KullaniciId ile)
public class IstekSahibi
{
    public string KullaniciId { get; }
    public string Rol { get; }

    // Sadece rolü Veteriner olanlarda dolu: Veteriner tablosundaki Id
    public int? VeterinerId { get; }

    public IstekSahibi(string kullaniciId, string rol, int? veterinerId = null)
    {
        KullaniciId = kullaniciId;
        Rol = rol;
        VeterinerId = veterinerId;
    }

    // Servis içinde okunaklı kontroller için kısayollar: if (istekSahibi.AdminMi) ...
    public bool AdminMi => Rol == Roller.Admin;
    public bool VeterinerMi => Rol == Roller.Veteriner;
    public bool UyeMi => Rol == Roller.Uye;
}
