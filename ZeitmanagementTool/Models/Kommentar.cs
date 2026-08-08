using System.ComponentModel.DataAnnotations;

namespace ZeitmanagementTool.Models
{
    // Modell für Kommentare, die von Benutzern zu Aufgaben hinzugefügt werden können. Enthält Informationen über den Inhalt des Kommentars, das Erstellungsdatum, die zugehörige Aufgabe und den Benutzer, der den Kommentar erstellt hat.
    public class Kommentar
    {
        public int KommentarId { get; set; }

        [Required(ErrorMessage = "Kommentar ist erforderlich.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte geben Sie einen gültigen Kommentar ein.")]
        [StringLength(2000, ErrorMessage = "Der Kommentar darf maximal 2000 Zeichen lang sein.")]
        public string Inhalt { get; set; } = string.Empty;

        public DateTime Erstellungsdatum { get; set; } = DateTime.UtcNow;

        [Required]
        public int AufgabeId { get; set; }
        public Aufgabe? Aufgabe { get; set; }

        [Required]
        public string BenutzerId { get; set; } = string.Empty;
        public ApplicationUser? Benutzer { get; set; }
    }
}
