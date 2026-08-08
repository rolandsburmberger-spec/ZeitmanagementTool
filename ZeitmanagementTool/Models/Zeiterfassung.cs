using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZeitmanagementTool.Models
{
    public class Zeiterfassung
    {
        public int ZeiterfassungId { get; set; }

        [Required]
        public DateTime Startzeit { get; set; }

        public DateTime? Endzeit { get; set; }

        [Range(0, 1440, ErrorMessage = "Die Pause muss zwischen 0 und 1440 Minuten liegen.")]
        public int PauseGesamtMinuten { get; set; }

        public int PauseGesamtSekunden { get; set; }

        public DateTime? PauseStartzeit { get; set; }

        public bool IstAktiv { get; set; } = true;
        public bool IstPausiert { get; set; }
        public bool IstUnterbrochen { get; set; }
        public DateTime? UnterbrochenAm { get; set; }

        [Required]
        public int AufgabeId { get; set; }
        public Aufgabe? Aufgabe { get; set; }

        [Required]
        public int TagesberichtId { get; set; }
        public Tagesbericht? Tagesbericht { get; set; }

        [Required]
        public string BenutzerId { get; set; } = string.Empty;
        public ApplicationUser? Benutzer { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public int NettoMinuten
        {
            get
            {
                var end = Endzeit ?? DateTime.UtcNow;
                var total = (int)Math.Max(0, Math.Round((end - Startzeit).TotalMinutes));
                var pause = Math.Max(0, PauseGesamtMinuten);

                if (IstPausiert && PauseStartzeit.HasValue)
                {
                    pause += (int)Math.Max(0, Math.Round((DateTime.UtcNow - PauseStartzeit.Value).TotalMinutes));
                }

                // Abgeschlossene Erfassungen zählen mindestens 1 Minute (analog zur Tagesbericht-Buchung).
                var minimum = Endzeit.HasValue ? 1 : 0;
                return Math.Max(minimum, total - pause);
            }
        }
    }
}
