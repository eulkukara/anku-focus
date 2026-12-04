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
    /// Çalışma oturumlarında kullanılan ders/konu etiketleri için Web API uç noktalarını yönetir.
    /// Rota: /api/TagsApi
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class TagsApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;

        public TagsApiController(ApplicationDbContext context, UserManager<User> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /api/TagsApi
        // Sistemdeki ortak etiketleri ve giriş yapan kullanıcıya ait özel etiketleri JSON listesi olarak döndürür
        [HttpGet]
        public async Task<ActionResult<IEnumerable<TagDto>>> GetTags()
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var tags = await _context.Tags
                .Where(t => t.UserId == null || t.UserId == currentUser.Id)
                .OrderBy(t => t.UserId != null)
                .ThenBy(t => t.Name)
                .Select(t => new TagDto
                {
                    Id = t.Id,
                    Name = t.Name,
                    IsSystemDefault = t.UserId == null
                })
                .ToListAsync();

            return Ok(tags);
        }

        // POST: /api/TagsApi
        // Kullanıcı için yeni bir özel çalışma etiketi oluşturur ve 201 Created döner
        [HttpPost]
        public async Task<ActionResult<TagDto>> CreateTag([FromBody] CreateTagDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            string cleanName = dto.Name.Trim();

            bool alreadyExists = await _context.Tags.AnyAsync(t =>
                (t.UserId == null || t.UserId == currentUser.Id) &&
                t.Name.ToLower() == cleanName.ToLower());

            if (alreadyExists)
                return BadRequest(new { message = "Bu isimde bir etiket zaten mevcut." });

            var tag = new Tag
            {
                Name = cleanName,
                UserId = currentUser.Id
            };

            _context.Tags.Add(tag);
            await _context.SaveChangesAsync();

            var resultDto = new TagDto
            {
                Id = tag.Id,
                Name = tag.Name,
                IsSystemDefault = false
            };

            return CreatedAtAction(nameof(GetTags), new { id = tag.Id }, resultDto);
        }
    }
}