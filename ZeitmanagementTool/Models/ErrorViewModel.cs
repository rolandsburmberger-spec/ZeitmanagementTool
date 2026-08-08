namespace ZeitmanagementTool.Models
{
    // ViewModel für die Fehlerseite, enthält die RequestId, um die Fehlersuche zu erleichtern. Die ShowRequestId-Eigenschaft gibt an, ob die RequestId angezeigt werden soll, basierend darauf, ob sie nicht null oder leer ist.
    public class ErrorViewModel
    {
        public string? RequestId { get; set; }

        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
    }
}
