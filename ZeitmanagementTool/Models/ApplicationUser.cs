using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace ZeitmanagementTool.Models
{
    // Identity-Benutzer mit projektspezifischen Stammdaten.
    public class ApplicationUser : IdentityUser // Erbt von IdentityUser, um die Standardfelder wie Id, UserName, Email, PasswordHash, etc. zu erhalten. Diese Klasse wird in IdentityDbContext<ApplicationUser> verwendet, um die Benutzerverwaltung zu integrieren.
    {
        // Erweiterung der IdentityUser-Klasse um zusätzliche Felder für Vorname, Nachname, Aktiv-Status, KernzeitStart, KernzeitEnde, StandardPauseMinuten und die Wochenarbeitstage. Diese Felder sind für die Benutzerverwaltung, Tagesberichte und Anzeige in der UI relevant.
        [Required]
        [StringLength(100)]
        public string Vorname { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string Nachname { get; set; } = string.Empty;

        public bool Aktiv { get; set; } = true;

        public TimeSpan KernzeitStart { get; set; } = new(8, 0, 0);
        public TimeSpan KernzeitEnde { get; set; } = new(16, 30, 0);
        public int StandardPauseMinuten { get; set; } = 30;

        public bool ArbeitetMontag { get; set; } = true;
        public bool ArbeitetDienstag { get; set; } = true;
        public bool ArbeitetMittwoch { get; set; } = true;
        public bool ArbeitetDonnerstag { get; set; } = true;
        public bool ArbeitetFreitag { get; set; } = true;
        public bool ArbeitetSamstag { get; set; }
        public bool ArbeitetSonntag { get; set; }

        // Für UI-Listen und Anzeigen.
        public string VollstaendigerName => $"{Vorname} {Nachname}".Trim();
    }
}
