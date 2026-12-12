using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AnkuFocus.Data;
using AnkuFocus.Models;
using AnkuFocus.Models.DTOs;
using AnkuFocus.Services;

namespace AnkuFocus.Controllers.Api
{
    // 7. HAFTA: Çalışma odalarının canlı katılımcı listesini ve ortak sayacını yöneten Web API controller
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class StudyRoomLiveApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;
        private readonly StudyRoomLiveService _liveService;

        public StudyRoomLiveApiController(
            ApplicationDbContext context,
            UserManager<User> userManager,
            StudyRoomLiveService liveService)
        {
            _context = context;
            _userManager = userManager;
            _liveService = liveService;
        }

        // 1. POLLING & HEARTBEAT: Her 2 saniyede bir odanın aktif kullanıcılarını ve ortak sayacını döner
        // GET: /api/StudyRoomLiveApi/{roomId}/status?code=...
        [HttpGet("{roomId:int}/status")]
        public async Task<IActionResult> GetStatus(int roomId, [FromQuery] string? code)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Unauthorized(new { message = "Oturum bulunamadı." });

            var room = await _context.StudyRooms.FirstOrDefaultAsync(r => r.Id == roomId);
            if (room == null)
                return NotFound(new { message = "Çalışma odası bulunamadı." });

            if (!HasRoomAccess(room, user, code))
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "Bu özel odaya erişim yetkiniz yok." });

            var (status, error) = _liveService.HeartbeatAndGetStatus(room, user);
            if (error != null)
                return BadRequest(new { message = error });

            return Ok(status);
        }

        // 2. ORTAK SAYAÇ KOMUTU: Başlat, Duraklat, Sıfırla, Faz Değiştir veya Süre Ayarla
        // POST: /api/StudyRoomLiveApi/{roomId}/timer?code=...
        [HttpPost("{roomId:int}/timer")]
        public async Task<IActionResult> ControlTimer(
            int roomId,
            [FromQuery] string? code,
            [FromBody] RoomTimerActionDto dto)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Unauthorized(new { message = "Oturum bulunamadı." });

            var room = await _context.StudyRooms.FirstOrDefaultAsync(r => r.Id == roomId);
            if (room == null)
                return NotFound(new { message = "Çalışma odası bulunamadı." });

            if (!HasRoomAccess(room, user, code))
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "Bu özel odaya erişim yetkiniz yok." });

            var (status, error) = _liveService.ApplyTimerAction(room, user, dto);
            if (error != null)
                return BadRequest(new { message = error });

            return Ok(status);
        }

        // 3. ODADAN ÇIKIŞ BİLDİRİMİ: Kullanıcı sayfadan ayrıldığında aktif listeden anında düşer
        // POST: /api/StudyRoomLiveApi/{roomId}/leave
        [HttpPost("{roomId:int}/leave")]
        public async Task<IActionResult> Leave(int roomId)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Unauthorized();

            _liveService.LeaveRoom(roomId, user.Id);
            return Ok(new { message = "Odadan çıkış bildirildi." });
        }

        // Özel (Private) odalarda sadece kurucu, Admin veya doğru davet koduna sahip öğrenci erişebilir
        private static bool HasRoomAccess(StudyRoom room, User user, string? code)
        {
            if (room.AccessType != "Private")
                return true;

            var isCreatorOrAdmin = room.CreatorId == user.Id || user.Role == "Admin";
            var hasValidCode = !string.IsNullOrWhiteSpace(code) &&
                string.Equals(code.Trim(), room.InviteCode, StringComparison.OrdinalIgnoreCase);

            return isCreatorOrAdmin || hasValidCode;
        }
    }
}