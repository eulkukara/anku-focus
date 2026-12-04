using System.ComponentModel.DataAnnotations;

namespace AnkuFocus.Models.DTOs
{
    /// <summary>
    /// Web API üzerinden dışarıya JSON formatında döndürülecek çalışma odası veri kalıbı.
    /// Veritabanı entity'sindeki hassas kullanıcı alanlarını gizler ve yalnızca temel oda bilgilerini taşır.
    /// </summary>
    public class StudyRoomDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string RoomType { get; set; } = "Pomodoro";
        public int MaxParticipants { get; set; }
        public string AccessType { get; set; } = "Public";
        public int CreatorId { get; set; }
        public string CreatorName { get; set; } = string.Empty;
    }

    /// <summary>
    /// API'ye POST isteği ile yeni çalışma odası oluşturulurken gönderilecek istek modeli.
    /// Zorunlu alan ve karakter sınırı doğrulama kurallarını içerir.
    /// </summary>
    public class CreateStudyRoomDto
    {
        [Required(ErrorMessage = "Oda adı zorunludur.")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Oda adı 3 ile 100 karakter arasında olmalıdır.")]
        public string Name { get; set; } = string.Empty;

        [StringLength(300, ErrorMessage = "Açıklama en fazla 300 karakter olabilir.")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Çalışma modu seçilmelidir.")]
        public string RoomType { get; set; } = "Pomodoro";

        [Range(2, 50, ErrorMessage = "Katılımcı sayısı 2 ile 50 arasında olmalıdır.")]
        public int MaxParticipants { get; set; } = 20;

        [Required(ErrorMessage = "Erişim tipi seçilmelidir.")]
        public string AccessType { get; set; } = "Public";

        // Özel odalarda boş bırakılırsa API tarafında otomatik 6 haneli kod üretilir
        [StringLength(20, ErrorMessage = "Davet kodu en fazla 20 karakter olabilir.")]
        public string? InviteCode { get; set; }
    }
}