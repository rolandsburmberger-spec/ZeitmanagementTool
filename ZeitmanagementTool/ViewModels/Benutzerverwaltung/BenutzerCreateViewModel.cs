using System.ComponentModel.DataAnnotations;
using ZeitmanagementTool.Constants;

namespace ZeitmanagementTool.ViewModels.Benutzerverwaltung
{
    public class BenutzerCreateViewModel
    {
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

        [Required(ErrorMessage = "Passwort ist erforderlich.")]
        [MinLength(8, ErrorMessage = "Das Passwort muss mindestens 8 Zeichen lang sein.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte geben Sie ein gültiges Passwort ein.")]
        [DataType(DataType.Password)]
        public string Passwort { get; set; } = string.Empty;

        [Required(ErrorMessage = "Bitte wiederholen Sie das Passwort.")]
        [DataType(DataType.Password)]
        [Display(Name = "Passwort bestätigen")]
        [Compare(nameof(Passwort), ErrorMessage = "Passwort und Bestätigung stimmen nicht überein.")]
        public string PasswortBestaetigung { get; set; } = string.Empty;

        public bool Aktiv { get; set; } = true;

        [Required(ErrorMessage = "Bitte wählen Sie eine Rolle aus.")]
        [RegularExpression("^(Admin|Manager|Employee)$", ErrorMessage = "Ungültige Rolle ausgewählt.")]
        public string Rolle { get; set; } = RoleNames.Employee;
    }
}
