namespace VetKlinik.Data;

// Sistemdeki üç rolün adları. Kodda "Admin" gibi yazıları elle yazmak yerine
// bu sabitler kullanılır; böylece yazım hatası derleme anında yakalanır.
// Kullanım: [Authorize(Roles = Roller.Admin)]
public static class Roller
{
    public const string Admin = "Admin";
    public const string Veteriner = "Veteriner";
    public const string Uye = "Uye";
}
