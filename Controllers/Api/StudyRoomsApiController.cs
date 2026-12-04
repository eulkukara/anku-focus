using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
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
    /// Çalışma odaları için JSON tabanlı RESTful Web API uç noktalarını yönetir.
    /// Rota: /api/StudyRoomsApi
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class StudyRoomsApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;

        public StudyRoomsApiController(ApplicationDbContext context, UserManager<User> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /api/StudyRoomsApi?roomType=Pomodoro
        // Herkese açık çalışma odalarını JSON listesi olarak döndürür
        [HttpGet]
        public async Task<ActionResult<IEnumerable<StudyRoomDto>>> GetPublicRooms([FromQuery] string? roomType)
        {
            var query = _context.StudyRooms
                .Include(r => r.Creator)
                .Where(r => r.AccessType == "Public")
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(roomType) && (roomType == "Pomodoro" || roomType == "Timer"))
            {
                query = query.Where(r => r.RoomType == roomType);
            }

            var rooms = await query
                .OrderByDescending(r => r.Id)
                .Select(r => new StudyRoomDto
                {
                    Id = r.Id,
                    Name = r.Name,
                    Description = r.Description,
                    RoomType = r.RoomType,
                    MaxParticipants = r.MaxParticipants,
                    AccessType = r.AccessType,
                    CreatorId = r.CreatorId,
                    CreatorName = r.Creator != null && !string.IsNullOrWhiteSpace(r.Creator.FullName)
                        ? r.Creator.FullName
                        : (r.Creator != null ? r.Creator.UserName ?? "" : "")
                })
                .ToListAsync();

            return Ok(rooms);
        }

        // GET: /api/StudyRoomsApi/5
        // Belirtilen ID'ye sahip odanın detaylarını JSON olarak getirir
        [HttpGet("{id:int}")]
        public async Task<ActionResult<StudyRoomDto>> GetRoomById(int id)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var room = await _context.StudyRooms
                .Include(r => r.Creator)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (room == null)
                return NotFound(new { message = "Çalışma odası bulunamadı." });

            // Özel odalara API üzerinden yalnızca oda kurucusu veya Admin doğrudan erişebilir
            bool isAdmin = await _userManager.IsInRoleAsync(currentUser, "Admin") || currentUser.Role == "Admin";
            if (room.AccessType == "Private" && room.CreatorId != currentUser.Id && !isAdmin)
                return Forbid();

            var dto = new StudyRoomDto
            {
                Id = room.Id,
                Name = room.Name,
                Description = room.Description,
                RoomType = room.RoomType,
                MaxParticipants = room.MaxParticipants,
                AccessType = room.AccessType,
                CreatorId = room.CreatorId,
                CreatorName = room.Creator != null && !string.IsNullOrWhiteSpace(room.Creator.FullName)
                    ? room.Creator.FullName
                    : (room.Creator != null ? room.Creator.UserName ?? "" : "")
            };

            return Ok(dto);
        }

        // POST: /api/StudyRoomsApi
        // JSON gövdesi ile yeni çalışma odası oluşturur ve 201 Created döner
        [HttpPost]
        public async Task<ActionResult<StudyRoomDto>> CreateRoom([FromBody] CreateStudyRoomDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            if (dto.RoomType != "Pomodoro" && dto.RoomType != "Timer")
                return BadRequest(new { message = "Çalışma modu yalnızca 'Pomodoro' veya 'Timer' olabilir." });

            if (dto.AccessType != "Public" && dto.AccessType != "Private")
                return BadRequest(new { message = "Erişim tipi yalnızca 'Public' veya 'Private' olabilir." });

            string? finalInviteCode = null;
            if (dto.AccessType == "Private")
            {
                finalInviteCode = string.IsNullOrWhiteSpace(dto.InviteCode)
                    ? await GenerateUniqueInviteCodeAsync()
                    : dto.InviteCode.Trim().ToUpperInvariant();

                bool codeExists = await _context.StudyRooms.AnyAsync(r => r.InviteCode == finalInviteCode);
                if (codeExists)
                    return BadRequest(new { message = "Bu davet kodu zaten kullanılıyor." });
            }

            var room = new StudyRoom
            {
                Name = dto.Name.Trim(),
                Description = dto.Description?.Trim(),
                RoomType = dto.RoomType,
                MaxParticipants = dto.MaxParticipants,
                AccessType = dto.AccessType,
                InviteCode = finalInviteCode,
                CreatorId = currentUser.Id
            };

            _context.StudyRooms.Add(room);
            await _context.SaveChangesAsync();

            var resultDto = new StudyRoomDto
            {
                Id = room.Id,
                Name = room.Name,
                Description = room.Description,
                RoomType = room.RoomType,
                MaxParticipants = room.MaxParticipants,
                AccessType = room.AccessType,
                CreatorId = room.CreatorId,
                CreatorName = !string.IsNullOrWhiteSpace(currentUser.FullName) ? currentUser.FullName : (currentUser.UserName ?? "")
            };

            return CreatedAtAction(nameof(GetRoomById), new { id = room.Id }, resultDto);
        }

        // DELETE: /api/StudyRoomsApi/5
        // Odayı kurucusu veya Admin yetkisiyle siler
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteRoom(int id)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var room = await _context.StudyRooms.FindAsync(id);
            if (room == null)
                return NotFound(new { message = "Silinecek oda bulunamadı." });

            bool isAdmin = await _userManager.IsInRoleAsync(currentUser, "Admin") || currentUser.Role == "Admin";
            if (room.CreatorId != currentUser.Id && !isAdmin)
                return Forbid();

            _context.StudyRooms.Remove(room);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Çalışma odası başarıyla silindi.", deletedId = id });
        }

        // Özel odalar için benzersiz 6 haneli davet kodu üretir
        private async Task<string> GenerateUniqueInviteCodeAsync()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            string code;
            do
            {
                code = new string(Enumerable.Range(0, 6)
                    .Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)])
                    .ToArray());
            } while (await _context.StudyRooms.AnyAsync(r => r.InviteCode == code));

            return code;
        }
    }
}