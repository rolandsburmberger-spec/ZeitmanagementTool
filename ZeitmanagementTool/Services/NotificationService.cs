using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Constants;
using ZeitmanagementTool.Data;
using ZeitmanagementTool.Hubs;
using ZeitmanagementTool.Models;

namespace ZeitmanagementTool.Services
{
    public class NotificationService : INotificationService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IHubContext<BenachrichtigungHub> _hubContext;

        public NotificationService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IHubContext<BenachrichtigungHub> hubContext)
        {
            _context = context;
            _userManager = userManager;
            _hubContext = hubContext;
        }

        public async Task NotifyUsersAsync(IEnumerable<string> userIds, NotificationCreateRequest request, CancellationToken cancellationToken = default)
        {
            var targetIds = userIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (targetIds.Count == 0)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(request.EreignisSchluessel))
            {
                var existingTargetIds = await _context.Benachrichtigungen
                    .Where(n => n.EreignisSchluessel == request.EreignisSchluessel && targetIds.Contains(n.EmpfaengerBenutzerId))
                    .Select(n => n.EmpfaengerBenutzerId)
                    .Distinct()
                    .ToListAsync(cancellationToken);

                targetIds = targetIds.Except(existingTargetIds, StringComparer.Ordinal).ToList();
            }

            if (targetIds.Count == 0)
            {
                return;
            }

            var notifications = targetIds.Select(userId => new Benachrichtigung
            {
                EmpfaengerBenutzerId = userId,
                Titel = request.Titel,
                Nachricht = request.Nachricht,
                Typ = request.Typ,
                AufgabeId = request.AufgabeId,
                KommentarId = request.KommentarId,
                KundeId = request.KundeId,
                LinkUrl = request.LinkUrl,
                EreignisSchluessel = request.EreignisSchluessel,
                ErstelltAm = DateTime.UtcNow
            }).ToList();

            _context.Benachrichtigungen.AddRange(notifications);
            await _context.SaveChangesAsync(cancellationToken);

            foreach (var notification in notifications)
            {
                await _hubContext.Clients.User(notification.EmpfaengerBenutzerId)
                    .SendAsync("notification-received", new
                    {
                        id = notification.Id,
                        title = notification.Titel,
                        message = notification.Nachricht,
                        type = notification.Typ,
                        createdAt = notification.ErstelltAm,
                        linkUrl = notification.LinkUrl
                    }, cancellationToken);
            }
        }

        public async Task NotifyRolesAsync(IEnumerable<string> roles, NotificationCreateRequest request, CancellationToken cancellationToken = default)
        {
            var roleSet = roles
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (roleSet.Count == 0)
            {
                return;
            }

            var users = await _userManager.Users
                .Where(u => u.Aktiv)
                .ToListAsync(cancellationToken);

            var targetUserIds = new List<string>();
            foreach (var user in users)
            {
                var userRoles = await _userManager.GetRolesAsync(user);
                if (userRoles.Any(r => roleSet.Contains(r, StringComparer.OrdinalIgnoreCase)))
                {
                    targetUserIds.Add(user.Id);
                }
            }

            await NotifyUsersAsync(targetUserIds, request, cancellationToken);
        }

        // Benachrichtigt den Ersteller der Aufgabe (sofern aktiv) sowie alle aktiven Admins.
        // Andere Manager (die die Aufgabe nicht erstellt haben) werden bewusst NICHT benachrichtigt,
        // damit Manager nur Updates zu eigenen Aufgaben erhalten.
        public async Task NotifyTaskCreatorAndAdminsAsync(string? taskCreatorId, NotificationCreateRequest request, CancellationToken cancellationToken = default)
        {
            var activeUsers = await _userManager.Users
                .Where(u => u.Aktiv)
                .ToListAsync(cancellationToken);

            var targetUserIds = new List<string>();

            foreach (var user in activeUsers)
            {
                var userRoles = await _userManager.GetRolesAsync(user);
                if (userRoles.Contains(RoleNames.Admin, StringComparer.OrdinalIgnoreCase))
                {
                    targetUserIds.Add(user.Id);
                }
            }

            if (!string.IsNullOrWhiteSpace(taskCreatorId)
                && activeUsers.Any(u => string.Equals(u.Id, taskCreatorId, StringComparison.Ordinal)))
            {
                targetUserIds.Add(taskCreatorId);
            }

            await NotifyUsersAsync(targetUserIds, request, cancellationToken);
        }

        public async Task<IReadOnlyList<Benachrichtigung>> GetLatestForUserAsync(string userId, int count, CancellationToken cancellationToken = default)
        {
            return await _context.Benachrichtigungen
                .Where(n => n.EmpfaengerBenutzerId == userId)
                .OrderByDescending(n => n.ErstelltAm)
                .Take(Math.Max(1, count))
                .ToListAsync(cancellationToken);
        }

        public async Task<Benachrichtigung?> GetByIdForUserAsync(int id, string userId, CancellationToken cancellationToken = default)
        {
            return await _context.Benachrichtigungen
                .FirstOrDefaultAsync(n => n.Id == id && n.EmpfaengerBenutzerId == userId, cancellationToken);
        }

        public async Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken = default)
        {
            return await _context.Benachrichtigungen
                .CountAsync(n => n.EmpfaengerBenutzerId == userId && !n.Gelesen, cancellationToken);
        }

        public async Task<bool> MarkAsReadAsync(int id, string userId, CancellationToken cancellationToken = default)
        {
            var row = await _context.Benachrichtigungen
                .FirstOrDefaultAsync(n => n.Id == id && n.EmpfaengerBenutzerId == userId, cancellationToken);

            if (row == null)
            {
                return false;
            }

            if (!row.Gelesen)
            {
                row.Gelesen = true;
                row.GelesenAm = DateTime.UtcNow;
                await _context.SaveChangesAsync(cancellationToken);
            }

            return true;
        }

        public async Task<bool> DeleteAsync(int id, string userId, CancellationToken cancellationToken = default)
        {
            var row = await _context.Benachrichtigungen
                .FirstOrDefaultAsync(n => n.Id == id && n.EmpfaengerBenutzerId == userId, cancellationToken);

            if (row == null)
            {
                return false;
            }

            _context.Benachrichtigungen.Remove(row);
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        public async Task MarkAllAsReadAsync(string userId, CancellationToken cancellationToken = default)
        {
            var rows = await _context.Benachrichtigungen
                .Where(n => n.EmpfaengerBenutzerId == userId && !n.Gelesen)
                .ToListAsync(cancellationToken);

            if (rows.Count == 0)
            {
                return;
            }

            foreach (var row in rows)
            {
                row.Gelesen = true;
                row.GelesenAm = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
