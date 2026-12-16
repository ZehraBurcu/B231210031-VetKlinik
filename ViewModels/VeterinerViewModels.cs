using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Models;

namespace VetKlinik.ViewModels;

// Hekim ekleme formu: hesap bilgileri + klinik + uzmanlıklar
public class VeterinerEkleViewModel
{
    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50)]
    public string Ad { get; set; } = "";

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50)]
    public string Soyad { get; set; } = "";

    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta girin.")]
    [Display(Name = "E-posta")]
    public string Eposta { get; set; } = "";

    [Required(ErrorMessage = "Geçici şifre zorunludur.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Şifre en az 3 karakter olmalıdır.")]
    [Display(Name = "Geçici şifre")]
    public string GeciciSifre { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Bir klinik seçin.")]
    [Display(Name = "Klinik")]
    public int KlinikId { get; set; }

    // Seçilen uzmanlıkların Id'leri (onay kutularından gelir)
    public List<int> UzmanlikIdleri { get; set; } = new();

    // Açılır liste / onay kutusu seçenekleri (controller doldurur)
    public List<SelectListItem> KlinikSecenekleri { get; set; } = new();
    public List<SelectListItem> UzmanlikSecenekleri { get; set; } = new();
}

// Hekim düzenleme formu. Klinik ve e-posta sadece gösterilir, değiştirilemez.
public class VeterinerDuzenleViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50)]
    public string Ad { get; set; } = "";

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50)]
    public string Soyad { get; set; } = "";

    public List<int> UzmanlikIdleri { get; set; } = new();

    // Sadece gösterim
    public string Eposta { get; set; } = "";
    public string KlinikAdi { get; set; } = "";
    public List<SelectListItem> UzmanlikSecenekleri { get; set; } = new();
}

// Hekim detay sayfası: bilgiler + çalışma saatleri + izinler
public class VeterinerDetayViewModel
{
    public Veteriner Veteriner { get; set; } = null!;

    public List<CalismaSaati> CalismaSaatleri { get; set; } = new();
    public CalismaSaatiEkleViewModel YeniSaat { get; set; } = new();

    // Bilgi amaçlı: hekim saatleri bunların İÇİNDE olmalı (karar 5e)
    public List<CalismaSaati> KlinikSaatleri { get; set; } = new();

    public List<KapaliGun> KapaliGunler { get; set; } = new();
    public KapaliGunEkleViewModel YeniKapaliGun { get; set; } = new();
}

// Hekim kaldırma onay ekranı
public class VeterinerSilViewModel
{
    public int Id { get; set; }
    public string AdSoyad { get; set; } = "";
    public int IptalEdilecekRandevuSayisi { get; set; }
}
