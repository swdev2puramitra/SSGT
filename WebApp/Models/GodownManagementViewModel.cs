using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace WebApp.Models;

public sealed class GodownManagementViewModel
{
    public int? EditId { get; set; }

    [Required(ErrorMessage = "Enter a godown name.")]
    [StringLength(50, ErrorMessage = "Godown name cannot exceed 50 characters.")]
    [Display(Name = "Godown Name")]
    public string GodownDescription { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a godown address.")]
    [StringLength(250, ErrorMessage = "Address cannot exceed 250 characters.")]
    [Display(Name = "Address")]
    public string Address { get; set; } = string.Empty;

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public string? Search { get; set; }
    public string? Message { get; set; }
    public bool IsSuccess { get; set; }

    [ValidateNever]
    public IReadOnlyList<GodownManagementRowViewModel> Godowns { get; set; } = Array.Empty<GodownManagementRowViewModel>();
}

public sealed class GodownManagementRowViewModel
{
    public int Id { get; init; }
    public string GodownDescription { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public bool IsActive { get; init; }
}
