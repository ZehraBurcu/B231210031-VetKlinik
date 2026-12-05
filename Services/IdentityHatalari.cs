using Microsoft.AspNetCore.Identity;

namespace VetKlinik.Services;

// Identity'nin İngilizce hata mesajlarından sık görülenleri Türkçeye çevirir.
// Hem üye kaydı (HesapController) hem veteriner hesabı açma (VeterinerService) kullanır.
public static class IdentityHatalari
{
    public static string Turkcelestir(IdentityError hata)
    {
        return hata.Code switch
        {
            "DuplicateUserName" or "DuplicateEmail" => "Bu e-posta ile zaten bir hesap var.",
            "InvalidEmail" => "Geçerli bir e-posta girin.",
            "PasswordTooShort" => "Şifre çok kısa.",
            _ => hata.Description
        };
    }
}
