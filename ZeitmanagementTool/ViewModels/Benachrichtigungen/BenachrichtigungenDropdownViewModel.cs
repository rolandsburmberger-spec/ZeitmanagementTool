using ZeitmanagementTool.Models;

namespace ZeitmanagementTool.ViewModels.Benachrichtigungen
{
    public class BenachrichtigungenDropdownViewModel
    {
        public int UngelesenAnzahl { get; init; }
        public IReadOnlyList<Benachrichtigung> Eintraege { get; init; } = [];
    }
}
