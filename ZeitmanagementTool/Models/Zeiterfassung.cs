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
                // Sekundengenau rechnen: Pausen unter einer Minute (z. B. 45s) gingen sonst
                // durch die Minuten-Rundung verloren. Startzeit ist Lokalzeit, daher DateTime.Now.
                // Bei Unterbrechung zählt die Zeit seit UnterbrochenAm nicht als Arbeitszeit.
                var end = Endzeit
                          ?? (IstUnterbrochen && UnterbrochenAm.HasValue ? UnterbrochenAm.Value : DateTime.Now);

                var pauseSekunden = (double)Math.Max(0, PauseGesamtSekunden);
                if (IstPausiert && PauseStartzeit.HasValue)
                {
                    pauseSekunden += Math.Max(0, (DateTime.Now - PauseStartzeit.Value).TotalSeconds);
                }

                var nettoSekunden = Math.Max(0, (end - Startzeit).TotalSeconds - pauseSekunden);
                var minuten = (int)Math.Round(nettoSekunden / 60.0);

                // Abgeschlossene Erfassungen zählen mindestens 1 Minute (analog zur Tagesbericht-Buchung).
                return Endzeit.HasValue ? Math.Max(1, minuten) : minuten;
            }
        }
    }
}
