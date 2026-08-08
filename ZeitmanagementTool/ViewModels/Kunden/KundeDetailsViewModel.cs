using ZeitmanagementTool.Models;

namespace ZeitmanagementTool.ViewModels.Kunden
{
    // Detailansicht eines Kunden inkl. zugehöriger Aufgaben und erfasster Zeiten.
    public class KundeDetailsViewModel
    {
        public Kunde Kunde { get; init; } = new();
        public IReadOnlyList<KundeAufgabeZeileViewModel> Aufgaben { get; init; } = [];
        public int ErfassteMinutenGesamt { get; init; }
        public DateTime? LetzteAktivitaet { get; init; }
    }

    public class KundeAufgabeZeileViewModel
    {
        public int AufgabeId { get; init; }
        public string Titel { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public DateTime? Faelligkeitsdatum { get; init; }
    }
}
