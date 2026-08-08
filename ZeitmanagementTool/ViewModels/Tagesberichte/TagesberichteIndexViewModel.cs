using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ZeitmanagementTool.ViewModels.Tagesberichte
{
    public class TagesberichteIndexViewModel
    {
        public string ActiveTab { get; init; } = "open";
        public bool ShowUserColumn { get; init; }
        public IReadOnlyList<TagesberichtIndexRowViewModel> Berichte { get; init; } = [];
        public IReadOnlyList<ZeitsummenZeileViewModel> Wochensummen { get; init; } = [];
        public IReadOnlyList<ZeitsummenZeileViewModel> Monatssummen { get; init; } = [];

        public DateTime CalendarMonth { get; init; }
        public string CalendarMonthLabel { get; init; } = string.Empty;
        public IReadOnlyList<TagesberichtKalenderTagViewModel> CalendarDays { get; init; } = [];
        public IReadOnlyList<OffenerBerichtstagViewModel> OffeneTage { get; init; } = [];
        public TagesberichtArbeitsprofilViewModel Arbeitsprofil { get; init; } = new();

        public string? SelectedMitarbeiterId { get; init; }
        public IReadOnlyList<SelectListItem> MitarbeiterFilterOptionen { get; init; } = [];
    }

    public class TagesberichtArbeitsprofilViewModel
    {
        public TimeSpan KernzeitStart { get; set; } = new(8, 0, 0);

        public TimeSpan KernzeitEnde { get; set; } = new(16, 30, 0);

        [Range(30, 720, ErrorMessage = "Die Pause muss zwischen 30 und 720 Minuten liegen.")]
        public int PauseMinuten { get; set; } = 30;

        public bool ArbeitetMontag { get; set; } = true;
        public bool ArbeitetDienstag { get; set; } = true;
        public bool ArbeitetMittwoch { get; set; } = true;
        public bool ArbeitetDonnerstag { get; set; } = true;
        public bool ArbeitetFreitag { get; set; } = true;
        public bool ArbeitetSamstag { get; set; }
        public bool ArbeitetSonntag { get; set; }
    }

    public class TagesberichtKalenderTagViewModel
    {
        public DateTime Date { get; init; }
        public bool IsCurrentMonth { get; init; }
        public bool IsToday { get; init; }
        public bool IsFuture { get; init; }
        public bool IsRelevant { get; init; }
        public bool HasReport { get; init; }
        public bool IsOpen { get; init; }
        public bool HasWarning { get; init; }
        public int? ReportId { get; init; }
    }

    public class OffenerBerichtstagViewModel
    {
        public DateTime Date { get; init; }
        public string DayName { get; init; } = string.Empty;
        public bool HasReport { get; init; }
        public int? ReportId { get; init; }
        public string Reason { get; init; } = string.Empty;
    }

    public class TagesberichtIndexRowViewModel
    {
        public int Id { get; init; }
        public DateTime Datum { get; init; }
        public string Tag { get; init; } = string.Empty;
        public string Zeit { get; init; } = "-";
        public string Pause { get; init; } = "00:00";
        public string Rest { get; init; } = "00:00";
        public string Stunden { get; init; } = "00:00";
        public string Name { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
    }

    public class ZeitsummenZeileViewModel
    {
        public string Label { get; init; } = string.Empty;
        public string Stunden { get; init; } = "0 Min.";
        public string Soll { get; init; } = "0 Min.";
        public string Saldo { get; init; } = "0 Min.";
        public int BerichteAnzahl { get; init; }
    }
}
