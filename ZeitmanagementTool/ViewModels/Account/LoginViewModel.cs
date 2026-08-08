using System.ComponentModel.DataAnnotations;

namespace ZeitmanagementTool.ViewModels.Account
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Bitte geben Sie Ihre E-Mail-Adresse ein.")]
        [EmailAddress(ErrorMessage = "Bitte geben Sie eine gültige E-Mail-Adresse ein.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Bitte geben Sie Ihr Passwort ein.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte geben Sie ein gültiges Passwort ein.")]
        [DataType(DataType.Password)]
        public string Passwort { get; set; } = string.Empty;

        [Display(Name = "Angemeldet bleiben")]
        public bool RememberMe { get; set; }
    }
}
