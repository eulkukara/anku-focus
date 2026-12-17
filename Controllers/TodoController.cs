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
    // 8. HAFTA EKLENTİSİ: Yapılacaklar (To-Do) listesi ve aylık takvim ekranını yöneten Controller
    [Authorize]
    public class TodoController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;

        public TodoController(ApplicationDbContext context, UserManager<User> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // 1. ANA SAYFA: Hem To-Do listesini hem de seçili aya ait takvim verilerini getirir
        [HttpGet]
        public async Task<IActionResult> Index(string filter = "all", int? year = null, int? month = null)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return RedirectToAction("Login", "Account");

            var now = DateTime.Now;
            int currentYear = year ?? now.Year;
            int currentMonth = month ?? now.Month;

            if (currentMonth < 1) { currentMonth = 12; currentYear--; }
            if (currentMonth > 12) { currentMonth = 1; currentYear++; }

            // Kullanıcının tüm görevlerini getir (filtreye göre süzülür)
            var todoQuery = _context.Todos
                .Where(t => t.UserId == user.Id);

            var allTodos = await todoQuery
                .OrderBy(t => t.IsCompleted)
                .ThenBy(t => t.DueDate.HasValue ? 0 : 1)
                .ThenBy(t => t.DueDate)
                .ThenByDescending(t => t.Id)
                .ToListAsync();

            var filteredTodos = filter?.ToLower() switch
            {
                "pending" => allTodos.Where(t => !t.IsCompleted).ToList(),
                "completed" => allTodos.Where(t => t.IsCompleted).ToList(),
                _ => allTodos
            };

            // Seçili ayın başlangıç ve bitiş tarihleri (PostgreSQL UTC uyumluluğu için)
            var monthStart = DateTime.SpecifyKind(new DateTime(currentYear, currentMonth, 1), DateTimeKind.Utc);
            var monthEnd = monthStart.AddMonths(1);

            // Takvimde gösterilecek çalışma oturumları
            var monthSessions = await _context.StudySessions
                .Include(s => s.Tag)
                .Where(s => s.UserId == user.Id && s.StartTime >= monthStart && s.StartTime < monthEnd)
                .OrderBy(s => s.StartTime)
                .ToListAsync();

            // Takvimde gösterilecek tarihli görevler / etkinlikler
            var monthTodos = allTodos
                .Where(t => t.DueDate.HasValue && t.DueDate.Value >= monthStart && t.DueDate.Value < monthEnd)
                .ToList();

            ViewBag.Filter = filter ?? "all";
            ViewBag.CurrentYear = currentYear;
            ViewBag.CurrentMonth = currentMonth;
            ViewBag.MonthSessions = monthSessions;
            ViewBag.MonthTodos = monthTodos;
            ViewBag.TotalCount = allTodos.Count;
            ViewBag.PendingCount = allTodos.Count(t => !t.IsCompleted);
            ViewBag.CompletedCount = allTodos.Count(t => t.IsCompleted);

            return View(filteredTodos);
        }

        // 2. YENİ GÖREV / TAKVİM ETKİNLİĞİ EKLEME
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string title, string? description, string? dueDate, int? year, int? month, string filter = "all")
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return RedirectToAction("Login", "Account");

            if (string.IsNullOrWhiteSpace(title))
            {
                TempData["ErrorMessage"] = "Görev veya etkinlik başlığı boş bırakılamaz.";
                return RedirectToAction(nameof(Index), new { filter, year, month });
            }

            // 8. HAFTA DÜZELTMESİ: dd/MM/yyyy formatındaki tarihi ayrıştırıp UTC'ye çevir
            DateTime? utcDueDate = null;
            if (!string.IsNullOrWhiteSpace(dueDate))
            {
                if (DateTime.TryParseExact(dueDate.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
                {
                    utcDueDate = DateTime.SpecifyKind(parsedDate, DateTimeKind.Utc);
                }
                else
                {
                    TempData["ErrorMessage"] = "Tarih formatı gg/aa/yyyy şeklinde olmalıdır.";
                    return RedirectToAction(nameof(Index), new { filter, year, month });
                }
            }

            var newTodo = new Todo
            {
                UserId = user.Id,
                Title = title.Trim(),
                Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                DueDate = utcDueDate,
                IsCompleted = false
            };

            _context.Todos.Add(newTodo);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Kayıt başarıyla eklendi.";
            return RedirectToAction(nameof(Index), new { filter, year, month });
        }

        // 3. TAMAMLANDI / BEKLİYOR DURUMUNU DEĞİŞTİRME (TİKLEME)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleComplete(int id, int? year, int? month, string filter = "all")
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return RedirectToAction("Login", "Account");

            var todo = await _context.Todos.FirstOrDefaultAsync(t => t.Id == id && t.UserId == user.Id);
            if (todo == null)
                return NotFound();

            todo.IsCompleted = !todo.IsCompleted;
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index), new { filter, year, month });
        }

        // 4. GÖREV / ETKİNLİK SİLME
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, int? year, int? month, string filter = "all")
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return RedirectToAction("Login", "Account");

            var todo = await _context.Todos.FirstOrDefaultAsync(t => t.Id == id && t.UserId == user.Id);
            if (todo == null)
                return NotFound();

            _context.Todos.Remove(todo);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Kayıt silindi.";
            return RedirectToAction(nameof(Index), new { filter, year, month });
        }
    }
}