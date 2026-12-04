namespace AnkuFocus.Models.DTOs
{
    /// <summary>
    /// Kabul edilmiş arkadaş listesini API üzerinden JSON olarak döndürmek için kullanılan veri modeli.
    /// </summary>
    public class FriendDto
    {
        public int FriendshipId { get; set; }
        public int UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public int DailyStreak { get; set; }
    }

    /// <summary>
    /// Bekleyen gelen veya gönderilen arkadaşlık isteklerini temsil eden JSON modeli.
    /// </summary>
    public class FriendRequestDto
    {
        public int FriendshipId { get; set; }
        public int UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        // "Incoming" (Gelen) veya "Outgoing" (Gönderilen)
        public string Direction { get; set; } = string.Empty;
    }

    /// <summary>
    /// Öğrenci arama uç noktasından dönecek kullanıcı bilgilerini taşıyan sade JSON modeli.
    /// </summary>
    public class UserSearchDto
    {
        public int UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
    }
}