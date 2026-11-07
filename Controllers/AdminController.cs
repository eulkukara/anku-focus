using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AnkuFocus.Models;
using System.Threading.Tasks;

namespace AnkuFocus.Controllers
{
    // Şu anlık sisteme giriş yapan herkes görebilir. 
    // İleride rol sistemini eklediğimizde burayı [Authorize(Roles = "Admin")] olarak değiştireceğiz.
    [Authorize] 
    public class AdminController : Controller
    {
        private readonly UserManager<User> _userManager;

        public AdminController(UserManager<User> userManager)
        {
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            // Veritabanındaki tüm kullanıcıları bir liste halinde çekiyoruz
            var users = await _userManager.Users.ToListAsync();
            
            // Çektiğimiz bu listeyi arayüze (View) gönderiyoruz
            return View(users);
        }
    }
}