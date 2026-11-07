using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using AnkuFocus.Models;
using AnkuFocus.Models.ViewModels;

namespace AnkuFocus.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<User> _userManager;
        private readonly SignInManager<User> _signInManager;

        public AccountController(UserManager<User> userManager, SignInManager<User> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = new User
            {
                UserName = model.Username,
                Email = model.Email,
                FullName = model.FullName ?? string.Empty,
                Department = model.Department ?? string.Empty
            };

            var result = await _userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                await _signInManager.SignInAsync(user, isPersistent: false);
                return RedirectToAction("Index", "Home");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.FindByNameAsync(model.UsernameOrEmail) 
                       ?? await _userManager.FindByEmailAsync(model.UsernameOrEmail);

            if (user != null)
            {
                var result = await _signInManager.PasswordSignInAsync(user.UserName!, model.Password, model.RememberMe, false);

                if (result.Succeeded)
                {
                    return RedirectToAction("Index", "Home");
                }
            }

            ModelState.AddModelError(string.Empty, "Geçersiz kullanıcı adı/e-posta veya şifre.");
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        
        [Authorize] 
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            // Sisteme o an giriş yapmış olan kullanıcıyı buluyoruz
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            // Veritabanındaki dolu bilgileri, az önce oluşturduğumuz ViewModel'e aktarıyoruz
            var model = new EditProfileViewModel
            {
                FullName = user.FullName,
                Department = user.Department,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber
            };

            // İçini doldurduğumuz bu modeli arayüze (View) gönderiyoruz
            return View(model);
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> Profile(EditProfileViewModel model)
        {
            // Adım 1'de koyduğumuz zorunluluk kurallarından (Required vs.) geçip geçmediğini kontrol ediyoruz
            if (!ModelState.IsValid) return View(model);

            // Yine giriş yapmış kullanıcıyı buluyoruz
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            // Formdan (model üzerinden) gelen yeni bilgileri veritabanındaki kullanıcının üstüne yazıyoruz
            user.FullName = model.FullName;
            user.Department = model.Department;
            user.Email = model.Email;
            user.PhoneNumber = model.PhoneNumber;

            // Identity'nin UpdateAsync metodu ile değişiklikleri PostgreSQL veritabanına kaydediyoruz
            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                // İşlem başarılıysa ekranda göstermek için bir başarı mesajı oluşturuyoruz
                ViewBag.SuccessMessage = "Profil bilgileriniz başarıyla güncellendi!";
                return View(model);
            }

            // Eğer veritabanına kaydederken bir hata çıkarsa, bu hataları form ekranına basıyoruz
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }

            return View(model);
        }
    }
}