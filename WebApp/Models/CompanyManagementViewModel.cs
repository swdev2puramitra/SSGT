using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace WebApp.Models;

public sealed class CompanyManagementViewModel
{
    public int? EditId { get; set; }

    [Required(ErrorMessage = "Enter a company name.")]
    [StringLength(50, ErrorMessage = "Company name cannot exceed 50 characters.")]
    [Display(Name = "Company Name")]
    public string CompanyName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the semi-wholesale margin.")]
    [Range(typeof(decimal), "0.01", "100.00", ErrorMessage = "Semi-wholesale margin must be greater than 0 and no more than 100.")]
    [Display(Name = "Semi-Wholesale Margin (%)")]
    public decimal? SemiWholeSale { get; set; }

    [Required(ErrorMessage = "Enter the retail margin.")]
    [Range(typeof(decimal), "0.01", "100.00", ErrorMessage = "Retail margin must be greater than 0 and no more than 100.")]
    [Display(Name = "Retail Margin (%)")]
    public decimal? Retail { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public string? Search { get; set; }
    public string? Message { get; set; }
    public bool IsSuccess { get; set; }

    [ValidateNever]
    public IReadOnlyList<CompanyManagementRowViewModel> Companies { get; set; } = Array.Empty<CompanyManagementRowViewModel>();
}

public sealed class CompanyManagementRowViewModel
{
    public int Id { get; init; }
    public string CompanyName { get; init; } = string.Empty;
    public decimal SemiWholeSale { get; init; }
    public decimal Retail { get; init; }
    public bool IsActive { get; init; }
}
