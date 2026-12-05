using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Giriş yapmış kullanıcıdan (ClaimsPrincipal) bir IstekSahibi nesnesi oluşturur.
// MVC, API ve MCP üçü de "User" bilgisini bu servise verir; böylece
// IstekSahibi her yerde AYNI şekilde oluşturulur.
public class IstekSahibiService
{
    private readonly VetKlinikDbContext _db;
    private readonly UserManager<Kullanici> _kullaniciYoneticisi;

    public IstekSahibiService(VetKlinikDbContext db, UserManager<Kullanici> kullaniciYoneticisi)
    {
        _db = db;
        _kullaniciYoneticisi = kullaniciYoneticisi;
    }

    public async Task<IstekSahibi> OlusturAsync(ClaimsPrincipal kullanici)
    {
        // Giriş yapan kullanıcının Id'si (Identity bunu cookie içinde taşır)
        string kullaniciId = _kullaniciYoneticisi.GetUserId(kullanici)
            ?? throw new InvalidOperationException("Giriş yapılmamış bir istek için IstekSahibi oluşturulamaz.");

        // Bir kullanıcıya tek rol veriyoruz; yine de öncelik sırası: Admin > Veteriner > Uye
        if (kullanici.IsInRole(Roller.Admin))
        {
            return new IstekSahibi(kullaniciId, Roller.Admin);
        }

        if (kullanici.IsInRole(Roller.Veteriner))
        {
            // Hekimin Veteriner tablosundaki Id'sini bul (randevu sorguları bununla yapılır)
            int? veterinerId = await _db.Veterinerler
                .Where(v => v.KullaniciId == kullaniciId)
                .Select(v => (int?)v.Id)
                .FirstOrDefaultAsync();

            return new IstekSahibi(kullaniciId, Roller.Veteriner, veterinerId);
        }

        return new IstekSahibi(kullaniciId, Roller.Uye);
    }
}
