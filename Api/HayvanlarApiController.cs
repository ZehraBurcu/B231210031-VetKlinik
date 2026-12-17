using Microsoft.AspNetCore.Mvc;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Api;

// Hayvanlar (sadece okuma). Kim neyi görür? -> HayvanService (sitedeki kuralın AYNISI).
[Route("api/hayvanlar")]
public class HayvanlarApiController : ApiTemelController
{
    private readonly HayvanService _hayvanService;
    private readonly AsiTakipService _asiTakipService;

    public HayvanlarApiController(HayvanService hayvanService, AsiTakipService asiTakipService)
    {
        _hayvanService = hayvanService;
        _asiTakipService = asiTakipService;
    }

    // GET /api/hayvanlar  -> 200
    [HttpGet]
    public async Task<ActionResult<List<HayvanDto>>> Listele()
    {
        var hayvanlar = await _hayvanService.ListeleAsync(await IstekSahibiAsync());
        return Ok(hayvanlar.Select(HayvanDto.Olustur).ToList());
    }

    // GET /api/hayvanlar/3  -> 200, başkasının hayvanıysa 404
    [HttpGet("{id:int}")]
    public async Task<ActionResult<HayvanDto>> Getir(int id)
    {
        var hayvan = await _hayvanService.GetirAsync(id, await IstekSahibiAsync());
        if (hayvan == null)
        {
            return NotFound(new HataDto("Hayvan bulunamadı."));
        }
        return Ok(HayvanDto.Olustur(hayvan));
    }

    // GET /api/hayvanlar/3/asilar  -> aşı geçmişi (yeni üstte)
    [HttpGet("{id:int}/asilar")]
    public async Task<ActionResult<List<AsiKaydiDto>>> Asilar(int id)
    {
        var sonuc = await _asiTakipService.HayvaninKayitlariAsync(id, await IstekSahibiAsync());
        if (!sonuc.BasariliMi)
        {
            return NotFound(new HataDto(sonuc.HataMesaji!));
        }
        return Ok(sonuc.Veri!.Select(AsiKaydiDto.Olustur).ToList());
    }
}
