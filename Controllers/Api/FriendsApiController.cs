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
    /// Arkadaşlık listesi, bekleyen istekler ve öğrenci arama işlemleri için Web API uç noktalarını yönetir.
    /// Rota: /api/FriendsApi
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class FriendsApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;

        public FriendsApiController(ApplicationDbContext context, UserManager<User> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /api/FriendsApi
        // Giriş yapan kullanıcının kabul edilmiş arkadaşlarını JSON listesi olarak döndürür
        [HttpGet]
        public async Task<ActionResult<IEnumerable<FriendDto>>> GetFriends()
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var relations = await _context.Friendships
                .Include(f => f.SenderUser)
                .Include(f => f.ReceiverUser)
                .Where(f => f.Status == "Accepted" &&
                            (f.SenderUserId == currentUser.Id || f.ReceiverUserId == currentUser.Id))
                .ToListAsync();

            var friends = relations
                .Select(f =>
                {
                    var friend = f.SenderUserId == currentUser.Id ? f.ReceiverUser : f.SenderUser;
                    return friend == null ? null : new FriendDto
                    {
                        FriendshipId = f.Id,
                        UserId = friend.Id,
                        UserName = friend.UserName ?? "",
                        FullName = friend.FullName ?? "",
                        Department = friend.Department ?? "",
                        DailyStreak = friend.DailyStreak
                    };
                })
                .Where(dto => dto != null)
                .ToList();

            return Ok(friends);
        }

        // GET: /api/FriendsApi/requests
        // Bekleyen gelen ve gönderilen arkadaşlık isteklerini tek JSON listesinde döndürür
        [HttpGet("requests")]
        public async Task<ActionResult<IEnumerable<FriendRequestDto>>> GetPendingRequests()
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var pending = await _context.Friendships
                .Include(f => f.SenderUser)
                .Include(f => f.ReceiverUser)
                .Where(f => f.Status == "Pending" &&
                            (f.SenderUserId == currentUser.Id || f.ReceiverUserId == currentUser.Id))
                .OrderByDescending(f => f.Id)
                .ToListAsync();

            var result = pending
                .Select(f =>
                {
                    bool isIncoming = f.ReceiverUserId == currentUser.Id;
                    var otherUser = isIncoming ? f.SenderUser : f.ReceiverUser;

                    return otherUser == null ? null : new FriendRequestDto
                    {
                        FriendshipId = f.Id,
                        UserId = otherUser.Id,
                        UserName = otherUser.UserName ?? "",
                        FullName = otherUser.FullName ?? "",
                        Department = otherUser.Department ?? "",
                        Direction = isIncoming ? "Incoming" : "Outgoing"
                    };
                })
                .Where(dto => dto != null)
                .ToList();

            return Ok(result);
        }

        // GET: /api/FriendsApi/search?query=ali
        // Zaten ilişkisi/engeli bulunmayan öğrencileri kullanıcı adı veya isme göre arar
        [HttpGet("search")]
        public async Task<ActionResult<IEnumerable<UserSearchDto>>> SearchUsers([FromQuery] string query)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            if (string.IsNullOrWhiteSpace(query))
                return Ok(new List<UserSearchDto>());

            var term = query.Trim().ToLower();

            var excludedIds = await _context.Friendships
                .Where(f => f.SenderUserId == currentUser.Id || f.ReceiverUserId == currentUser.Id)
                .Select(f => f.SenderUserId == currentUser.Id ? f.ReceiverUserId : f.SenderUserId)
                .Distinct()
                .ToListAsync();

            excludedIds.Add(currentUser.Id);

            var users = await _context.Users
                .Where(u => !excludedIds.Contains(u.Id) &&
                            ((u.UserName != null && u.UserName.ToLower().Contains(term)) ||
                             (u.FullName != null && u.FullName.ToLower().Contains(term))))
                .OrderBy(u => u.UserName)
                .Take(20)
                .Select(u => new UserSearchDto
                {
                    UserId = u.Id,
                    UserName = u.UserName ?? "",
                    FullName = u.FullName ?? "",
                    Department = u.Department ?? ""
                })
                .ToListAsync();

            return Ok(users);
        }

        // POST: /api/FriendsApi/request/5
        // Hedef kullanıcıya API üzerinden yeni arkadaşlık isteği gönderir
        [HttpPost("request/{targetUserId:int}")]
        public async Task<IActionResult> SendRequest(int targetUserId)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            if (currentUser.Id == targetUserId)
                return BadRequest(new { message = "Kendinize arkadaşlık isteği gönderemezsiniz." });

            bool targetExists = await _context.Users.AnyAsync(u => u.Id == targetUserId);
            if (!targetExists)
                return NotFound(new { message = "Hedef kullanıcı bulunamadı." });

            var existingRelation = await _context.Friendships
                .FirstOrDefaultAsync(f =>
                    (f.SenderUserId == currentUser.Id && f.ReceiverUserId == targetUserId) ||
                    (f.SenderUserId == targetUserId && f.ReceiverUserId == currentUser.Id));

            if (existingRelation != null)
            {
                if (existingRelation.Status == "Blocked")
                    return BadRequest(new { message = "Engelleme durumu nedeniyle istek gönderilemiyor." });

                return BadRequest(new { message = "Bu kullanıcı ile zaten arkadaşsınız veya bekleyen bir isteğiniz var." });
            }

            var friendship = new Friendship
            {
                SenderUserId = currentUser.Id,
                ReceiverUserId = targetUserId,
                Status = "Pending"
            };

            _context.Friendships.Add(friendship);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Arkadaşlık isteği gönderildi.", friendshipId = friendship.Id });
        }

        // POST: /api/FriendsApi/accept/12
        // Gelen bir arkadaşlık isteğini API üzerinden kabul eder
        [HttpPost("accept/{friendshipId:int}")]
        public async Task<IActionResult> AcceptRequest(int friendshipId)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var request = await _context.Friendships.FindAsync(friendshipId);
            if (request == null || request.ReceiverUserId != currentUser.Id || request.Status != "Pending")
                return NotFound(new { message = "Geçerli bir arkadaşlık isteği bulunamadı." });

            request.Status = "Accepted";
            await _context.SaveChangesAsync();

            return Ok(new { message = "Arkadaşlık isteği kabul edildi." });
        }
    }
}