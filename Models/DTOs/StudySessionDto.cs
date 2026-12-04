using System;
using System.ComponentModel.DataAnnotations;

namespace AnkuFocus.Models.DTOs
{
    /// <summary>
    /// Geçmiş çalışma oturumlarını API üzerinden JSON olarak listelemek için kullanılan veri modeli.
    /// </summary>
    public class StudySessionDto
    {
        public int Id { get; set; }
        public string SessionType { get; set; } = "Pomodoro";
        public int PlannedSeconds { get; set; }
        public int DurationSeconds { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public string TagName { get; set; } = "Genel";
        public string? StudyRoomName { get; set; }
    }

    /// <summary>
    /// API'ye POST isteği ile tamamlanan yeni bir çalışma oturumunu kaydetmek için alınan istek modeli.
    /// </summary>
    public class CreateStudySessionDto
    {
        [Required(ErrorMessage = "Oturum türü zorunludur.")]
        public string SessionType { get; set; } = "Pomodoro";

        [Range(0, 86400, ErrorMessage = "Planlanan süre geçersiz.")]
        public int PlannedSeconds { get; set; }

        [Range(1, 86400, ErrorMessage = "Çalışma süresi en az 1 saniye olmalıdır.")]
        public int DurationSeconds { get; set; }

        public int? TagId { get; set; }
        public int? StudyRoomId { get; set; }
    }

    /// <summary>
    /// Kullanıcının günlük, haftalık odaklanma sürelerini ve seri bilgisini tek seferde döndüren özet modeli.
    /// </summary>
    public class StudySummaryDto
    {
        public int DailyStreak { get; set; }
        public int BestDailyStreak { get; set; }
        public int FocusScorePercent { get; set; }
        public int DailyTotalSeconds { get; set; }
        public int WeeklyTotalSeconds { get; set; }
    }
}