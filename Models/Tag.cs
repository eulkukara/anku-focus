using System.Collections.Generic; // List<StudySession> için gerekli
using System.ComponentModel.DataAnnotations;

namespace AnkuFocus.Models
{
    public class Tag
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Etiket adı zorunludur.")]
        [StringLength(50)]
        public string Name { get; set; } = "";

        [StringLength(7)] 
        public string ColorCode { get; set; } = "#38BDF8";

        // --- 4. HAFTA EKLENTİSİ: KULLANICI BAĞLANTISI ---

        // Etiketin hangi kullanıcıya ait olduğunu tutar (Her öğrenci kendi özel etiketlerini görür)
        public int UserId { get; set; }

        // Entity Framework üzerinden kullanıcı bilgisine erişim sağlayan navigation property
        public User? User { get; set; }

        // Bu etikete sahip çalışma oturumları
        public List<StudySession> StudySessions { get; set; } = new();
    }
}