using Microsoft.AspNetCore.Mvc;
using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Api;

// Randevu almak için gereken bilgiler: klinikler + hizmetler, hekimler, boş saatler.
[Route("api")]
public class KliniklerApiController : ApiTemelController
{
    private readonly MusaitlikService _musaitlikService;

    public KliniklerApiController(MusaitlikService musaitlikService)
    {
        _musaitlikService = musaitlikService;
    }

    // GET /api/klinikler               -> randevuya açık klinikler ve hizmetleri
    // GET /api/klinikler?hizmet=aşı    -> sadece adında "aşı" geçen hizmeti veren klinikler
    [HttpGet("klinikler")]
    public async Task<ActionResult<List<KlinikDto>>> Klinikler(string? hizmet)
    {
        var hizmetler = await _musaitlikService.RandevuyaAcikHizmetlerAsync();

        if (!string.IsNullOrWhiteSpace(hizmet))
        {
            hizmetler = hizmetler
                .Where(kh => kh.Hizmet.Ad.Contains(hizmet.Trim(), StringComparison.CurrentCultureIgnoreCase))
                .ToList();
        }

        // Satırları kliniğe göre grupla: her klinik bir kez, altında hizmetleri
        var sonuc = hizmetler
            .GroupBy(kh => kh.Klinik)
            .Select(g => KlinikDtoOlustur(g.Key, g))
            .ToList();
        return Ok(sonuc);
    }

    // GET /api/klinikler/1  -> 200 / 404
    [HttpGet("klinikler/{id:int}")]
    public async Task<ActionResult<KlinikDto>> Klinik(int id)
    {
        var hizmetler = (await _musaitlikService.RandevuyaAcikHizmetlerAsync())
            .Where(kh => kh.KlinikId == id)
            .ToList();
        if (hizmetler.Count == 0)
        {
            return NotFound(new HataDto("Klinik bulunamadı veya randevuya açık hizmeti yok."));
        }
        return Ok(KlinikDtoOlustur(hizmetler[0].Klinik, hizmetler));
    }

    // GET /api/klinik-hizmetler/2/hekimler  -> bu hizmeti verebilen hekimler
    [HttpGet("klinik-hizmetler/{id:int}/hekimler")]
    public async Task<ActionResult<List<HekimDto>>> Hekimler(int id)
    {
        if (await _musaitlikService.KlinikHizmetGetirAsync(id) == null)
        {
            return NotFound(new HataDto("Hizmet bulunamadı."));
        }
        var hekimler = await _musaitlikService.UygunHekimlerAsync(id);
        return Ok(hekimler.Select(v => new HekimDto(v.Id, $"Dr. {v.Kullanici.Ad} {v.Kullanici.Soyad}")).ToList());
    }

    // GET /api/musaitlik?klinikHizmetId=2&gun=2026-12-21               -> o gün boş saati olan TÜM hekimler
    // GET /api/musaitlik?klinikHizmetId=2&veterinerId=3&gun=2026-12-21  -> tek hekimin boş saatleri
    [HttpGet("musaitlik")]
    public async Task<IActionResult> Musaitlik(int klinikHizmetId, DateOnly gun, int? veterinerId)
    {
        if (veterinerId == null)
        {
            var hepsi = await _musaitlikService.TumHekimlerinBosSaatleriAsync(klinikHizmetId, gun);
            if (hepsi.BulunamadiMi)
            {
                return NotFound(new HataDto(hepsi.HataMesaji!));
            }
            if (!hepsi.BasariliMi)
            {
                return BadRequest(new HataDto(hepsi.HataMesaji!));
            }
            return Ok(hepsi.Veri);
        }

        var sonuc = await _musaitlikService.BosSaatlerAsync(klinikHizmetId, veterinerId.Value, gun);
        if (!sonuc.BasariliMi)
        {
            return BadRequest(new HataDto(sonuc.HataMesaji!));
        }
        var saatler = sonuc.Veri!.Select(s => s.ToString("HH:mm")).ToList();
        return Ok(new BosSaatlerDto(gun, klinikHizmetId, veterinerId.Value, saatler));
    }

    private static KlinikDto KlinikDtoOlustur(Klinik k, IEnumerable<KlinikHizmet> hizmetler) =>
        new(k.Id, k.Ad, k.Adres, k.Telefon,
            hizmetler.Select(kh => new KlinikHizmetDto(kh.Id, kh.Hizmet.Ad, kh.SureDakika, kh.Ucret)).ToList());
}
