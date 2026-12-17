using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace WebApp.Models;

public sealed class CategoryManagementViewModel
{
    public int? EditId { get; set; }

    [Required(ErrorMessage = "Enter a category name.")]
    [StringLength(50, ErrorMessage = "Category name cannot exceed 50 characters.")]
    [Display(Name = "Category Name")]
    public string CategoryName { get; set; } = string.Empty;

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public string? Search { get; set; }

    public string? Message { get; set; }

    public bool IsSuccess { get; set; }

    [ValidateNever]
    public IReadOnlyList<CategoryManagementRowViewModel> Categories { get; set; } =
        Array.Empty<CategoryManagementRowViewModel>();
}

public sealed class CategoryManagementRowViewModel
{
    public int Id { get; init; }

    public string CategoryName { get; init; } = string.Empty;

    public bool IsActive { get; init; }
}
