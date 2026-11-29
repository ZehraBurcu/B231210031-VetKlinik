using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace VetKlinik.Models;

// Sisteme giriş yapan herkes (Admin, Veteriner, Üye) bir Kullanici'dır.
// IdentityUser'dan e-posta, şifre özeti, telefon gibi alanlar hazır gelir;
// biz sadece ad ve soyad ekliyoruz.
public class Kullanici : IdentityUser
{
    [Required]
    [StringLength(50)]
    public string Ad { get; set; } = "";

    [Required]
    [StringLength(50)]
    public string Soyad { get; set; } = "";
}
