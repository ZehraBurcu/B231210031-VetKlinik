using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;

namespace VetKlinik.Areas.Admin.Controllers;

// Admin panelindeki TÜM controller'lar bu sınıftan türer.
// Böylece iki kural tek yerde yazılır:
//   [Area("Admin")]                 -> adresler /Admin/... ile başlar
//   [Authorize(Roles = Admin)]      -> sadece Admin rolü girebilir
// Yeni bir admin sayfası eklerken yetkiyi unutmak mümkün olmaz.
[Area("Admin")]
[Authorize(Roles = Roller.Admin)]
public abstract class AdminControllerBase : Controller
{
}
