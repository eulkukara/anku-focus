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
using AnkuFocus.Models.DTOs;

namespace AnkuFocus.Controllers.Api
{
    /// <summary>
    /// Öğrencinin çalışma oturumları ve odak istatistikleri için Web API uç noktalarını yönetir.
    /// Rota: /api/StudySessionsApi
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class StudySessionsApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;

        public StudySessionsApiController(ApplicationDbContext context, UserManager<User> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /api/StudySessionsApi?take=20
        // Kullanıcının son çalışma oturumlarını etiket ve oda adlarıyla birlikte JSON listesi olarak döndürür
        [HttpGet]
        public async Task<ActionResult<IEnumerable<StudySessionDto>>> GetMySessions([FromQuery] int take = 20)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            if (take < 1) take = 1;
            if (take > 100) take = 100;

            var sessions = await _context.StudySessions
                .Include(s => s.Tag)
                .Include(s => s.StudyRoom)
                .Where(s => s.UserId == currentUser.Id)
                .OrderByDescending(s => s.StartTime)
                .Take(take)
                .Select(s => new StudySessionDto
                {
                    Id = s.Id,
                    SessionType = s.SessionType,
                    PlannedSeconds = s.PlannedSeconds,
                    DurationSeconds = s.DurationSeconds,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    TagName = s.Tag != null ? s.Tag.Name : "Genel",
                    StudyRoomName = s.StudyRoom != null ? s.StudyRoom.Name : null
                })
                .ToListAsync();

            return Ok(sessions);
        }

        // GET: /api/StudySessionsApi/summary
        // Günlük seri, odak disiplini ve günlük/haftalık toplam çalışma sürelerini özet JSON olarak verir
        [HttpGet("summary")]
        public async Task<ActionResult<StudySummaryDto>> GetMySummary()
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var today = DateTime.UtcNow.Date;
            var weekStart = today.AddDays(-6);

            var sessions = await _context.StudySessions
                .Where(s => s.UserId == currentUser.Id)
                .ToListAsync();

            var pomodoroSessions = sessions.Where(s => s.SessionType == "Pomodoro" && s.PlannedSeconds > 0).ToList();
            int focusScorePercent = 100;
            if (pomodoroSessions.Any())
            {
                double totalWorked = pomodoroSessions.Sum(s => s.DurationSeconds);
                double totalPlanned = pomodoroSessions.Sum(s => s.PlannedSeconds);
                focusScorePercent = Math.Min(100, (int)Math.Round((totalWorked / totalPlanned) * 100));
            }

            var summary = new StudySummaryDto
            {
                DailyStreak = currentUser.DailyStreak,
                BestDailyStreak = currentUser.BestDailyStreak,
                FocusScorePercent = focusScorePercent,
                DailyTotalSeconds = sessions.Where(s => s.StartTime >= today).Sum(s => s.DurationSeconds),
                WeeklyTotalSeconds = sessions.Where(s => s.StartTime >= weekStart).Sum(s => s.DurationSeconds)
            };

            return Ok(summary);
        }

        // POST: /api/StudySessionsApi
        // Tamamlanan bir odaklanma oturumunu API üzerinden kaydeder ve günlük seriyi günceller
        [HttpPost]
        public async Task<ActionResult<StudySessionDto>> CreateSession([FromBody] CreateStudySessionDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            if (dto.SessionType != "Pomodoro" && dto.SessionType != "Timer")
                return BadRequest(new { message = "Oturum türü yalnızca 'Pomodoro' veya 'Timer' olabilir." });

            Tag? selectedTag = null;
            if (dto.TagId.HasValue)
            {
                selectedTag = await _context.Tags.FirstOrDefaultAsync(t =>
                    t.Id == dto.TagId.Value && (t.UserId == null || t.UserId == currentUser.Id));

                if (selectedTag == null)
                    return BadRequest(new { message = "Geçersiz etiket seçimi." });
            }

            StudyRoom? selectedRoom = null;
            if (dto.StudyRoomId.HasValue)
            {
                selectedRoom = await _context.StudyRooms.FindAsync(dto.StudyRoomId.Value);
                if (selectedRoom == null)
                    return BadRequest(new { message = "Belirtilen çalışma odası bulunamadı." });
            }

            var endTime = DateTime.UtcNow;
            var startTime = endTime.AddSeconds(-dto.DurationSeconds);

            var session = new StudySession
            {
                UserId = currentUser.Id,
                SessionType = dto.SessionType,
                PlannedSeconds = dto.PlannedSeconds,
                DurationSeconds = dto.DurationSeconds,
                StartTime = startTime,
                EndTime = endTime,
                TagId = selectedTag?.Id,
                StudyRoomId = selectedRoom?.Id
            };

            _context.StudySessions.Add(session);
            await _context.SaveChangesAsync();

            // Günlük toplam çalışma 30 dakikayı (1800 sn) geçtiyse günlük seriyi güncelle
            var today = DateTime.UtcNow.Date;
            int todayTotalSeconds = await _context.StudySessions
                .Where(s => s.UserId == currentUser.Id && s.StartTime >= today)
                .SumAsync(s => s.DurationSeconds);

            if (todayTotalSeconds >= 1800 && currentUser.LastStudyDate?.Date != today)
            {
                var yesterday = today.AddDays(-1);
                currentUser.DailyStreak = (currentUser.LastStudyDate?.Date == yesterday)
                    ? currentUser.DailyStreak + 1
                    : 1;

                if (currentUser.DailyStreak > currentUser.BestDailyStreak)
                    currentUser.BestDailyStreak = currentUser.DailyStreak;

                currentUser.LastStudyDate = today;
                await _userManager.UpdateAsync(currentUser);
            }

            var resultDto = new StudySessionDto
            {
                Id = session.Id,
                SessionType = session.SessionType,
                PlannedSeconds = session.PlannedSeconds,
                DurationSeconds = session.DurationSeconds,
                StartTime = session.StartTime,
                EndTime = session.EndTime,
                TagName = selectedTag?.Name ?? "Genel",
                StudyRoomName = selectedRoom?.Name
            };

            return CreatedAtAction(nameof(GetMySessions), new { id = session.Id }, resultDto);
        }
    }
}