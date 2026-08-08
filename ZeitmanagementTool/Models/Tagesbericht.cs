using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZeitmanagementTool.Models
{
    // Tagesbericht bündelt einen Arbeitstag eines Benutzers inkl. Zeitdaten und Einträgen.
    public class Tagesbericht
    {
        // Statuswerte für den Arbeitstag
        public const string StatusArbeitstag = "Arbeitstag";
        public const string StatusKrank = "Krank";
        public const string StatusFeiertag = "Feiertag";
        public const string StatusBerufsschule = "Berufsschule";
        public const string StatusUrlaub = "Urlaub";

        // Gültige Werte für Dropdowns und serverseitige Prüfung.
        public static readonly string[] GueltigeTagesstatuswerte =
        [
            StatusArbeitstag,
            StatusKrank,
            StatusFeiertag,
            StatusBerufsschule,
            StatusUrlaub
        ];

        public int Id { get; set; }

        [DataType(DataType.Date)]
        public DateTime Datum { get; set; } = DateTime.Today;

        [StringLength(150, ErrorMessage = "Der Titel darf maximal 150 Zeichen lang sein.")]
        public string Titel { get; set; } = string.Empty;

        [StringLength(4000, ErrorMessage = "Der Inhalt darf maximal 4000 Zeichen lang sein.")]
        public string Inhalt { get; set; } = string.Empty;

        public TimeSpan? Startzeit { get; set; }
        public TimeSpan? Endzeit { get; set; }

        [Range(0, 720, ErrorMessage = "Die Pause muss zwischen 0 und 720 Minuten liegen.")]
        public int PauseMinuten { get; set; }

        [Range(0, 720, ErrorMessage = "Die Sollarbeitszeit muss zwischen 0 und 720 Minuten liegen.")]
        public int SollArbeitszeitMinuten { get; set; } = 480;

        // Komforteigenschaft nur für die UI (wird nicht in DB gespeichert).
        [NotMapped]
        [Range(0, 24, ErrorMessage = "Sollzeit muss zwischen 0 und 24 Stunden liegen.")]
        public decimal SollArbeitszeitStunden
        {
            get => SollArbeitszeitMinuten / 60m;
            // Umrechnung von Stunden in Minuten, gerundet auf die nächste ganze Zahl.
            set => SollArbeitszeitMinuten = (int)Math.Round(value * 60m);
        }

        [Required(ErrorMessage = "Tagesstatus ist erforderlich.")]
        [StringLength(50, ErrorMessage = "Der Tagesstatus darf maximal 50 Zeichen lang sein.")]
        public string Tagesstatus { get; set; } = StatusArbeitstag;

        [Required(ErrorMessage = "Benutzerzuordnung ist erforderlich.")]
        public string UserId { get; set; } = string.Empty;
        public ApplicationUser? User { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        // Alle Aufgabenblöcke dieses Tages.
        public ICollection<TagesberichtEintrag> Eintraege { get; set; } = new List<TagesberichtEintrag>();

        // Alle Zeiterfassungen für diesen Tagesbericht.
        public ICollection<Zeiterfassung> Zeiterfassungen { get; set; } = new List<Zeiterfassung>();
    }
}
