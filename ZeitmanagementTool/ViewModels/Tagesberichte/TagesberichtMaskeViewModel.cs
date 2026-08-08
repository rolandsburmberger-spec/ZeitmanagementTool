using System.ComponentModel.DataAnnotations;

namespace ZeitmanagementTool.ViewModels.Tagesberichte
{
    public class TagesberichtMaskeViewModel
    {
        public int TagesberichtId { get; init; }
        public DateTime Datum { get; init; }
        public string MitarbeiterName { get; init; } = string.Empty;
        public string Tagesstatus { get; init; } = string.Empty;
        public bool IsSaved { get; init; }

        public string ZeitText { get; init; } = "-";
        public string PauseText { get; init; } = "00:00";
        public string GesamtstundenText { get; init; } = "00:00";
        public string GebuchteZeitText { get; init; } = "00:00";
        public string ArbeitszeitAusZeitdatenText { get; init; } = "00:00";
        public string FehlendeBuchungenText { get; init; } = "00:00";

        public TimeSpan? Startzeit { get; init; }
        public TimeSpan? Endzeit { get; init; }
        public int PauseMinuten { get; init; }

        public string Titel { get; init; } = string.Empty;
        public string Inhalt { get; init; } = string.Empty;

        public bool CanManageReport { get; init; }
        public string TaskSortOrder { get; init; } = "desc";

        public TagesberichtEintragFormViewModel NeuerEintrag { get; init; } = new();
        public IReadOnlyList<TagesberichtEintragRowViewModel> Eintraege { get; init; } = [];
        public IReadOnlyList<CustomerTaskGroupViewModel> CustomerTaskGroups { get; init; } = [];
    }

    public class TagesberichtEintragFormViewModel
    {
        public int TagesberichtId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Bitte wählen Sie einen Kunden aus.")]
        public int KundeId { get; set; }

        public int? AufgabeId { get; set; }

        [Required(ErrorMessage = "Beschreibung ist erforderlich.")]
        [StringLength(2000, ErrorMessage = "Die Beschreibung darf maximal 2000 Zeichen lang sein.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte geben Sie eine gültige Beschreibung ein.")]
        public string Beschreibung { get; set; } = string.Empty;

        public DateTime Von { get; set; }
        public DateTime Bis { get; set; }

        [Required(ErrorMessage = "Startzeit ist erforderlich.")]
        public TimeSpan? VonZeit { get; set; }

        [Required(ErrorMessage = "Endzeit ist erforderlich.")]
        public TimeSpan? BisZeit { get; set; }
    }

    public class TagesberichtEintragRowViewModel
    {
        public int Id { get; init; }
        public string Datum { get; init; } = string.Empty;
        public string Tag { get; init; } = string.Empty;
        public string Zeit { get; init; } = string.Empty;
        public string Stunden { get; init; } = string.Empty;
        public string Kunde { get; init; } = string.Empty;
        public int? AufgabeId { get; init; }
        public string Aufgabe { get; init; } = string.Empty;
        public string Beschreibung { get; init; } = string.Empty;
        public IReadOnlyList<TagesberichtKommentarRowViewModel> Kommentare { get; init; } = [];
    }

    public class TagesberichtKommentarRowViewModel
    {
        public int KommentarId { get; init; }
        public string Autor { get; init; } = string.Empty;
        public DateTime ErstelltAm { get; init; }
        public string Inhalt { get; init; } = string.Empty;
    }

    public class CustomerTaskGroupViewModel
    {
        public int CustomerId { get; init; }
        public string CustomerName { get; init; } = string.Empty;
        public IReadOnlyList<CustomerTaskItemViewModel> Tasks { get; init; } = [];
    }

    public class CustomerTaskItemViewModel
    {
        public int TaskId { get; init; }
        public string TaskTitle { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
    }
}
