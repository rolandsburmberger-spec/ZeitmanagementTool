using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using ZeitmanagementTool.Constants;

namespace ZeitmanagementTool.Hubs
{
    [Authorize]
    public class BenachrichtigungHub : Hub
    {
        public override async Task OnConnectedAsync()
        {
            if (Context.User?.IsInRole(RoleNames.Admin) == true)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, RoleNames.Admin);
            }

            if (Context.User?.IsInRole(RoleNames.Manager) == true)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, RoleNames.Manager);
            }

            if (Context.User?.IsInRole(RoleNames.Employee) == true)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, RoleNames.Employee);
            }

            await base.OnConnectedAsync();
        }
    }
}
