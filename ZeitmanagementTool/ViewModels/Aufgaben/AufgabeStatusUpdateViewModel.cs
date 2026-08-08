using System.ComponentModel.DataAnnotations;

namespace ZeitmanagementTool.ViewModels.Aufgaben
{
    public class AufgabeStatusUpdateViewModel
    {
        public int AufgabeId { get; set; }

        public string Titel { get; set; } = string.Empty;

        [Required(ErrorMessage = "Status ist erforderlich.")]
        [StringLength(30, ErrorMessage = "Der Status darf maximal 30 Zeichen lang sein.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte wählen Sie einen gültigen Status aus.")]
        public string Status { get; set; } = string.Empty;
    }
}
