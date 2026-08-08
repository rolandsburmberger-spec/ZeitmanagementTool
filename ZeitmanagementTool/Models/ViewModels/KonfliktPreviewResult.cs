namespace ZeitmanagementTool.Models.ViewModels;

public class KonfliktPreviewResult
{
    public bool HatKonflikt { get; set; }
    public bool IstSpeichernErlaubt { get; set; } = true;
    public string? Fehlermeldung { get; set; }

    public List<KonfliktEintrag> Kuerzungen { get; set; } = new();
    public List<KonfliktEintrag> Loeschungen { get; set; } = new();
}

public class KonfliktEintrag
{
    public int ZeiterfassungId { get; set; }
    public string AufgabeTitel { get; set; } = string.Empty;
    public DateTime UrspruenglichVon { get; set; }
    public DateTime UrspruenglichBis { get; set; }
    public int UrspruenglichDauerMinuten { get; set; }

    public DateTime? NeuVon { get; set; }
    public DateTime? NeuBis { get; set; }
    public int? NeuDauerMinuten { get; set; }

    public string BeschreibungFuerPrompt { get; set; } = string.Empty;
}
