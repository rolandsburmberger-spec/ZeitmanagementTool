using System.ComponentModel.DataAnnotations;

namespace ZeitmanagementTool.Models
{
    // Einzelner Zeitblock innerhalb eines Tagesberichts (Aufgabe/Kunde/Zeitfenster).
    public class TagesberichtEintrag
    {
        public int Id { get; set; }

        public int TagesberichtId { get; set; }
        public Tagesbericht? Tagesbericht { get; set; }

        [Required]
        public int KundeId { get; set; }
        public Kunde? Kunde { get; set; }

        public int? AufgabeId { get; set; }
        public Aufgabe? Aufgabe { get; set; }

        [Required(ErrorMessage = "Eintragstitel ist erforderlich.")]
        [StringLength(150, ErrorMessage = "Der Eintragstitel darf maximal 150 Zeichen lang sein.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte geben Sie einen gültigen Eintragstitel ein.")]
        public string Titel { get; set; } = string.Empty;

        [Required(ErrorMessage = "Beschreibung ist erforderlich.")]
        [StringLength(2000, ErrorMessage = "Die Beschreibung darf maximal 2000 Zeichen lang sein.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte geben Sie eine gültige Beschreibung ein.")]
        public string Beschreibung { get; set; } = string.Empty;

        public DateTime Von { get; set; }
        public DateTime Bis { get; set; }

        // Berechnete Dauer in Minuten für Summen- und Restzeitlogik.
        public int DauerMinuten { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
