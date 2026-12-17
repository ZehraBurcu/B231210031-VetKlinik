using Microsoft.AspNetCore.Mvc;

namespace VetKlinik.Api;

// GET /api/hesap/ben  -> anahtarın kime ait olduğunu döner ("ben kimim").
// Anahtarın çalıştığını denemek için en basit uç nokta.
[Route("api/hesap")]
public class HesapApiController : ApiTemelController
{
    [HttpGet("ben")]
    public async Task<IActionResult> Ben()
    {
        var istekSahibi = await IstekSahibiAsync();
        return Ok(new
        {
            eposta = User.Identity!.Name,
            rol = istekSahibi.Rol,
            veterinerId = istekSahibi.VeterinerId
        });
    }
}
