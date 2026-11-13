using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity; 

namespace AnkuFocus.Models
{
    public class User : IdentityUser<int>
    {
        [Display(Name = "Ad Soyad")]
        public string FullName { get; set; } = "";
        
        [Display(Name = "Bölüm")]
        public string Department { get; set; } = "";
        
        public string Role { get; set; } = "Student"; // Admin veya Student
        
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // --- 4. HAFTA EKLENTİLERİ: GÜNLÜK ÇALIŞMA SERİSİ (STREAK) ---

        // Kullanıcının kesintisiz olarak en az 30 dk ders çalıştığı aktif gün serisi
        public int DailyStreak { get; set; } = 0;

        // Kullanıcının bugüne kadar ulaştığı en yüksek günlük seri rekoru
        public int BestDailyStreak { get; set; } = 0;

        // 30 dakika barajının en son geçildiği tarih (Aynı gün seriyi 2 kez artırmamak ve dünü kontrol etmek için)
        public DateTime? LastStudyDate { get; set; }
    }
}