namespace ZeitmanagementTool.Models
{
    // Legacy-Benutzerobjekt (neben Identity vorhanden, z. B. für ältere Relationen).
    public class Benutzer
    {
        public int BenutzerId { get; set; }
        public string Vorname { get; set; } = string.Empty;
        public string Nachname { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PasswortHash { get; set; } = string.Empty;
        public bool Aktiv { get; set; } = true;

        public int RolleId { get; set; }
        public Rolle? Rolle { get; set; }

        public ICollection<Aufgabe> ZugewieseneAufgaben { get; set; } = new List<Aufgabe>();
    }
}
