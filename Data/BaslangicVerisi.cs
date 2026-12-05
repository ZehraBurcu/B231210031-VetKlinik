using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Models;

namespace VetKlinik.Data;

// Uygulama her açıldığında çalışır:
//   1) Bekleyen migration varsa veritabanını günceller,
//   2) Üç rol yoksa oluşturur,
//   3) Admin hesabı yoksa oluşturur.
// Zaten var olanlara dokunmaz, bu yüzden her açılışta güvenle çalışabilir.
public static class BaslangicVerisi
{
    public static async Task YukleAsync(IServiceProvider servisler)
    {
        using var scope = servisler.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VetKlinikDbContext>();
        var rolYoneticisi = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var kullaniciYoneticisi = scope.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
        var ayarlar = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        // 1) Veritabanını en son migration'a getir
        await db.Database.MigrateAsync();

        // 2) Roller
        foreach (var rol in new[] { Roller.Admin, Roller.Veteriner, Roller.Uye })
        {
            if (!await rolYoneticisi.RoleExistsAsync(rol))
            {
                await rolYoneticisi.CreateAsync(new IdentityRole(rol));
            }
        }

        // 3) Admin hesabı (bilgileri appsettings.json içindeki "Admin" bölümünden gelir)
        string adminEposta = ayarlar["Admin:Eposta"]!;
        string adminSifre = ayarlar["Admin:Sifre"]!;

        if (await kullaniciYoneticisi.FindByEmailAsync(adminEposta) == null)
        {
            var admin = new Kullanici
            {
                UserName = adminEposta,
                Email = adminEposta,
                EmailConfirmed = true,
                Ad = "Sistem",
                Soyad = "Yöneticisi"
            };

            await kullaniciYoneticisi.CreateAsync(admin, adminSifre);
            await kullaniciYoneticisi.AddToRoleAsync(admin, Roller.Admin);
        }
    }
}
