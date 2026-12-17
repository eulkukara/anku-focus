using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace AnkuFocus.Models.DTOs
{
    public class RoomParticipantDto
    {
        public int UserId { get; set; }
        public string UserName { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Department { get; set; } = "";
        public bool IsCreator { get; set; }
        public bool IsCurrentUser { get; set; }
    }

    
    public class RoomTimerStateDto
    {
        public string RoomType { get; set; } = "Pomodoro"; 
        public string Phase { get; set; } = "Work";        
        public bool IsRunning { get; set; }
        public int WorkMinutes { get; set; } = 25;
        public int BreakMinutes { get; set; } = 5;
        public int CurrentSeconds { get; set; }            
        public string? LastActionBy { get; set; }          
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }


    public class RoomLiveStatusDto
    {
        public int RoomId { get; set; }
        public string RoomName { get; set; } = "";
        public int MaxParticipants { get; set; }
        public int ActiveCount { get; set; }
        public List<RoomParticipantDto> Participants { get; set; } = new();
        public RoomTimerStateDto Timer { get; set; } = new();
    }

    
    public class RoomTimerActionDto
    {
        [Required(ErrorMessage = "İşlem tipi zorunludur.")]
        public string Action { get; set; } = ""; 

        [Range(1, 180, ErrorMessage = "Çalışma süresi 1 ile 180 dakika arasında olmalıdır.")]
        public int? WorkMinutes { get; set; }

        [Range(1, 60, ErrorMessage = "Mola süresi 1 ile 60 dakika arasında olmalıdır.")]
        public int? BreakMinutes { get; set; }
    }
}