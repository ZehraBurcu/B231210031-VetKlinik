using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Models;

namespace VetKlinik.Data;

// Veritabanı ile konuşan sınıf.
// IdentityDbContext<Kullanici>'dan türediği için Identity tabloları
// (AspNetUsers, AspNetRoles ...) da otomatik olarak buraya dahildir.
public class VetKlinikDbContext : IdentityDbContext<Kullanici>
{
    public VetKlinikDbContext(DbContextOptions<VetKlinikDbContext> options) : base(options)
    {
    }

    // Klinik tarafı
    public DbSet<Klinik> Klinikler => Set<Klinik>();
    public DbSet<Hizmet> Hizmetler => Set<Hizmet>();
    public DbSet<KlinikHizmet> KlinikHizmetler => Set<KlinikHizmet>();
    public DbSet<CalismaSaati> CalismaSaatleri => Set<CalismaSaati>();
    public DbSet<KapaliGun> KapaliGunler => Set<KapaliGun>();

    // Hekim tarafı
    public DbSet<Veteriner> Veterinerler => Set<Veteriner>();
    public DbSet<Uzmanlik> Uzmanliklar => Set<Uzmanlik>();

    // Hayvan tarafı
    public DbSet<Hayvan> Hayvanlar => Set<Hayvan>();
    public DbSet<Tur> Turler => Set<Tur>();
    public DbSet<Asi> Asilar => Set<Asi>();
    public DbSet<AsiKaydi> AsiKayitlari => Set<AsiKaydi>();

    // Randevu tarafı
    public DbSet<Randevu> Randevular => Set<Randevu>();
    public DbSet<RandevuDurumGecmisi> RandevuDurumGecmisleri => Set<RandevuDurumGecmisi>();
    public DbSet<MuayeneNotu> MuayeneNotlari => Set<MuayeneNotu>();
    public DbSet<ApiAnahtari> ApiAnahtarlari => Set<ApiAnahtari>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Identity tablolarının ayarları (bunu çağırmazsak Identity çalışmaz)
        base.OnModelCreating(modelBuilder);

        // Her istekte anahtar özetle aranır -> benzersiz indeks (hem hızlı hem çakışmasız)
        modelBuilder.Entity<ApiAnahtari>()
            .HasIndex(a => a.Ozet)
            .IsUnique();

        // ---------------------------------------------------------------
        // 1) SİLME KURALI: Kendi tablolarımızda zincirleme silme YOK.
        //    İlişkili kaydı olan bir kayıt silinmek istenirse veritabanı reddeder.
        //    (Ana kayıtlar zaten silinmez, AktifMi=false yapılır.)
        // ---------------------------------------------------------------
        var bizimIliskiler = modelBuilder.Model.GetEntityTypes()
            .Where(t => t.ClrType.Namespace == "VetKlinik.Models")
            .SelectMany(t => t.GetForeignKeys());

        foreach (var iliski in bizimIliskiler)
        {
            iliski.DeleteBehavior = DeleteBehavior.Restrict;
        }

        // İstisna: Randevu silinirse, ona ait durum geçmişi ve muayene notu da silinir.
        // Bunlar randevudan bağımsız anlam taşımaz.
        modelBuilder.Entity<RandevuDurumGecmisi>()
            .HasOne(g => g.Randevu)
            .WithMany(r => r.DurumGecmisi)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<MuayeneNotu>()
            .HasOne(m => m.Randevu)
            .WithOne(r => r.MuayeneNotu)
            .HasForeignKey<MuayeneNotu>(m => m.RandevuId)
            .OnDelete(DeleteBehavior.Cascade);

        // ---------------------------------------------------------------
        // 2) BENZERSİZLİK KURALLARI
        // ---------------------------------------------------------------

        // Bir klinik aynı hizmeti iki kez tanımlayamaz
        modelBuilder.Entity<KlinikHizmet>()
            .HasIndex(kh => new { kh.KlinikId, kh.HizmetId })
            .IsUnique();

        // Bir kullanıcı hesabı en fazla bir veteriner kaydına bağlanabilir (bire bir)
        modelBuilder.Entity<Veteriner>()
            .HasIndex(v => v.KullaniciId)
            .IsUnique();

        // ---------------------------------------------------------------
        // 3) "TAM OLARAK BİRİ DOLU" KURALI - veritabanı seviyesinde de.
        //    Modeldeki Validate metodu formdan gelen veriyi kontrol eder;
        //    bu CHECK kısıtı ise başka bir yoldan gelen hatalı veriyi de engeller.
        // ---------------------------------------------------------------
        modelBuilder.Entity<CalismaSaati>().ToTable(t => t.HasCheckConstraint(
            "CK_CalismaSaati_TekSahip",
            "([KlinikId] IS NULL AND [VeterinerId] IS NOT NULL) OR ([KlinikId] IS NOT NULL AND [VeterinerId] IS NULL)"));

        modelBuilder.Entity<KapaliGun>().ToTable(t => t.HasCheckConstraint(
            "CK_KapaliGun_TekSahip",
            "([KlinikId] IS NULL AND [VeterinerId] IS NOT NULL) OR ([KlinikId] IS NOT NULL AND [VeterinerId] IS NULL)"));

        // ---------------------------------------------------------------
        // 4) RANDEVU AYARLARI
        // ---------------------------------------------------------------

        // Durumlar veritabanında sayı (0,1,2) yerine yazı ("Bekliyor") olarak saklanır;
        // tabloya bakınca ne olduğu okunur.
        modelBuilder.Entity<Randevu>()
            .Property(r => r.Durum)
            .HasConversion<string>()
            .HasMaxLength(20);

        modelBuilder.Entity<RandevuDurumGecmisi>()
            .Property(g => g.EskiDurum)
            .HasConversion<string>()
            .HasMaxLength(20);

        modelBuilder.Entity<RandevuDurumGecmisi>()
            .Property(g => g.YeniDurum)
            .HasConversion<string>()
            .HasMaxLength(20);

        // Çakışma kontrolü her seferinde "bu hekimin bu tarihteki randevuları" diye arar;
        // bu index o aramayı hızlandırır.
        modelBuilder.Entity<Randevu>()
            .HasIndex(r => new { r.VeterinerId, r.Baslangic });
    }
}
