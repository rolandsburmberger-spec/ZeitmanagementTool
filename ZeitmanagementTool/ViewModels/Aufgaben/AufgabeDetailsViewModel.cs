using System.ComponentModel.DataAnnotations;
using ZeitmanagementTool.Models;

namespace ZeitmanagementTool.ViewModels.Aufgaben
{
    public class AufgabeDetailsViewModel
    {
        public Aufgabe Aufgabe { get; init; } = new();
        public IReadOnlyList<KommentarListeItemViewModel> Kommentare { get; init; } = [];
        public IReadOnlyList<AufgabeZeiterfassungItemViewModel> Zeiterfassungen { get; init; } = [];
        public IReadOnlyList<AufgabeTageseintragItemViewModel> Tageseintraege { get; init; } = [];
        public KommentarCreateViewModel NeuerKommentar { get; init; } = new();
        public bool CanManageComments { get; init; }
        public bool CanTrackTime { get; init; }
        public string CurrentUserId { get; init; } = string.Empty;
        public bool HasActiveTrackingOnTask { get; init; }
        public bool IsActiveTrackingPaused { get; init; }
        public bool HasInterruptedTracking { get; init; }
        public int? InterruptedTrackingId { get; init; }
        public int? InterruptedTaskId { get; init; }
        public string InterruptedTaskTitle { get; init; } = string.Empty;
        public DateTime? InterruptedAt { get; init; }
    }

    public class AufgabeZeiterfassungItemViewModel
    {
        public int ZeiterfassungId { get; init; }
        public string BenutzerId { get; init; } = string.Empty;
        public string BenutzerName { get; init; } = string.Empty;
        public DateTime Startzeit { get; init; }
        public DateTime? Endzeit { get; init; }
        public int PauseGesamtMinuten { get; init; }
        public int PauseGesamtSekunden { get; init; }
        public int NettoMinuten { get; init; }
        public int TagesberichtId { get; init; }
        public bool IstAktiv { get; init; }
        public bool IstPausiert { get; init; }
        public bool IstUnterbrochen { get; init; }
        public DateTime? UnterbrochenAm { get; init; }
        public DateTime? PauseStartzeit { get; init; }
    }

    public class KommentarCreateViewModel
    {
        [Required(ErrorMessage = "Kommentar ist erforderlich.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte geben Sie einen gültigen Kommentar ein.")]
        [StringLength(2000, ErrorMessage = "Der Kommentar darf maximal 2000 Zeichen lang sein.")]
        public string Inhalt { get; set; } = string.Empty;

        public bool ManagerBenachrichtigen { get; set; }
    }

    public class KommentarEditViewModel
    {
        public int KommentarId { get; set; }
        public int AufgabeId { get; set; }

        [Required(ErrorMessage = "Kommentar ist erforderlich.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte geben Sie einen gültigen Kommentar ein.")]
        [StringLength(2000, ErrorMessage = "Der Kommentar darf maximal 2000 Zeichen lang sein.")]
        public string Inhalt { get; set; } = string.Empty;
    }

    public class KommentarListeItemViewModel
    {
        public int KommentarId { get; init; }
        public string Inhalt { get; init; } = string.Empty;
        public DateTime Erstellungsdatum { get; init; }
        public string AutorName { get; init; } = string.Empty;
        public string AutorId { get; init; } = string.Empty;
    }

    public class AufgabeTageseintragItemViewModel
    {
        public int EintragId { get; init; }
        public int TagesberichtId { get; init; }
        public DateTime Datum { get; init; }
        public DateTime Von { get; init; }
        public DateTime Bis { get; init; }
        public int DauerMinuten { get; init; }
        public string Beschreibung { get; init; } = string.Empty;
        public string BenutzerName { get; init; } = string.Empty;
        public string BenutzerId { get; init; } = string.Empty;
    }

    public class AufgabenTimelineEventViewModel
    {
        public DateTime Time { get; init; }
        public string Type { get; init; } = string.Empty;
        public AufgabeZeiterfassungItemViewModel? TimeItem { get; init; }
        public KommentarListeItemViewModel? CommentItem { get; init; }
        public AufgabeTageseintragItemViewModel? TageseintragItem { get; init; }
    }
}
