namespace ZeitmanagementTool.ViewModels.Aufgaben
{
    public class AufgabenEmployeeUebersichtViewModel
    {
        public IReadOnlyList<AufgabenStatusGruppeViewModel> Gruppen { get; init; } = [];
    }

    public class AufgabenStatusGruppeViewModel
    {
        public string Status { get; init; } = string.Empty;
        public IReadOnlyList<AufgabenKarteViewModel> Aufgaben { get; init; } = [];
    }

    public class AufgabenKarteViewModel
    {
        public int AufgabeId { get; init; }
        public string Titel { get; init; } = string.Empty;
        public string BeschreibungKurz { get; init; } = string.Empty;
        public string Prioritaet { get; init; } = string.Empty;
        public DateTime? Faelligkeitsdatum { get; init; }
    }
}
