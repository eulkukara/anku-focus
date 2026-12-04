using System.Collections.Generic;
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
    [Authorize]
    public class FriendController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;

        public FriendController(ApplicationDbContext context, UserManager<User> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        
        [HttpGet]
        public async Task<IActionResult> Index(string? search)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
                return RedirectToAction("Login", "Account");

            
            var allRelations = await _context.Friendships
                .Include(f => f.SenderUser)
                .Include(f => f.ReceiverUser)
                .Where(f => f.SenderUserId == currentUser.Id || f.ReceiverUserId == currentUser.Id)
                .OrderByDescending(f => f.Id)
                .ToListAsync();

            
            var friends = allRelations
                .Where(f => f.Status == "Accepted")
                .ToList();

            
            var incomingRequests = allRelations
                .Where(f => f.Status == "Pending" && f.ReceiverUserId == currentUser.Id)
                .ToList();

            
            var outgoingRequests = allRelations
                .Where(f => f.Status == "Pending" && f.SenderUserId == currentUser.Id)
                .ToList();

            
            var blockedUsers = allRelations
                .Where(f => f.Status == "Blocked" && f.SenderUserId == currentUser.Id)
                .ToList();

           
            var searchResults = new List<User>();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();

                
                var excludedUserIds = allRelations
                    .Select(f => f.SenderUserId == currentUser.Id ? f.ReceiverUserId : f.SenderUserId)
                    .Distinct()
                    .ToList();

                excludedUserIds.Add(currentUser.Id); // Kendimizi de hariç tut

                searchResults = await _context.Users
                    .Where(u => !excludedUserIds.Contains(u.Id) &&
                                ((u.UserName != null && u.UserName.ToLower().Contains(term)) ||
                                 (u.FullName != null && u.FullName.ToLower().Contains(term))))
                    .OrderBy(u => u.UserName)
                    .Take(20)
                    .ToListAsync();
            }

            ViewBag.IncomingRequests = incomingRequests;
            ViewBag.OutgoingRequests = outgoingRequests;
            ViewBag.BlockedUsers = blockedUsers;
            ViewBag.SearchResults = searchResults;
            ViewBag.SearchQuery = search ?? "";
            ViewBag.CurrentUserId = currentUser.Id;

            return View(friends);
        }

        
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendRequest(int targetUserId, string? search)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
                return RedirectToAction("Login", "Account");

            if (currentUser.Id == targetUserId)
            {
                TempData["ErrorMessage"] = "Kendinize arkadaşlık isteği gönderemezsiniz.";
                return RedirectToAction(nameof(Index), new { search });
            }

            var targetExists = await _context.Users.AnyAsync(u => u.Id == targetUserId);
            if (!targetExists)
            {
                TempData["ErrorMessage"] = "Kullanıcı bulunamadı.";
                return RedirectToAction(nameof(Index), new { search });
            }

            
            var existingRelation = await _context.Friendships
                .FirstOrDefaultAsync(f =>
                    (f.SenderUserId == currentUser.Id && f.ReceiverUserId == targetUserId) ||
                    (f.SenderUserId == targetUserId && f.ReceiverUserId == currentUser.Id));

            if (existingRelation != null)
            {
                if (existingRelation.Status == "Blocked")
                    TempData["ErrorMessage"] = "Engelleme durumu nedeniyle bu kullanıcıya istek gönderilemez.";
                else if (existingRelation.Status == "Accepted")
                    TempData["ErrorMessage"] = "Bu kullanıcı zaten arkadaşınız.";
                else
                    TempData["ErrorMessage"] = "Bu kullanıcı ile aranızda zaten bekleyen bir istek var.";

                return RedirectToAction(nameof(Index), new { search });
            }

            var request = new Friendship
            {
                SenderUserId = currentUser.Id,
                ReceiverUserId = targetUserId,
                Status = "Pending"
            };

            _context.Friendships.Add(request);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Arkadaşlık isteği gönderildi.";
            return RedirectToAction(nameof(Index), new { search });
        }

        
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AcceptRequest(int friendshipId)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
                return RedirectToAction("Login", "Account");

            var request = await _context.Friendships.FindAsync(friendshipId);
            if (request == null || request.ReceiverUserId != currentUser.Id || request.Status != "Pending")
            {
                TempData["ErrorMessage"] = "Geçerli bir arkadaşlık isteği bulunamadı.";
                return RedirectToAction(nameof(Index));
            }

            request.Status = "Accepted";
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Arkadaşlık isteği kabul edildi.";
            return RedirectToAction(nameof(Index));
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeclineOrCancel(int friendshipId)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
                return RedirectToAction("Login", "Account");

            var request = await _context.Friendships.FindAsync(friendshipId);
            if (request == null || request.Status != "Pending" ||
                (request.ReceiverUserId != currentUser.Id && request.SenderUserId != currentUser.Id))
            {
                TempData["ErrorMessage"] = "İstek bulunamadı veya bu işlem için yetkiniz yok.";
                return RedirectToAction(nameof(Index));
            }

            bool isCancelingOwn = request.SenderUserId == currentUser.Id;
            _context.Friendships.Remove(request);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = isCancelingOwn ? "Gönderilen istek iptal edildi." : "Arkadaşlık isteği reddedildi.";
            return RedirectToAction(nameof(Index));
        }

        
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveFriend(int friendshipId)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
                return RedirectToAction("Login", "Account");

            var friendship = await _context.Friendships.FindAsync(friendshipId);
            if (friendship == null || friendship.Status != "Accepted" ||
                (friendship.SenderUserId != currentUser.Id && friendship.ReceiverUserId != currentUser.Id))
            {
                TempData["ErrorMessage"] = "Arkadaşlık kaydı bulunamadı.";
                return RedirectToAction(nameof(Index));
            }

            _context.Friendships.Remove(friendship);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Kullanıcı arkadaş listenizden çıkarıldı.";
            return RedirectToAction(nameof(Index));
        }

        
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BlockUser(int targetUserId)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
                return RedirectToAction("Login", "Account");

            if (currentUser.Id == targetUserId)
            {
                TempData["ErrorMessage"] = "Kendinizi engelleyemezsiniz.";
                return RedirectToAction(nameof(Index));
            }

            
            var nonBlockedRelations = await _context.Friendships
                .Where(f => f.Status != "Blocked" &&
                            ((f.SenderUserId == currentUser.Id && f.ReceiverUserId == targetUserId) ||
                             (f.SenderUserId == targetUserId && f.ReceiverUserId == currentUser.Id)))
                .ToListAsync();

            if (nonBlockedRelations.Any())
            {
                _context.Friendships.RemoveRange(nonBlockedRelations);
            }

            
            var alreadyBlocked = await _context.Friendships.AnyAsync(f =>
                f.SenderUserId == currentUser.Id &&
                f.ReceiverUserId == targetUserId &&
                f.Status == "Blocked");

            if (!alreadyBlocked)
            {
                _context.Friendships.Add(new Friendship
                {
                    SenderUserId = currentUser.Id,
                    ReceiverUserId = targetUserId,
                    Status = "Blocked"
                });
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Kullanıcı engellendi.";
            return RedirectToAction(nameof(Index));
        }

        
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnblockUser(int friendshipId)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
                return RedirectToAction("Login", "Account");

            
            var blockRecord = await _context.Friendships.FindAsync(friendshipId);
            if (blockRecord == null || blockRecord.Status != "Blocked" || blockRecord.SenderUserId != currentUser.Id)
            {
                TempData["ErrorMessage"] = "Engel kaydı bulunamadı veya bu işlem için yetkiniz yok.";
                return RedirectToAction(nameof(Index));
            }

            _context.Friendships.Remove(blockRecord);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Kullanıcının engeli kaldırıldı.";
            return RedirectToAction(nameof(Index));
        }
    }
}