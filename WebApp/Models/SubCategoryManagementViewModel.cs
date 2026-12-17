using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace WebApp.Models;

public sealed class SubCategoryManagementViewModel
{
    public int? EditId { get; set; }

    [Required(ErrorMessage = "Enter a subcategory name.")]
    [StringLength(50, ErrorMessage = "Subcategory name cannot exceed 50 characters.")]
    [Display(Name = "Subcategory Name")]
    public string SubCategoryName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Select a category.")]
    [Range(1, int.MaxValue, ErrorMessage = "Select a category.")]
    [Display(Name = "Category")]
    public int? CategoryId { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public string? Search { get; set; }

    public string? Message { get; set; }

    public bool IsSuccess { get; set; }

    [ValidateNever]
    public IReadOnlyList<SubCategoryManagementRowViewModel> SubCategories { get; set; } =
        Array.Empty<SubCategoryManagementRowViewModel>();

    [ValidateNever]
    public IReadOnlyList<CategoryOptionViewModel> Categories { get; set; } =
        Array.Empty<CategoryOptionViewModel>();
}

public sealed class SubCategoryManagementRowViewModel
{
    public int Id { get; init; }

    public string SubCategoryName { get; init; } = string.Empty;

    public int? CategoryId { get; init; }

    public string CategoryName { get; init; } = string.Empty;

    public bool IsActive { get; init; }
}

public sealed class CategoryOptionViewModel
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public bool IsActive { get; init; }
}
