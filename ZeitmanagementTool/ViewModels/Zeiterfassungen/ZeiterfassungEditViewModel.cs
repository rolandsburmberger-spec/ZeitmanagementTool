using System.ComponentModel.DataAnnotations;

namespace ZeitmanagementTool.ViewModels.Zeiterfassungen
{
    public class ZeiterfassungEditViewModel
    {
        public int ZeiterfassungId { get; set; }
        public int AufgabeId { get; set; }

        [Required(ErrorMessage = "Startzeit ist erforderlich.")]
        public DateTime Startzeit { get; set; }

        public DateTime? Endzeit { get; set; }

        [Range(0, 1440, ErrorMessage = "Pause muss zwischen 0 und 1440 Minuten liegen.")]
        public int PauseGesamtMinuten { get; set; }

        // Nur fuer die Kontextanzeige im Formular, wird nicht persistiert.
        public string AufgabeTitel { get; set; } = string.Empty;
    }

    public class ZeiterfassungIndexItemViewModel
    {
        public int ZeiterfassungId { get; init; }
        public string AufgabeTitel { get; init; } = string.Empty;
        public string BenutzerName { get; init; } = string.Empty;
        public string Datum { get; init; } = string.Empty;
        public string Zeitfenster { get; init; } = string.Empty;
        public string Pause { get; init; } = string.Empty;
        public string Netto { get; init; } = string.Empty;
        public int NettoMinuten { get; init; }
        public bool IstAktiv { get; init; }
        public bool IstPausiert { get; init; }
    }
}
