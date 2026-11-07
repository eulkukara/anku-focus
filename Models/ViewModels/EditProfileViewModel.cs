using System.ComponentModel.DataAnnotations;

namespace AnkuFocus.Models.ViewModels
{
    public class EditProfileViewModel
    {
        [Required(ErrorMessage = "Ad Soyad alanı zorunludur.")]
        [Display(Name = "Ad Soyad")]
        public string FullName { get; set; }

        [Required(ErrorMessage = "Bölüm alanı zorunludur.")]
        [Display(Name = "Bölüm")]
        public string Department { get; set; }

        [Required(ErrorMessage = "E-posta alanı zorunludur.")]
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
        [Display(Name = "E-posta")]
        public string Email { get; set; }
        
        [Display(Name = "Telefon Numarası")]
        public string PhoneNumber { get; set; }
    }
}