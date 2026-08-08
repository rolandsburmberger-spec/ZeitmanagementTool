using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ZeitmanagementTool.Models;
using ZeitmanagementTool.Services;
using ZeitmanagementTool.ViewModels.Benachrichtigungen;

namespace ZeitmanagementTool.Controllers
{
    [Authorize]
    public class BenachrichtigungenController : Controller
    {
        private readonly INotificationService _notificationService;
        private readonly UserManager<ApplicationUser> _userManager;

        public BenachrichtigungenController(
            INotificationService notificationService,
            UserManager<ApplicationUser> userManager)
        {
            _notificationService = notificationService;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Dropdown()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return PartialView("~/Views/Shared/_BenachrichtigungenDropdown.cshtml", new BenachrichtigungenDropdownViewModel());
            }

            var model = new BenachrichtigungenDropdownViewModel
            {
                UngelesenAnzahl = await _notificationService.GetUnreadCountAsync(userId),
                Eintraege = await _notificationService.GetLatestForUserAsync(userId, 15)
            };

            return PartialView("~/Views/Shared/_BenachrichtigungenDropdown.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var ok = await _notificationService.MarkAsReadAsync(id, userId);
            if (!ok)
            {
                return NotFound();
            }

            var redirectUrl = Request.Headers.Referer.ToString();
            return string.IsNullOrWhiteSpace(redirectUrl)
                ? RedirectToAction("Index", "Home")
                : Redirect(redirectUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllAsRead()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            await _notificationService.MarkAllAsReadAsync(userId);
            var redirectUrl = Request.Headers.Referer.ToString();
            return string.IsNullOrWhiteSpace(redirectUrl)
                ? RedirectToAction("Index", "Home")
                : Redirect(redirectUrl);
        }

        [HttpGet]
        public async Task<IActionResult> Open(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var notification = await _notificationService.GetByIdForUserAsync(id, userId);
            if (notification == null)
            {
                return NotFound();
            }

            await _notificationService.MarkAsReadAsync(id, userId);

            if (!string.IsNullOrWhiteSpace(notification.LinkUrl) && Url.IsLocalUrl(notification.LinkUrl))
            {
                return Redirect(notification.LinkUrl);
            }

            return RedirectToAction("Index", "Home");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var ok = await _notificationService.DeleteAsync(id, userId);
            if (!ok)
            {
                return NotFound();
            }

            var redirectUrl = Request.Headers.Referer.ToString();
            return string.IsNullOrWhiteSpace(redirectUrl)
                ? RedirectToAction("Index", "Home")
                : Redirect(redirectUrl);
        }
    }
}
