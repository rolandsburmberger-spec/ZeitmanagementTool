namespace ZeitmanagementTool.ViewModels
{
    public class AktiveZeiterfassungViewModel
    {
        public int ZeiterfassungId { get; init; }
        public int AufgabeId { get; init; }
        public string AufgabeTitel { get; init; } = string.Empty;
        public bool IstPausiert { get; init; }
        public bool IstUnterbrochen { get; init; }
        // Netto-Arbeitssekunden zum Zeitpunkt des Server-Renders (korrekt mit lokaler Zeit berechnet).
        public int NettoSekunden { get; init; }
        // Server-Renderzeit als UTC – damit das JS den Zeitversatz seit dem Render korrekt aufaddieren kann.
        public DateTime RenderZeitUtc { get; init; }
        // Zeitpunkt, ab dem die aktuelle Pause läuft (nur bei IstPausiert).
        public DateTime? PauseGestartetAm { get; init; }
        // Sekunden, die die Unterbrechung zum Render-Zeitpunkt bereits läuft (nur bei IstUnterbrochen).
        public int UnterbrechungSekunden { get; init; }
        // Sekunden, die die aktuelle Pause zum Render-Zeitpunkt bereits läuft (nur bei IstPausiert).
        public int PauseSekunden { get; init; }
    }
}

