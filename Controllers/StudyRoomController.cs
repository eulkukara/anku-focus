using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AnkuFocus.Data;
using AnkuFocus.Models;
using AnkuFocus.Models.ViewModels;

namespace AnkuFocus.Controllers
{
    [Authorize]
    public class StudyRoomController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;

        public StudyRoomController(ApplicationDbContext context, UserManager<User> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // 1. ÇALIŞMA ODALARI LİSTESİ (GET)
        [HttpGet]
        public async Task<IActionResult> Index(string? roomType)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return RedirectToAction("Login", "Account");

            // Sistemde hiç genel (Public) oda yoksa varsayılan kampüs odalarını otomatik oluştur
            var hasPublicRooms = await _context.StudyRooms.AnyAsync(r => r.AccessType == "Public");
            if (!hasPublicRooms)
            {
                var defaultRooms = new List<StudyRoom>
                {
                    new StudyRoom
                    {
                        Name = "Gölbaşı Kütüphanesi - Sessiz Salon",
                        Description = "Sınav haftaları için 25/5 ve 50/10 Pomodoro odaklı ortak çalışma alanı.",
                        RoomType = "Pomodoro",
                        MaxParticipants = 40,
                        AccessType = "Public",
                        CreatorId = user.Id
                    },
                    new StudyRoom
                    {
                        Name = "Bilgisayar Mühendisliği Laboratuvarı",
                        Description = "Kodlama, proje geliştirme ve ödevler için serbest zamanlayıcılı çalışma odası.",
                        RoomType = "Timer",
                        MaxParticipants = 30,
                        AccessType = "Public",
                        CreatorId = user.Id
                    },
                    new StudyRoom
                    {
                        Name = "Kampüs Kafe - Ortak Masa",
                        Description = "Hafif tempolu okuma ve tekrar çalışmaları için ortak çalışma masası.",
                        RoomType = "Pomodoro",
                        MaxParticipants = 25,
                        AccessType = "Public",
                        CreatorId = user.Id
                    }
                };

                _context.StudyRooms.AddRange(defaultRooms);
                await _context.SaveChangesAsync();
            }

            // Genel (Public) odaları kurucu bilgisiyle birlikte çek
            var publicQuery = _context.StudyRooms
                .Include(r => r.Creator)
                .Where(r => r.AccessType == "Public");

            // İsteğe bağlı Pomodoro / Timer filtresi
            if (!string.IsNullOrEmpty(roomType) && (roomType == "Pomodoro" || roomType == "Timer"))
            {
                publicQuery = publicQuery.Where(r => r.RoomType == roomType);
            }

            var publicRooms = await publicQuery
                .OrderByDescending(r => r.Id)
                .ToListAsync();

            // Kullanıcının kendi kurduğu özel (Private) odalar
            var myPrivateRooms = await _context.StudyRooms
                .Include(r => r.Creator)
                .Where(r => r.AccessType == "Private" && r.CreatorId == user.Id)
                .OrderByDescending(r => r.Id)
                .ToListAsync();

            ViewBag.MyPrivateRooms = myPrivateRooms;
            ViewBag.SelectedRoomType = roomType ?? "All";
            ViewBag.CurrentUserId = user.Id;
            ViewBag.IsAdmin = user.Role == "Admin";

            return View(publicRooms);
        }

        // 2. YENİ ODA OLUŞTURMA SAYFASI (GET)
        [HttpGet]
        public IActionResult Create()
        {
            return View(new CreateStudyRoomViewModel());
        }

        // 3. YENİ ODA KAYDETME (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateStudyRoomViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return RedirectToAction("Login", "Account");

            string? finalInviteCode = null;

            if (model.AccessType == "Private")
            {
                // Kullanıcı kod yazmadıysa otomatik 6 haneli davet kodu üret
                if (string.IsNullOrWhiteSpace(model.InviteCode))
                {
                    finalInviteCode = Guid.NewGuid().ToString("N")[..6].ToUpper();
                }
                else
                {
                    finalInviteCode = model.InviteCode.Trim().ToUpper();

                    // Aynı davet koduna sahip başka özel oda var mı kontrol et
                    var codeExists = await _context.StudyRooms
                        .AnyAsync(r => r.AccessType == "Private" && r.InviteCode == finalInviteCode);

                    if (codeExists)
                    {
                        ModelState.AddModelError("InviteCode", "Bu davet kodu başka bir oda tarafından kullanılıyor.");
                        return View(model);
                    }
                }
            }

            var newRoom = new StudyRoom
            {
                Name = model.Name.Trim(),
                Description = model.Description?.Trim(),
                RoomType = model.RoomType,
                MaxParticipants = model.MaxParticipants,
                AccessType = model.AccessType,
                InviteCode = finalInviteCode,
                CreatorId = user.Id
            };

            _context.StudyRooms.Add(newRoom);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"\"{newRoom.Name}\" odası başarıyla oluşturuldu.";
            return RedirectToAction(nameof(Details), new { id = newRoom.Id, code = newRoom.InviteCode });
        }

        // 4. DAVET KODUYLA ÖZEL ODAYA KATILMA (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> JoinByCode(string inviteCode)
        {
            if (string.IsNullOrWhiteSpace(inviteCode))
            {
                TempData["ErrorMessage"] = "Lütfen bir davet kodu girin.";
                return RedirectToAction(nameof(Index));
            }

            var normalizedCode = inviteCode.Trim().ToUpper();

            var room = await _context.StudyRooms
                .FirstOrDefaultAsync(r => r.AccessType == "Private"
                    && r.InviteCode != null
                    && r.InviteCode.ToUpper() == normalizedCode);

            if (room == null)
            {
                TempData["ErrorMessage"] = "Bu davet koduna ait bir özel oda bulunamadı.";
                return RedirectToAction(nameof(Index));
            }

            return RedirectToAction(nameof(Details), new { id = room.Id, code = room.InviteCode });
        }

        // 5. ODA İÇİ / DETAY EKRANI (GET)
        [HttpGet]
        public async Task<IActionResult> Details(int id, string? code)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return RedirectToAction("Login", "Account");

            var room = await _context.StudyRooms
                .Include(r => r.Creator)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (room == null)
                return NotFound();

            // Özel oda güvenlik kontrolü: Kurucu, Admin veya doğru davet koduna sahip kişiler girebilir
            if (room.AccessType == "Private")
            {
                var isCreatorOrAdmin = room.CreatorId == user.Id || user.Role == "Admin";
                var hasValidCode = !string.IsNullOrEmpty(code)
                    && string.Equals(code.Trim(), room.InviteCode, StringComparison.OrdinalIgnoreCase);

                if (!isCreatorOrAdmin && !hasValidCode)
                {
                    TempData["ErrorMessage"] = "Bu özel odaya erişmek için geçerli davet kodunu girmelisiniz.";
                    return RedirectToAction(nameof(Index));
                }
            }

            ViewBag.CurrentUserId = user.Id;
            ViewBag.IsAdmin = user.Role == "Admin";

            return View(room);
        }

        // 6. ODA SİLME (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return RedirectToAction("Login", "Account");

            var room = await _context.StudyRooms.FindAsync(id);
            if (room == null)
                return NotFound();

            // Sadece odayı kuran kişi veya Admin silebilir
            if (room.CreatorId != user.Id && user.Role != "Admin")
            {
                TempData["ErrorMessage"] = "Yalnızca kendi oluşturduğunuz odaları silebilirsiniz.";
                return RedirectToAction(nameof(Index));
            }

            // Odaya bağlı geçmiş oturumlar varsa yabancı anahtar hatası vermemesi için bağlantısını kopar
            var relatedSessions = await _context.StudySessions
                .Where(s => s.StudyRoomId == id)
                .ToListAsync();

            foreach (var session in relatedSessions)
            {
                session.StudyRoomId = null;
            }

            _context.StudyRooms.Remove(room);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"\"{room.Name}\" odası silindi.";
            return RedirectToAction(nameof(Index));
        }
    }
}