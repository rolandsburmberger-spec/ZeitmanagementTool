namespace ZeitmanagementTool.Models
{
    // Legacy-Rollenobjekt für zugehörige Legacy-Benutzer.
    public class Rolle
    {
        public int RolleId { get; set; }
        public string Rollenname { get; set; } = string.Empty;

        public ICollection<Benutzer> Benutzer { get; set; } = new List<Benutzer>();
    }
}
