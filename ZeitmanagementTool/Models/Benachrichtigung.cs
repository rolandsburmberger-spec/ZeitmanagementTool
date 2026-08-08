using System.ComponentModel.DataAnnotations;

namespace ZeitmanagementTool.Models
{
    public class Benachrichtigung
    {
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string Titel { get; set; } = string.Empty;

        [Required]
        [StringLength(2000)]
        public string Nachricht { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string Typ { get; set; } = string.Empty;

        [Required]
        public string EmpfaengerBenutzerId { get; set; } = string.Empty;
        public ApplicationUser? EmpfaengerBenutzer { get; set; }

        [StringLength(50)]
        public string? EmpfaengerRolle { get; set; }

        public int? AufgabeId { get; set; }
        public Aufgabe? Aufgabe { get; set; }

        public int? KommentarId { get; set; }
        public Kommentar? Kommentar { get; set; }

        public int? KundeId { get; set; }
        public Kunde? Kunde { get; set; }

        [StringLength(500)]
        public string? LinkUrl { get; set; }

        public DateTime ErstelltAm { get; set; } = DateTime.UtcNow;
        public bool Gelesen { get; set; }
        public DateTime? GelesenAm { get; set; }

        [StringLength(200)]
        public string? EreignisSchluessel { get; set; }
    }
}
