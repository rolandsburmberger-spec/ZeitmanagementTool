using ZeitmanagementTool.Models;

namespace ZeitmanagementTool.Services
{
    public interface INotificationService
    {
        Task NotifyUsersAsync(IEnumerable<string> userIds, NotificationCreateRequest request, CancellationToken cancellationToken = default);
        Task NotifyRolesAsync(IEnumerable<string> roles, NotificationCreateRequest request, CancellationToken cancellationToken = default);
        Task NotifyTaskCreatorAndAdminsAsync(string? taskCreatorId, NotificationCreateRequest request, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<Benachrichtigung>> GetLatestForUserAsync(string userId, int count, CancellationToken cancellationToken = default);
        Task<Benachrichtigung?> GetByIdForUserAsync(int id, string userId, CancellationToken cancellationToken = default);
        Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken = default);
        Task<bool> MarkAsReadAsync(int id, string userId, CancellationToken cancellationToken = default);
        Task<bool> DeleteAsync(int id, string userId, CancellationToken cancellationToken = default);
        Task MarkAllAsReadAsync(string userId, CancellationToken cancellationToken = default);
    }

    public sealed class NotificationCreateRequest
    {
        public string Titel { get; init; } = string.Empty;
        public string Nachricht { get; init; } = string.Empty;
        public string Typ { get; init; } = string.Empty;
        public int? AufgabeId { get; init; }
        public int? KommentarId { get; init; }
        public int? KundeId { get; init; }
        public string? LinkUrl { get; init; }
        public string? EreignisSchluessel { get; init; }
    }
}
