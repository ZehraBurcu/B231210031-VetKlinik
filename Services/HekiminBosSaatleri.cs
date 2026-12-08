namespace VetKlinik.Services;

// Bir hekimin o gündeki boş saatleri ("HH:mm") - MusaitlikService.TumHekimlerinBosSaatleriAsync döndürür
public record HekiminBosSaatleri(int VeterinerId, string Hekim, List<string> Saatler);
