using System.ComponentModel.DataAnnotations;

namespace ZeitmanagementTool.Models
{
    // Stammdatenobjekt für Kunden, wird u. a. in Aufgaben und Tagesbericht-Einträgen referenziert.
    public class Kunde
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Bitte geben Sie einen Kundennamen ein.")]
        [StringLength(100, ErrorMessage = "Der Name darf maximal 100 Zeichen lang sein.")]
        [RegularExpression(@".*\S.*", ErrorMessage = "Bitte geben Sie einen gültigen Kundennamen ein.")]
        public string Name { get; set; } = string.Empty;

        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }

        public ICollection<Aufgabe> Aufgaben { get; set; } = new List<Aufgabe>();
    }
}
