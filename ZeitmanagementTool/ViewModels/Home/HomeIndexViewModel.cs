namespace ZeitmanagementTool.ViewModels.Home
{
    public class HomeIndexViewModel
    {
        public bool IstAdminOderManager { get; init; }
        public int OffeneAufgaben { get; init; }
        public int UeberfaelligeAufgaben { get; init; }
        public int ErfassteMinutenHeute { get; init; }
        public int ErfassteMinutenWoche { get; init; }
        public int? LetzteAufgabeId { get; init; }
        public string? LetzteAufgabeTitel { get; init; }
        public IReadOnlyList<HomeBenachrichtigungEintragViewModel> LetzteBenachrichtigungen { get; init; } = [];
    }

    public class HomeBenachrichtigungEintragViewModel
    {
        public int Id { get; init; }
        public string Titel { get; init; } = string.Empty;
        public string Nachricht { get; init; } = string.Empty;
        public string? LinkUrl { get; init; }
        public DateTime ErstelltAm { get; init; }
        public bool Gelesen { get; init; }
    }
}
