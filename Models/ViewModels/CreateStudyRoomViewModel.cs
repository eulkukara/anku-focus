using System.ComponentModel.DataAnnotations;

namespace AnkuFocus.Models.ViewModels
{
    public class CreateStudyRoomViewModel
    {
        [Required(ErrorMessage = "Oda adı zorunludur.")]
        [StringLength(100, ErrorMessage = "Oda adı en fazla 100 karakter olabilir.")]
        [Display(Name = "Oda Adı")]
        public string Name { get; set; } = "";

        [StringLength(500, ErrorMessage = "Açıklama en fazla 500 karakter olabilir.")]
        [Display(Name = "Oda Açıklaması")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Oda tipi seçilmelidir.")]
        [Display(Name = "Çalışma Modu")]
        public string RoomType { get; set; } = "Pomodoro"; // Pomodoro veya Timer

        [Range(2, 50, ErrorMessage = "Katılımcı sayısı 2 ile 50 arasında olmalıdır.")]
        [Display(Name = "Maksimum Katılımcı")]
        public int MaxParticipants { get; set; } = 20;

        [Required(ErrorMessage = "Erişim tipi seçilmelidir.")]
        [Display(Name = "Erişim Tipi")]
        public string AccessType { get; set; } = "Public"; // Public veya Private

        [StringLength(20, ErrorMessage = "Davet kodu en fazla 20 karakter olabilir.")]
        [Display(Name = "Davet Kodu")]
        public string? InviteCode { get; set; }
    }
}