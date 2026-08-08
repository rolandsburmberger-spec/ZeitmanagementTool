namespace ZeitmanagementTool.ViewModels.Benutzerverwaltung
{
    public class BenutzerDetailsViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string VollstaendigerName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool Aktiv { get; set; }
        public IReadOnlyCollection<string> Rollen { get; set; } = [];
    }
}
