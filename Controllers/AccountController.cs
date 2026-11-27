using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore; // Veritabanı sorguları için
using AnkuFocus.Data; // ApplicationDbContext için
using AnkuFocus.Models;
using AnkuFocus.Models.ViewModels;

namespace AnkuFocus.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<User> _userManager;
        private readonly SignInManager<User> _signInManager;
        private readonly ApplicationDbContext _context; // Oturum ve istatistik verileri için eklendi

        public AccountController(UserManager<User> userManager, SignInManager<User> signInManager, ApplicationDbContext context)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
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

        // =========================================================
        // 1. SOSYAL & İSTATİSTİKSEL PROFİL SAYFASI (GET)
        // 5. HAFTA: id parametresi ile başka kullanıcıların profilini görüntüleme ve gerçek arkadaş sayısı eklendi
        // =========================================================
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Profile(int? id = null)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return NotFound();

            // 5. HAFTA: id boşsa veya kendi id'mizse kendi profilimiz, farklıysa hedef öğrencinin profili açılır
            bool isOwnProfile = !id.HasValue || id.Value == currentUser.Id;
            User? targetUser = isOwnProfile
                ? currentUser
                : await _context.Users.FindAsync(id!.Value);

            if (targetUser == null) return NotFound();

            // 5. HAFTA: Başka birinin profiline bakılıyorsa aradaki arkadaşlık / engelleme durumunu kontrol et
            string relationStatus = "None";
            int? friendshipId = null;

            if (!isOwnProfile)
            {
                var relation = await _context.Friendships.FirstOrDefaultAsync(f =>
                    (f.SenderUserId == currentUser.Id && f.ReceiverUserId == targetUser.Id) ||
                    (f.SenderUserId == targetUser.Id && f.ReceiverUserId == currentUser.Id));

                if (relation != null)
                {
                    if (relation.Status == "Blocked")
                    {
                        TempData["ErrorMessage"] = "Gizlilik ayarları nedeniyle bu profile erişilemiyor.";
                        return RedirectToAction("Index", "Friend");
                    }

                    friendshipId = relation.Id;
                    if (relation.Status == "Accepted")
                        relationStatus = "Accepted";
                    else if (relation.Status == "Pending")
                        relationStatus = relation.SenderUserId == currentUser.Id ? "PendingSent" : "PendingReceived";
                }
            }

            var today = DateTime.UtcNow.Date;
            var yesterday = today.AddDays(-1);

            // Günlük Seri (Streak) Güncellik Kontrolü:
            // Eğer son 30 dk barajı geçilen tarih dünden bile eskiyse seri bozulmuş demektir -> 0'la
            if (targetUser.DailyStreak > 0 && targetUser.LastStudyDate?.Date < yesterday)
            {
                targetUser.DailyStreak = 0;
                await _userManager.UpdateAsync(targetUser);
            }

            // Kullanıcının tüm çalışma oturumlarını etiket isimleriyle birlikte çekiyoruz
            var sessions = await _context.StudySessions
                .Include(s => s.Tag)
                .Where(s => s.UserId == targetUser.Id)
                .ToListAsync();

            // 1. Odak Disiplini % Hesabı (Yalnızca Pomodoro oturumları üzerinden dakika ağırlıklı oran)
            var pomodoroSessions = sessions.Where(s => s.SessionType == "Pomodoro" && s.PlannedSeconds > 0).ToList();
            int focusScorePercent = 100; // Henüz Pomodoro yapmadıysa başlangıç disiplini %100 görünür
            if (pomodoroSessions.Any())
            {
                double totalWorked = pomodoroSessions.Sum(s => s.DurationSeconds);
                double totalPlanned = pomodoroSessions.Sum(s => s.PlannedSeconds);
                focusScorePercent = (int)Math.Round((totalWorked / totalPlanned) * 100);
                if (focusScorePercent > 100) focusScorePercent = 100;
            }

            // 2. Zaman Aralıkları (Bugün, Son 7 Gün, Son 30 Gün)
            var weekStart = today.AddDays(-6);
            var monthStart = today.AddDays(-29);

            var dailySessions = sessions.Where(s => s.StartTime >= today).ToList();
            var weeklySessions = sessions.Where(s => s.StartTime >= weekStart).ToList();
            var monthlySessions = sessions.Where(s => s.StartTime >= monthStart).ToList();

            // Etiket bazlı süre gruplama yardımcı fonksiyonu
            List<TagStatItem> GroupByTag(List<StudySession> list) => list
                .GroupBy(s => s.Tag?.Name ?? "Genel")
                .Select(g => new TagStatItem
                {
                    TagName = g.Key,
                    TotalSeconds = g.Sum(x => x.DurationSeconds)
                })
                .OrderByDescending(x => x.TotalSeconds)
                .ToList();

            // 5. HAFTA: Veritabanından kabul edilmiş (Accepted) gerçek arkadaş sayısını çekiyoruz
            int friendsCount = await _context.Friendships.CountAsync(f =>
                f.Status == "Accepted" &&
                (f.SenderUserId == targetUser.Id || f.ReceiverUserId == targetUser.Id));

            int incomingRequestsCount = isOwnProfile
                ? await _context.Friendships.CountAsync(f => f.ReceiverUserId == currentUser.Id && f.Status == "Pending")
                : 0;

            // ViewBag üzerinden tüm istatistikleri ve sosyal bilgileri Profile.cshtml sayfasına taşıyoruz
            ViewBag.Username = targetUser.UserName;
            ViewBag.Role = targetUser.Role;
            ViewBag.DailyStreak = targetUser.DailyStreak;
            ViewBag.BestDailyStreak = targetUser.BestDailyStreak;
            ViewBag.FocusScore = focusScorePercent;

            // 5. HAFTA: Sosyal modül verileri
            ViewBag.IsOwnProfile = isOwnProfile;
            ViewBag.ProfileUserId = targetUser.Id;
            ViewBag.FriendsCount = friendsCount;
            ViewBag.IncomingRequestsCount = incomingRequestsCount;
            ViewBag.RelationStatus = relationStatus;
            ViewBag.FriendshipId = friendshipId;

            // Günlük / Haftalık / Aylık toplam saniyeler ve etiket dağılımları
            ViewBag.DailyTotalSeconds = dailySessions.Sum(s => s.DurationSeconds);
            ViewBag.WeeklyTotalSeconds = weeklySessions.Sum(s => s.DurationSeconds);
            ViewBag.MonthlyTotalSeconds = monthlySessions.Sum(s => s.DurationSeconds);

            ViewBag.DailyTagStats = GroupByTag(dailySessions);
            ViewBag.WeeklyTagStats = GroupByTag(weeklySessions);
            ViewBag.MonthlyTagStats = GroupByTag(monthlySessions);

            var model = new EditProfileViewModel
            {
                FullName = targetUser.FullName,
                Department = targetUser.Department,
                // Gizlilik gereği e-posta ve telefon yalnızca kendi profilinde doldurulur
                Email = isOwnProfile ? targetUser.Email : string.Empty,
                PhoneNumber = isOwnProfile ? targetUser.PhoneNumber : string.Empty
            };

            return View(model);
        }

        // =========================================================
        // 2. PROFİL BİLGİLERİNİ DÜZENLEME SAYFASI (GET & POST)
        // =========================================================
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> EditProfile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var model = new EditProfileViewModel
            {
                FullName = user.FullName,
                Department = user.Department,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber
            };

            return View(model);
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> EditProfile(EditProfileViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            user.FullName = model.FullName;
            user.Department = model.Department;
            user.Email = model.Email;
            user.PhoneNumber = model.PhoneNumber;

            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                ViewBag.SuccessMessage = "Profil bilgileriniz başarıyla güncellendi!";
                return View(model);
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }

            return View(model);
        }

        // Eski POST rotasını da geriye dönük uyumluluk için koruyoruz
        [Authorize]
        [HttpPost]
        public async Task<IActionResult> Profile(EditProfileViewModel model)
        {
            return await EditProfile(model);
        }
    }

    // Profil sayfasındaki etiket bazlı istatistikleri taşıyan yardımcı sınıf
    public class TagStatItem
    {
        public string TagName { get; set; } = "";
        public int TotalSeconds { get; set; }
    }
}