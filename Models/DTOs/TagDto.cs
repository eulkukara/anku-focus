using System.ComponentModel.DataAnnotations;

namespace AnkuFocus.Models.DTOs
{
    /// <summary>
    /// Kullanıcının sistem genelindeki ve kendine özel çalışma etiketlerini JSON olarak döndüren veri modeli.
    /// </summary>
    public class TagDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        // Sistem varsayılan etiketi mi (true) yoksa kullanıcıya özel mi (false) bilgisi
        public bool IsSystemDefault { get; set; }
    }

    /// <summary>
    /// API üzerinden yeni özel çalışma etiketi oluşturmak için kullanılan istek modeli.
    /// </summary>
    public class CreateTagDto
    {
        [Required(ErrorMessage = "Etiket adı zorunludur.")]
        [StringLength(50, MinimumLength = 2, ErrorMessage = "Etiket adı 2 ile 50 karakter arasında olmalıdır.")]
        public string Name { get; set; } = string.Empty;
    }
}