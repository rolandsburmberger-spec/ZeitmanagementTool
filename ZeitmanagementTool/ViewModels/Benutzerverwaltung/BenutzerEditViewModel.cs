using System.ComponentModel.DataAnnotations;
using ZeitmanagementTool.Constants;

namespace ZeitmanagementTool.ViewModels.Benutzerverwaltung
{
    public class BenutzerEditViewModel
    {
        [Required]
        public string Id { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vorname ist erforderlich.")]
        [StringLength(100, ErrorMessage = "Der Vorname darf maximal 100 Zeichen lang sein.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte geben Sie einen gültigen Vornamen ein.")]
        public string Vorname { get; set; } = string.Empty;

        [Required(ErrorMessage = "Nachname ist erforderlich.")]
        [StringLength(100, ErrorMessage = "Der Nachname darf maximal 100 Zeichen lang sein.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte geben Sie einen gültigen Nachnamen ein.")]
        public string Nachname { get; set; } = string.Empty;

        [Required(ErrorMessage = "E-Mail-Adresse ist erforderlich.")]
        [EmailAddress(ErrorMessage = "Bitte geben Sie eine gültige E-Mail-Adresse ein.")]
        public string Email { get; set; } = string.Empty;

        public bool Aktiv { get; set; }

        [Required(ErrorMessage = "Bitte wählen Sie eine Rolle aus.")]
        [RegularExpression("^(Admin|Manager|Employee)$", ErrorMessage = "Ungültige Rolle ausgewählt.")]
        public string Rolle { get; set; } = RoleNames.Employee;

        [MinLength(8, ErrorMessage = "Das Passwort muss mindestens 8 Zeichen lang sein.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte geben Sie ein gültiges neues Passwort ein.")]
        [DataType(DataType.Password)]
        [Display(Name = "Neues Passwort")]
        public string? NeuesPasswort { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Neues Passwort bestätigen")]
        [Compare(nameof(NeuesPasswort), ErrorMessage = "Neues Passwort und Bestätigung stimmen nicht überein.")]
        public string? NeuesPasswortBestaetigung { get; set; }
    }
}
