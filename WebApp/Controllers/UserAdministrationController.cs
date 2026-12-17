using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.RegularExpressions;
using WebApp.Models;
using WebApp.Services;

namespace WebApp.Controllers;

[Authorize(Roles = "1")]
public sealed class UserAdministrationController : BaseController
{
    private static readonly Regex Sha256DigestPattern = new("\\A[0-9a-fA-F]{64}\\z", RegexOptions.Compiled);

    private readonly SsgtContext _context;
    private readonly IErrorLogService _errorLogService;
    private readonly IPasswordHasher<FwUserDetail> _passwordHasher = new PasswordHasher<FwUserDetail>();

    public UserAdministrationController(SsgtContext context, IErrorLogService errorLogService)
    {
        _context = context;
        _errorLogService = errorLogService;
    }

    [HttpGet]
    public async Task<IActionResult> ManageUsers(CancellationToken cancellationToken)
    {
        LoadMenusFromSession();
        var roles = await _context.FwRoles
            .AsNoTracking()
            .Where(role => role.RoleId > 1)
            .OrderBy(role => role.RoleName)
            .Select(role => new UserAdministrationRoleDto
            {
                RoleId = role.RoleId,
                RoleName = role.RoleName ?? string.Empty
            })
            .ToListAsync(cancellationToken);

        return View(new UserAdministrationPageViewModel { Roles = roles });
    }

    [HttpGet]
    public async Task<IActionResult> GetUsers(CancellationToken cancellationToken)
    {
        var users = await (from user in _context.FwUserDetails.AsNoTracking()
                           join role in _context.FwRoles.AsNoTracking()
                               on user.RoleId equals role.RoleId
                           where user.RoleId > 1
                           orderby user.UserId
                           select new UserAdministrationRowDto
                           {
                               UserId = user.UserId,
                               UserName = user.UserName,
                               ContactNo = user.ContactNo.HasValue ? user.ContactNo.Value.ToString() : string.Empty,
                               RoleId = user.RoleId ?? 0,
                               RoleName = role.RoleName ?? string.Empty,
                               IsActive = user.IsActive == true
                           })
            .ToListAsync(cancellationToken);

        return Json(users);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([FromBody] SaveManagedUserRequest request, CancellationToken cancellationToken)
    {
        if (request == null)
            return BadRequest(new { success = false, message = "Invalid user details." });

        var userName = request.UserName?.Trim();
        var contact = request.ContactNo?.Trim();
        if (string.IsNullOrWhiteSpace(userName) || userName.Length > 50)
            return BadRequest(new { success = false, message = "Enter a user name of 50 characters or fewer." });
        if (string.IsNullOrWhiteSpace(contact) || contact.Length > 15 || !contact.All(char.IsDigit) ||
            !long.TryParse(contact, out var contactNo))
            return BadRequest(new { success = false, message = "Enter a valid numeric contact number." });
        if (request.RoleId <= 1 || !await _context.FwRoles.AnyAsync(role => role.RoleId == request.RoleId && role.RoleId > 1, cancellationToken))
            return BadRequest(new { success = false, message = "Select a valid role." });

        var passwordDigest = request.Password?.Trim();
        var confirmationDigest = request.ConfirmPassword?.Trim();
        if (request.UserId is null && string.IsNullOrWhiteSpace(passwordDigest))
            return BadRequest(new { success = false, message = "Enter a password for the new user." });
        if (!string.IsNullOrEmpty(passwordDigest) && !string.Equals(passwordDigest, confirmationDigest, StringComparison.Ordinal))
            return BadRequest(new { success = false, message = "Password and re-type password do not match." });
        if (!string.IsNullOrEmpty(passwordDigest) && !Sha256DigestPattern.IsMatch(passwordDigest))
            return BadRequest(new { success = false, message = "Password could not be processed. Refresh the page and try again." });

        FwUserDetail? user;
        if (request.UserId is > 0)
        {
            user = await _context.FwUserDetails
                .FirstOrDefaultAsync(row => row.UserId == request.UserId.Value && row.RoleId > 1, cancellationToken);
            if (user == null)
                return NotFound(new { success = false, message = "User not found." });
        }
        else
        {
            if (!int.TryParse(User.FindFirstValue("UserId"), out var createdBy) || createdBy <= 0)
                return BadRequest(new { success = false, message = "Unable to identify the signed-in administrator." });

            user = new FwUserDetail
            {
                CreatedBy = createdBy,
                CreatedDate = DateTime.Now
            };
            _context.FwUserDetails.Add(user);
        }

        user.UserName = userName;
        user.ContactNo = contactNo;
        user.RoleId = request.RoleId;
        user.IsActive = request.IsActive;
        if (!string.IsNullOrEmpty(passwordDigest))
        {
            user.UserPassword = passwordDigest;
            user.PasswordHash = _passwordHasher.HashPassword(user, passwordDigest);
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return Json(new { success = true, message = "User saved successfully." });
        }
        catch (DbUpdateException ex)
        {
            await _errorLogService.LogErrorAsync(User.FindFirstValue("UserId") ?? "Unknown", "UserAdministrationController.Save", $"UserId={request.UserId}", ex);
            return Conflict(new { success = false, message = "Unable to save the user. The user name may already be in use." });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete([FromBody] int userId, CancellationToken cancellationToken)
    {
        if (userId <= 0)
            return BadRequest(new { success = false, message = "This user cannot be deleted." });
        if (int.TryParse(User.FindFirstValue("UserId"), out var currentUserId) && currentUserId == userId)
            return BadRequest(new { success = false, message = "You cannot delete your own account." });

        var user = await _context.FwUserDetails.FirstOrDefaultAsync(row => row.UserId == userId && row.RoleId > 1, cancellationToken);
        if (user == null)
            return NotFound(new { success = false, message = "User not found." });

        _context.FwUserDetails.Remove(user);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return Json(new { success = true, message = "User deleted successfully." });
        }
        catch (DbUpdateException ex)
        {
            _context.Entry(user).State = EntityState.Unchanged;
            await _errorLogService.LogErrorAsync(User.FindFirstValue("UserId") ?? "Unknown", "UserAdministrationController.Delete", $"UserId={userId}", ex);
            return Conflict(new { success = false, message = "This user is referenced by existing records and cannot be deleted. Set the user inactive instead." });
        }
    }
}
