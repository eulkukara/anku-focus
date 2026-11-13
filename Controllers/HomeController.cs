using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization; // Giriş kontrolü için
using Microsoft.AspNetCore.Identity; // Kullanıcıyı bulmak için
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using anku_focus.Models;
using AnkuFocus.Data; // Veritabanı bağlantısı
using AnkuFocus.Models; // User, Tag ve StudySession modelleri

namespace anku_focus.Controllers;

[Authorize] // Ana sayfaya (sayaç ekranına) yalnızca giriş yapmış öğrenciler erişebilir
public class HomeController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<User> _userManager;

    // Constructor üzerinden Veritabanı ve Kullanıcı Yöneticisini alıyoruz
    public HomeController(ApplicationDbContext context, UserManager<User> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // 1. ANA SAYFA (SAYAÇ EKRANI) AÇILIŞI
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return RedirectToAction("Login", "Account");
        }

        // Kullanıcının mevcut etiketlerini veritabanından çekiyoruz
        var userTags = await _context.Tags
            .Where(t => t.UserId == user.Id)
            .OrderBy(t => t.Id)
            .ToListAsync();

        // Kullanıcının hiç etiketi yoksa varsayılan olarak "Ders Çalışma" ve "Spor" etiketlerini oluşturuyoruz
        if (!userTags.Any())
        {
            var defaultTags = new List<Tag>
            {
                new Tag { Name = "Ders Çalışma", ColorCode = "#38BDF8", UserId = user.Id },
                new Tag { Name = "Spor", ColorCode = "#10B981", UserId = user.Id }
            };

            _context.Tags.AddRange(defaultTags);
            await _context.SaveChangesAsync();

            userTags = defaultTags;
        }

        // Etiket listesini ve kullanıcının güncel günlük serisini View'a gönderiyoruz
        ViewBag.Tags = userTags;
        ViewBag.DailyStreak = user.DailyStreak;

        return View();
    }

    // 2. YENİ ETİKET EKLEME (Sayfa yenilenmeden "+" butonuyla çalışır)
    [HttpPost]
    public async Task<IActionResult> AddTag([FromBody] CreateTagRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new { success = false, message = "Etiket adı boş olamaz." });
        }

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var cleanName = request.Name.Trim();

        // Aynı isimde etiketi zaten varsa tekrar ekleme, mevcut olanı döndür
        var existingTag = await _context.Tags
            .FirstOrDefaultAsync(t => t.UserId == user.Id && t.Name.ToLower() == cleanName.ToLower());

        if (existingTag != null)
        {
            return Ok(new { success = true, id = existingTag.Id, name = existingTag.Name });
        }

        var newTag = new Tag
        {
            Name = cleanName.Length > 50 ? cleanName.Substring(0, 50) : cleanName,
            ColorCode = "#38BDF8",
            UserId = user.Id
        };

        _context.Tags.Add(newTag);
        await _context.SaveChangesAsync();

        return Ok(new { success = true, id = newTag.Id, name = newTag.Name });
    }

    // 3. ÇALIŞMA OTURUMUNU KAYDETME VE GÜNLÜK STREAK GÜNCELLEME
    [HttpPost]
    public async Task<IActionResult> SaveSession([FromBody] SaveSessionRequest request)
    {
        if (request == null) return BadRequest(new { success = false, message = "Geçersiz veri." });

        // Kural: 60 saniyenin (1 dakikanın) altındaki çalışmalar veritabanına kaydedilmez
        if (request.DurationSeconds < 60)
        {
            return Ok(new { success = false, message = "1 dakikanın altındaki süreler kaydedilmedi." });
        }

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var nowUtc = DateTime.UtcNow;

        // Oturum nesnesini oluşturuyoruz
        var session = new StudySession
        {
            UserId = user.Id,
            TagId = request.TagId,
            SessionType = request.SessionType == "Timer" ? "Timer" : "Pomodoro",
            DurationSeconds = request.DurationSeconds,
            DurationMinutes = Math.Max(1, request.DurationSeconds / 60), // Eski sütunla uyumluluk için en az 1 dk
            PlannedSeconds = request.SessionType == "Pomodoro" ? request.PlannedSeconds : 0,
            StartTime = nowUtc.AddSeconds(-request.DurationSeconds),
            EndTime = nowUtc
        };

        _context.StudySessions.Add(session);
        await _context.SaveChangesAsync();

        // --- GÜNLÜK SERİ (DAILY STREAK) KONTROLÜ (30 DAKİKA = 1800 SANİYE BARAJI) ---
        var today = nowUtc.Date;
        var yesterday = today.AddDays(-1);

        // Bugün (UTC gün başlangıcından itibaren) toplam kaç saniye çalışıldığını hesaplıyoruz
        var todayTotalSeconds = await _context.StudySessions
            .Where(s => s.UserId == user.Id && s.EndTime >= today)
            .SumAsync(s => s.DurationSeconds);

        // Bugün toplam 30 dakikaya (1800 sn) ulaşıldıysa ve bugünün serisi henüz işlenmediyse:
        if (todayTotalSeconds >= 1800 && user.LastStudyDate?.Date != today)
        {
            if (user.LastStudyDate?.Date == yesterday)
            {
                // Dün de çalışılmışsa kesintisiz seri +1 artar
                user.DailyStreak += 1;
            }
            else
            {
                // İlk kez 30 dk geçiliyorsa veya arada gün boş kaldıysa seri 1'den başlar
                user.DailyStreak = 1;
            }

            // En iyi rekoru geçtiyse rekoru da güncelliyoruz
            if (user.DailyStreak > user.BestDailyStreak)
            {
                user.BestDailyStreak = user.DailyStreak;
            }

            user.LastStudyDate = today;
            await _userManager.UpdateAsync(user);
        }

        return Ok(new
        {
            success = true,
            dailyStreak = user.DailyStreak,
            todayMinutes = todayTotalSeconds / 60
        });
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}

// Frontend'den (JavaScript fetch) gelen JSON verilerini karşılayan yardımcı sınıflar
public class CreateTagRequest
{
    public string Name { get; set; } = "";
}

public class SaveSessionRequest
{
    public int? TagId { get; set; }
    public string SessionType { get; set; } = "Pomodoro";
    public int DurationSeconds { get; set; }
    public int PlannedSeconds { get; set; }
}
