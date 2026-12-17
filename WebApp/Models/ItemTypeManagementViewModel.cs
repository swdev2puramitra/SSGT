using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace WebApp.Models;

public sealed class ItemTypeManagementViewModel
{
    public int? EditId { get; set; }

    [Required(ErrorMessage = "Enter an item type.")]
    [StringLength(50, ErrorMessage = "Item type cannot exceed 50 characters.")]
    [Display(Name = "Item Type")]
    public string TypeName { get; set; } = string.Empty;

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public string? Search { get; set; }

    public string? Message { get; set; }

    public bool IsSuccess { get; set; }

    [ValidateNever]
    public IReadOnlyList<ItemTypeManagementRowViewModel> ItemTypes { get; set; } =
        Array.Empty<ItemTypeManagementRowViewModel>();
}

public sealed class ItemTypeManagementRowViewModel
{
    public int Id { get; init; }

    public string TypeName { get; init; } = string.Empty;

    public bool IsActive { get; init; }
}
