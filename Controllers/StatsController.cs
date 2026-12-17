using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AnkuFocus.Data;
using AnkuFocus.Models;

namespace AnkuFocus.Controllers
{
    // 8. HAFTA EKLENTİSİ: Çalışma istatistiklerini ve grafik verilerini hazırlayan Controller
    [Authorize]
    public class StatsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;

        public StatsController(ApplicationDbContext context, UserManager<User> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return RedirectToAction("Login", "Account");

            var sessions = await _context.StudySessions
                .Include(s => s.Tag)
                .Where(s => s.UserId == user.Id)
                .OrderByDescending(s => s.StartTime)
                .ToListAsync();

            var today = DateTime.UtcNow.Date;
            var weekStart = today.AddDays(-6);

            // Saniye kaydı varsa onu, yoksa dakika alanını baz al
            static int GetMinutes(StudySession s) =>
                s.DurationSeconds > 0 ? (int)Math.Round(s.DurationSeconds / 60.0) : s.DurationMinutes;

            int todayMinutes = sessions
                .Where(s => s.StartTime.Date == today)
                .Sum(GetMinutes);

            int weekMinutes = sessions
                .Where(s => s.StartTime.Date >= weekStart)
                .Sum(GetMinutes);

            int totalMinutes = sessions.Sum(GetMinutes);
            int totalSessions = sessions.Count;

            // Günlük çalışma serisi (Streak) hesabı
            var activeDays = sessions
                .Select(s => s.StartTime.Date)
                .Distinct()
                .OrderByDescending(d => d)
                .ToHashSet();

            int currentStreak = 0;
            var checkDate = activeDays.Contains(today) ? today : today.AddDays(-1);
            while (activeDays.Contains(checkDate))
            {
                currentStreak++;
                checkDate = checkDate.AddDays(-1);
            }

            // Son 7 gün grafiği için etiket ve değer listeleri
            var trCulture = new CultureInfo("tr-TR");
            var last7DaysLabels = new List<string>();
            var last7DaysMinutes = new List<int>();

            for (int i = 6; i >= 0; i--)
            {
                var date = today.AddDays(-i);
                last7DaysLabels.Add(date.ToString("ddd dd", trCulture));
                last7DaysMinutes.Add(sessions.Where(s => s.StartTime.Date == date).Sum(GetMinutes));
            }

            // Etiket (ders) bazlı dağılım grafiği
            var tagStats = sessions
                .GroupBy(s => s.Tag != null ? s.Tag.Name : "Etiketsiz")
                .Select(g => new
                {
                    TagName = g.Key,
                    Minutes = g.Sum(GetMinutes)
                })
                .Where(x => x.Minutes > 0)
                .OrderByDescending(x => x.Minutes)
                .ToList();

            ViewBag.TodayMinutes = todayMinutes;
            ViewBag.WeekMinutes = weekMinutes;
            ViewBag.TotalMinutes = totalMinutes;
            ViewBag.TotalSessions = totalSessions;
            ViewBag.CurrentStreak = currentStreak;

            ViewBag.Last7DaysLabels = last7DaysLabels;
            ViewBag.Last7DaysMinutes = last7DaysMinutes;
            ViewBag.TagLabels = tagStats.Select(t => t.TagName).ToList();
            ViewBag.TagMinutes = tagStats.Select(t => t.Minutes).ToList();

            // Son 5 çalışma oturumu
            return View(sessions.Take(5).ToList());
        }
    }
}