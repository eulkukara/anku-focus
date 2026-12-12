using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace AnkuFocus.Models.DTOs
{
    // Odada o an aktif olan her bir öğrenciyi temsil eden DTO
    public class RoomParticipantDto
    {
        public int UserId { get; set; }
        public string UserName { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Department { get; set; } = "";
        public bool IsCreator { get; set; }
        public bool IsCurrentUser { get; set; }
    }

    // Odanın ortak canlı sayacının anlık durumunu taşıyan DTO
    public class RoomTimerStateDto
    {
        public string RoomType { get; set; } = "Pomodoro"; // Pomodoro veya Timer
        public string Phase { get; set; } = "Work";        // Work (Çalışma) veya Break (Mola)
        public bool IsRunning { get; set; }
        public int WorkMinutes { get; set; } = 25;
        public int BreakMinutes { get; set; } = 5;
        public int CurrentSeconds { get; set; }            // Pomodoro'da kalan, Timer'da geçen saniye
        public string? LastActionBy { get; set; }          // Sayacı en son başlatan/durduran kişi
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }

    // Her 2 saniyede bir polling ile arayüze dönen tam oda durumu paketi
    public class RoomLiveStatusDto
    {
        public int RoomId { get; set; }
        public string RoomName { get; set; } = "";
        public int MaxParticipants { get; set; }
        public int ActiveCount { get; set; }
        public List<RoomParticipantDto> Participants { get; set; } = new();
        public RoomTimerStateDto Timer { get; set; } = new();
    }

    // Arayüzden API'ye gönderilen sayaç kontrol komutu
    public class RoomTimerActionDto
    {
        [Required(ErrorMessage = "İşlem tipi zorunludur.")]
        public string Action { get; set; } = ""; // start, pause, reset, switchPhase, configure

        [Range(1, 180, ErrorMessage = "Çalışma süresi 1 ile 180 dakika arasında olmalıdır.")]
        public int? WorkMinutes { get; set; }

        [Range(1, 60, ErrorMessage = "Mola süresi 1 ile 60 dakika arasında olmalıdır.")]
        public int? BreakMinutes { get; set; }
    }
}