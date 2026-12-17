namespace WebApp.Models;

public sealed class UserAdministrationPageViewModel
{
    public IReadOnlyList<UserAdministrationRoleDto> Roles { get; init; } = Array.Empty<UserAdministrationRoleDto>();
}

public sealed class UserAdministrationRoleDto
{
    public int RoleId { get; init; }

    public string RoleName { get; init; } = string.Empty;
}

public sealed class UserAdministrationRowDto
{
    public int UserId { get; init; }

    public string UserName { get; init; } = string.Empty;

    public string ContactNo { get; init; } = string.Empty;

    public int RoleId { get; init; }

    public string RoleName { get; init; } = string.Empty;

    public bool IsActive { get; init; }
}

public sealed class SaveManagedUserRequest
{
    public int? UserId { get; init; }

    public string? UserName { get; init; }

    public string? ContactNo { get; init; }

    public int RoleId { get; init; }

    public bool IsActive { get; init; }

    // These values are the SHA-256 client digest posted by the login form.
    public string? Password { get; init; }

    public string? ConfirmPassword { get; init; }
}
