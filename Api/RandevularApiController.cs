using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Api;

// Randevular: listeleme/filtreleme (tüm roller, kendi görebildikleri), oluşturma ve iptal (üye).
[Route("api/randevular")]
public class RandevularApiController : ApiTemelController
{
    private readonly RandevuAlmaService _randevuAlmaService;

    public RandevularApiController(RandevuAlmaService randevuAlmaService)
    {
        _randevuAlmaService = randevuAlmaService;
    }

    // GET /api/randevular?durum=Onaylandi&baslangic=2026-12-01&bitis=2026-12-31&hayvanId=5
    // Tüm filtreler isteğe bağlı. -> 200 (boş liste de 200'dür), tarih aralığı ters ise 400
    [HttpGet]
    public async Task<ActionResult<List<RandevuDto>>> Listele(
        RandevuDurumu? durum, DateOnly? baslangic, DateOnly? bitis, int? hayvanId)
    {
        if (baslangic != null && bitis != null && baslangic > bitis)
        {
            return BadRequest(new HataDto("baslangic, bitis tarihinden sonra olamaz."));
        }

        var randevular = await _randevuAlmaService.AraAsync(
            await IstekSahibiAsync(), durum, baslangic, bitis, hayvanId);
        return Ok(randevular.Select(RandevuDto.Olustur).ToList());
    }

    // GET /api/randevular/9  -> 200 / 404 (başkasının randevusu da 404)
    [HttpGet("{id:int}")]
    public async Task<ActionResult<RandevuDto>> Getir(int id)
    {
        var randevu = (await _randevuAlmaService.AraAsync(await IstekSahibiAsync(), randevuId: id))
            .FirstOrDefault();
        if (randevu == null)
        {
            return NotFound(new HataDto("Randevu bulunamadı."));
        }
        return Ok(RandevuDto.Olustur(randevu));
    }

    // POST /api/randevular  (sadece üye) -> 201 + Location başlığı / 400 / 404
    [HttpPost]
    [Authorize(Roles = Roller.Uye)]
    public async Task<ActionResult<RandevuDto>> Olustur(RandevuOlusturDto istek)
    {
        var istekSahibi = await IstekSahibiAsync();
        var sonuc = await _randevuAlmaService.OlusturAsync(
            istek.HayvanId, istek.KlinikHizmetId, istek.VeterinerId, istek.Baslangic!.Value, istekSahibi);

        if (sonuc.BulunamadiMi)
        {
            return NotFound(new HataDto(sonuc.HataMesaji!));
        }
        if (!sonuc.BasariliMi)
        {
            return BadRequest(new HataDto(sonuc.HataMesaji!));
        }

        // DTO için ilişkileri dolu haliyle tekrar oku
        var randevu = (await _randevuAlmaService.AraAsync(istekSahibi, randevuId: sonuc.Veri!.Id)).First();
        return CreatedAtAction(nameof(Getir), new { id = randevu.Id }, RandevuDto.Olustur(randevu));
    }

    // DELETE /api/randevular/9  (sadece üye) -> randevu SİLİNMEZ, "İptal edildi" olur -> 200 / 400 / 404
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roller.Uye)]
    public async Task<ActionResult<RandevuDto>> IptalEt(int id)
    {
        var istekSahibi = await IstekSahibiAsync();
        var sonuc = await _randevuAlmaService.SahibiIptalEtAsync(id, istekSahibi);

        if (sonuc.BulunamadiMi)
        {
            return NotFound(new HataDto(sonuc.HataMesaji!));
        }
        if (!sonuc.BasariliMi)
        {
            return BadRequest(new HataDto(sonuc.HataMesaji!));
        }

        var randevu = (await _randevuAlmaService.AraAsync(istekSahibi, randevuId: id)).First();
        return Ok(RandevuDto.Olustur(randevu));
    }
}
