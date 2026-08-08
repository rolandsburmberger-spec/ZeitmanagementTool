using System.ComponentModel.DataAnnotations;

namespace ZeitmanagementTool.Models
{
    // Zentrales Aufgabenobjekt mit Status, Verantwortlichkeiten und optionalem Kundenbezug.
    public class Aufgabe
    {
        // Einheitliche Statuswerte für UI und Validierung.
        public const string StatusOffen = "Offen";
        public const string StatusInBearbeitung = "In Bearbeitung";
        public const string StatusPausiert = "Pausiert";
        public const string StatusFertig = "Bereit zum Testen";
        public const string StatusErledigt = "Erledigt";

        // Frühere Bezeichnung, wird beim Normalisieren auf StatusFertig gemappt.
        private const string LegacyStatusFertig = "Fertig";

        // Erlaubte Statusliste für Selects und serverseitige Prüfungen.
        public static readonly string[] GueltigeStatuswerte =
        [
            StatusOffen,
            StatusInBearbeitung,
            StatusFertig,
            StatusErledigt
        ];

        public static string NormalisiereStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
            {
                return StatusOffen;
            }

            if (string.Equals(status, StatusPausiert, StringComparison.OrdinalIgnoreCase))
            {
                return StatusInBearbeitung;
            }

            if (string.Equals(status, StatusOffen, StringComparison.OrdinalIgnoreCase))
            {
                return StatusOffen;
            }

            if (string.Equals(status, StatusInBearbeitung, StringComparison.OrdinalIgnoreCase))
            {
                return StatusInBearbeitung;
            }

            if (string.Equals(status, StatusFertig, StringComparison.OrdinalIgnoreCase)
                || string.Equals(status, LegacyStatusFertig, StringComparison.OrdinalIgnoreCase))
            {
                return StatusFertig;
            }

            if (string.Equals(status, StatusErledigt, StringComparison.OrdinalIgnoreCase))
            {
                return StatusErledigt;
            }

            return StatusOffen;
        }

        public static bool IstGueltigerStatus(string? status)
        {
            return GueltigeStatuswerte.Contains(status ?? string.Empty, StringComparer.OrdinalIgnoreCase);
        }

        public int AufgabeId { get; set; }

        [Required(ErrorMessage = "Titel ist erforderlich.")]
        [StringLength(100, ErrorMessage = "Der Titel darf maximal 100 Zeichen lang sein.")]
        public string Titel { get; set; } = string.Empty;

        [Required(ErrorMessage = "Beschreibung ist erforderlich.")]
        [StringLength(500, ErrorMessage = "Die Beschreibung darf maximal 500 Zeichen lang sein.")]
        public string Beschreibung { get; set; } = string.Empty;

        [Required(ErrorMessage = "Priorität ist erforderlich.")]
        [StringLength(20)]
        [Display(Name = "Priorität")]
        public string Prioritaet { get; set; } = "Mittel";

        [Required(ErrorMessage = "Status ist erforderlich.")]
        [StringLength(30)]
        public string Status { get; set; } = StatusOffen;

        public DateTime Erstellungsdatum { get; set; } = DateTime.Now;
        public DateTime? ErledigtAm { get; set; }
        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }

        public string? ErstelltVonBenutzerId { get; set; }
        public ApplicationUser? ErstelltVonBenutzer { get; set; }

        // Zusätzliche Manager, die wie der ursprüngliche Ersteller behandelt werden.
        // Sie dürfen unter anderem die Zeiterfassung für die Aufgabe starten.
        public ICollection<ApplicationUser> MitErsteller { get; set; } = new List<ApplicationUser>();

        [DataType(DataType.Date)]
        [Display(Name = "Fälligkeitsdatum")]
        public DateTime? Faelligkeitsdatum { get; set; }

        public string? ZugewiesenerBenutzerId { get; set; }
        public ApplicationUser? ZugewiesenerBenutzer { get; set; }
        public ICollection<ApplicationUser> ZugewieseneBenutzer { get; set; } = new List<ApplicationUser>();

        [Required(ErrorMessage = "Bitte einen Kunden auswählen.")]
        [Display(Name = "Kunde")]
        public int? KundeId { get; set; }
        public Kunde? Kunde { get; set; }

        // Navigationen für spätere Ausbaustufen (Zeiterfassung/Kommentare).
        public ICollection<Zeiterfassung> Zeiterfassungen { get; set; } = new List<Zeiterfassung>();
        public ICollection<Kommentar> Kommentare { get; set; } = new List<Kommentar>();

        public bool IstErledigtStatus()
        {
            return string.Equals(Status, StatusFertig, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(Status, StatusErledigt, StringComparison.OrdinalIgnoreCase);
        }
    }
}