namespace ZeitmanagementTool.ViewModels.Benutzerverwaltung
{
    public class BenutzerIndexViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Vorname { get; set; } = string.Empty;
        public string Nachname { get; set; } = string.Empty;
        public bool Aktiv { get; set; }
        public string Rolle { get; set; } = string.Empty;
    }
}
