using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WebApp.Models;
using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using WebApp.Helpers;
using WebApp.Services;

namespace WebApp.Controllers;

[Authorize]
public sealed class MastersController : BaseController
{
    private const int MaximumPageSize = 100;
    private const decimal MaximumPrice = 99_999_999.99m;
    private readonly SsgtContext _context;
    private readonly IErrorLogService _errorLogService;

    public MastersController(SsgtContext context, IErrorLogService errorLogService)
    {
        _context = context;
        _errorLogService = errorLogService;
    }

    [HttpGet]
    public async Task<IActionResult> Company(
        string? search = null,
        int? editId = null,
        string? message = null,
        bool success = false,
        CancellationToken cancellationToken = default)
    {
        LoadMenusFromSession();
        ViewBag.CanManageCompanies = User.FindFirstValue(ClaimTypes.Role) == "1";
        var searchTerm = search?.Trim() ?? string.Empty;
        var query = _context.FwMasterCompanyNames.AsNoTracking();
        if (searchTerm.Length > 0)
            query = query.Where(row => EF.Functions.Like(row.CompanyName, $"%{searchTerm}%"));

        var model = new CompanyManagementViewModel
        {
            Search = searchTerm,
            Message = message,
            IsSuccess = success,
            Companies = await query.OrderBy(row => row.CompanyName)
                .Select(row => new CompanyManagementRowViewModel
                {
                    Id = row.Id,
                    CompanyName = row.CompanyName,
                    SemiWholeSale = row.SemiWholeSale ?? 0,
                    Retail = row.Retail ?? 0,
                    IsActive = row.IsActive == true
                }).ToListAsync(cancellationToken)
        };

        if (editId is > 0)
        {
            var row = await _context.FwMasterCompanyNames.AsNoTracking()
                .Where(company => company.Id == editId.Value)
                .Select(company => new { company.Id, company.CompanyName, company.SemiWholeSale, company.Retail, company.IsActive })
                .FirstOrDefaultAsync(cancellationToken);
            if (row is not null)
            {
                model.EditId = row.Id;
                model.CompanyName = row.CompanyName;
                model.SemiWholeSale = row.SemiWholeSale ?? 0;
                model.Retail = row.Retail ?? 0;
                model.IsActive = row.IsActive == true;
            }
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCompany(CompanyManagementViewModel model, CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1") return Forbid();
        model.CompanyName = model.CompanyName?.Trim() ?? string.Empty;
        model.Search = model.Search?.Trim() ?? string.Empty;
        if (model.SemiWholeSale.HasValue && decimal.Round(model.SemiWholeSale.Value, 2) != model.SemiWholeSale.Value)
            ModelState.AddModelError(nameof(model.SemiWholeSale), "Enter no more than two decimal places.");
        if (model.Retail.HasValue && decimal.Round(model.Retail.Value, 2) != model.Retail.Value)
            ModelState.AddModelError(nameof(model.Retail), "Enter no more than two decimal places.");
        if (ModelState.IsValid && model.EditId.HasValue && !await _context.FwMasterCompanyNames.AsNoTracking().AnyAsync(row => row.Id == model.EditId.Value, cancellationToken))
            ModelState.AddModelError(nameof(model.EditId), "The selected company no longer exists.");

        if (!ModelState.IsValid)
        {
            model.Message = "Correct the highlighted fields and try again.";
            await PopulateCompanyRowsAsync(model, cancellationToken);
            ViewBag.CanManageCompanies = true;
            LoadMenusFromSession();
            return View("Company", model);
        }

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            var company = model.EditId.HasValue
                ? await _context.FwMasterCompanyNames.FirstOrDefaultAsync(row => row.Id == model.EditId.Value, cancellationToken)
                : null;
            if (model.EditId.HasValue && company is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                model.Message = "The selected company no longer exists.";
                await PopulateCompanyRowsAsync(model, cancellationToken);
                ViewBag.CanManageCompanies = true;
                LoadMenusFromSession();
                return View("Company", model);
            }

            var oldSemiWholeSale = company?.SemiWholeSale ?? 0m;
            var oldRetail = company?.Retail ?? 0m;
            var semiWholeSale = model.SemiWholeSale!.Value;
            var retail = model.Retail!.Value;
            var userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedUserId) ? parsedUserId : 0;
            if (company is null)
            {
                company = new FwMasterCompanyName
                {
                    CompanyName = model.CompanyName,
                    SemiWholeSale = semiWholeSale,
                    Retail = retail,
                    IsActive = model.IsActive,
                    CreatedBy = userId,
                    CreatedDate = DateTime.Now
                };
                _context.FwMasterCompanyNames.Add(company);
            }
            else
            {
                company.CompanyName = model.CompanyName;
                company.SemiWholeSale = semiWholeSale;
                company.Retail = retail;
                company.IsActive = model.IsActive;
            }

            await _context.SaveChangesAsync(cancellationToken);

            if (model.EditId.HasValue && (oldSemiWholeSale != semiWholeSale || oldRetail != retail))
            {
                await _context.FwMasterItems
                    .Where(item => item.CompanyId == model.EditId.Value)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(item => item.SemiWholeSalePrice,
                            item => item.WholeSalePrice + Math.Round(item.WholeSalePrice * semiWholeSale / 100m, 0))
                        .SetProperty(item => item.RetailPrice,
                            item => item.WholeSalePrice + Math.Round(item.WholeSalePrice * retail / 100m, 0)), cancellationToken);

                var companyItemIds = _context.FwMasterItems.AsNoTracking()
                    .Where(item => item.CompanyId == model.EditId.Value)
                    .Select(item => item.ItemId);
                await _context.FwMasterItemsConversions
                    .Where(conversion => companyItemIds.Contains(conversion.ItemId))
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(conversion => conversion.SemiWholeSale,
                            conversion => conversion.WholeSale + Math.Round(conversion.WholeSale * semiWholeSale / 100m, 0))
                        .SetProperty(conversion => conversion.Retail,
                            conversion => conversion.WholeSale + Math.Round(conversion.WholeSale * retail / 100m, 0)), cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return RedirectToAction(nameof(Company), new
            {
                search = model.Search,
                message = model.EditId.HasValue ? "Company updated successfully." : "Company saved successfully.",
                success = true
            });
        }
        catch (Exception)
        {
            model.Message = "The company could not be saved. Please try again.";
            await PopulateCompanyRowsAsync(model, cancellationToken);
            ViewBag.CanManageCompanies = true;
            LoadMenusFromSession();
            return View("Company", model);
        }
    }

    private async Task PopulateCompanyRowsAsync(CompanyManagementViewModel model, CancellationToken cancellationToken)
    {
        var searchTerm = model.Search?.Trim() ?? string.Empty;
        var query = _context.FwMasterCompanyNames.AsNoTracking();
        if (searchTerm.Length > 0)
            query = query.Where(row => EF.Functions.Like(row.CompanyName, $"%{searchTerm}%"));
        model.Companies = await query.OrderBy(row => row.CompanyName)
            .Select(row => new CompanyManagementRowViewModel
            {
                Id = row.Id,
                CompanyName = row.CompanyName,
                SemiWholeSale = row.SemiWholeSale ?? 0,
                Retail = row.Retail ?? 0,
                IsActive = row.IsActive == true
            }).ToListAsync(cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> Godown(
        string? search = null,
        int? editId = null,
        string? message = null,
        bool success = false,
        CancellationToken cancellationToken = default)
    {
        LoadMenusFromSession();
        ViewBag.CanManageGodowns = User.FindFirstValue(ClaimTypes.Role) == "1";
        var searchTerm = search?.Trim() ?? string.Empty;
        var query = _context.FwMasterGodowns.AsNoTracking();
        if (searchTerm.Length > 0)
            query = query.Where(row => EF.Functions.Like(row.GodownDescription, $"%{searchTerm}%") || EF.Functions.Like(row.Address, $"%{searchTerm}%"));

        var model = new GodownManagementViewModel
        {
            Search = searchTerm,
            Message = message,
            IsSuccess = success,
            Godowns = await query.OrderBy(row => row.GodownDescription)
                .Select(row => new GodownManagementRowViewModel
                {
                    Id = row.Id,
                    GodownDescription = row.GodownDescription,
                    Address = row.Address,
                    IsActive = row.IsActive == true
                }).ToListAsync(cancellationToken)
        };

        if (editId is > 0)
        {
            var row = await _context.FwMasterGodowns.AsNoTracking()
                .Where(godown => godown.Id == editId.Value)
                .Select(godown => new { godown.Id, godown.GodownDescription, godown.Address, godown.IsActive })
                .FirstOrDefaultAsync(cancellationToken);
            if (row is not null)
            {
                model.EditId = row.Id;
                model.GodownDescription = row.GodownDescription;
                model.Address = row.Address;
                model.IsActive = row.IsActive == true;
            }
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveGodown(GodownManagementViewModel model, CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1") return Forbid();
        model.GodownDescription = model.GodownDescription?.Trim() ?? string.Empty;
        model.Address = model.Address?.Trim() ?? string.Empty;
        model.Search = model.Search?.Trim() ?? string.Empty;

        if (ModelState.IsValid && model.EditId.HasValue && !await _context.FwMasterGodowns.AsNoTracking().AnyAsync(row => row.Id == model.EditId.Value, cancellationToken))
            ModelState.AddModelError(nameof(model.EditId), "The selected godown no longer exists.");

        if (!ModelState.IsValid)
        {
            model.Message = "Correct the highlighted fields and try again.";
            await PopulateGodownRowsAsync(model, cancellationToken);
            ViewBag.CanManageGodowns = true;
            LoadMenusFromSession();
            return View("Godown", model);
        }

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            var duplicateName = await _context.FwMasterGodowns.AsNoTracking()
                .AnyAsync(row => row.GodownDescription == model.GodownDescription && (!model.EditId.HasValue || row.Id != model.EditId.Value), cancellationToken);
            if (duplicateName)
            {
                await transaction.RollbackAsync(cancellationToken);
                model.Message = "A godown with this name already exists.";
                await PopulateGodownRowsAsync(model, cancellationToken);
                ViewBag.CanManageGodowns = true;
                LoadMenusFromSession();
                return View("Godown", model);
            }

            var userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedUserId) ? parsedUserId : 0;
            if (model.EditId.HasValue)
            {
                var godown = await _context.FwMasterGodowns.FirstOrDefaultAsync(row => row.Id == model.EditId.Value, cancellationToken);
                if (godown is null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    model.Message = "The selected godown no longer exists.";
                    await PopulateGodownRowsAsync(model, cancellationToken);
                    ViewBag.CanManageGodowns = true;
                    LoadMenusFromSession();
                    return View("Godown", model);
                }
                godown.GodownDescription = model.GodownDescription;
                godown.Address = model.Address;
                godown.IsActive = model.IsActive;
                godown.ModifiedBy = userId;
                godown.ModifiedDate = DateTime.Now;
            }
            else
            {
                _context.FwMasterGodowns.Add(new FwMasterGodown
                {
                    GodownDescription = model.GodownDescription,
                    Address = model.Address,
                    IsActive = model.IsActive,
                    CreatedBy = userId,
                    CreatedDate = DateTime.Now
                });
            }

            await _context.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return RedirectToAction(nameof(Godown), new
            {
                search = model.Search,
                message = model.EditId.HasValue ? "Godown updated successfully." : "Godown saved successfully.",
                success = true
            });
        }
        catch (Exception)
        {
            model.Message = "The godown could not be saved. Please try again.";
            await PopulateGodownRowsAsync(model, cancellationToken);
            ViewBag.CanManageGodowns = true;
            LoadMenusFromSession();
            return View("Godown", model);
        }
    }

    private async Task PopulateGodownRowsAsync(GodownManagementViewModel model, CancellationToken cancellationToken)
    {
        var searchTerm = model.Search?.Trim() ?? string.Empty;
        var query = _context.FwMasterGodowns.AsNoTracking();
        if (searchTerm.Length > 0)
            query = query.Where(row => EF.Functions.Like(row.GodownDescription, $"%{searchTerm}%") || EF.Functions.Like(row.Address, $"%{searchTerm}%"));
        model.Godowns = await query.OrderBy(row => row.GodownDescription)
            .Select(row => new GodownManagementRowViewModel
            {
                Id = row.Id,
                GodownDescription = row.GodownDescription,
                Address = row.Address,
                IsActive = row.IsActive == true
            }).ToListAsync(cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> ItemConversion(
        string? search = null,
        int? editId = null,
        string? message = null,
        bool success = false,
        CancellationToken cancellationToken = default)
    {
        LoadMenusFromSession();
        ViewBag.CanManageConversions = User.FindFirstValue(ClaimTypes.Role) == "1";

        var searchTerm = search?.Trim() ?? string.Empty;
        var query = _context.FwMasterConversions.AsNoTracking();
        if (searchTerm.Length > 0)
        {
            query = query.Where(conversion => EF.Functions.Like(conversion.ConversionName, $"%{searchTerm}%"));
        }

        var conversionRows = await query
            .OrderBy(conversion => conversion.ConversionName)
            .Select(conversion => new ItemConversionListRowViewModel
            {
                Id = conversion.ConversionId,
                ConversionName = conversion.ConversionName,
                IsActive = conversion.IsActive == true
            })
            .ToListAsync(cancellationToken);

        var model = new ItemConversionManagementViewModel
        {
            Search = searchTerm,
            Conversions = conversionRows
                .GroupBy(row => row.Id)
                .Select(group => group.First())
                .OrderBy(row => row.ConversionName)
                .ToList(),
            ItemTypes = await _context.FwMasterItemTypes.AsNoTracking()
                .Where(itemType => itemType.IsActive == true)
                .OrderBy(itemType => itemType.TypeName)
                .Select(itemType => new ItemConversionItemTypeViewModel { Id = itemType.Id, Name = itemType.TypeName })
                .ToListAsync(cancellationToken),
            Message = message,
            IsSuccess = success
        };

        if (editId is > 0)
        {
            var conversion = await _context.FwMasterConversions.AsNoTracking()
                .Where(row => row.ConversionId == editId.Value)
                .OrderBy(row => row.SlNo)
                .Select(row => new { row.ConversionId, row.ConversionName, row.IsActive })
                .FirstOrDefaultAsync(cancellationToken);
            if (conversion is not null)
            {
                model.EditId = conversion.ConversionId;
                model.ConversionName = conversion.ConversionName;
                model.IsActive = conversion.IsActive == true;
                model.Items = await (
                    from row in _context.FwMasterConversions.AsNoTracking()
                    join itemType in _context.FwMasterItemTypes.AsNoTracking() on row.ItemTypeId equals itemType.Id
                    where row.ConversionId == editId.Value
                    orderby row.SlNo
                    select new ItemConversionEntryViewModel
                    {
                        SlNo = row.SlNo,
                        ItemTypeId = row.ItemTypeId,
                        ItemTypeName = itemType.TypeName,
                        ItemOrder = row.ItemOrder
                    }).ToListAsync(cancellationToken);
            }
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveItemConversion(
        ItemConversionManagementViewModel model,
        CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1") return Forbid();

        model.ConversionName = model.ConversionName?.Trim() ?? string.Empty;
        model.Search = model.Search?.Trim() ?? string.Empty;
        List<ItemConversionEntryViewModel> entries;
        try
        {
            entries = System.Text.Json.JsonSerializer.Deserialize<List<ItemConversionEntryViewModel>>(
                model.ItemsJson ?? "[]", new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        }
        catch (System.Text.Json.JsonException)
        {
            entries = [];
            ModelState.AddModelError(nameof(model.ItemsJson), "The item type rows are invalid. Please review them and try again.");
        }

        model.Items = entries;
        var itemTypeIds = entries.Select(entry => entry.ItemTypeId).ToArray();
        var activeItemTypeIds = await _context.FwMasterItemTypes.AsNoTracking()
            .Where(type => type.IsActive == true && itemTypeIds.Contains(type.Id))
            .Select(type => type.Id)
            .ToListAsync(cancellationToken);

        if (entries.Count == 0) ModelState.AddModelError(nameof(model.ItemsJson), "Add at least one item type.");
        if (entries.Any(entry => entry.ItemTypeId <= 0 || !activeItemTypeIds.Contains(entry.ItemTypeId)))
            ModelState.AddModelError(nameof(model.ItemsJson), "Select an active item type for every row.");
        if (entries.Any(entry => entry.ItemOrder <= 0))
            ModelState.AddModelError(nameof(model.ItemsJson), "Item order must be greater than zero for every row.");
        if (itemTypeIds.Distinct().Count() != itemTypeIds.Length)
            ModelState.AddModelError(nameof(model.ItemsJson), "An item type can only appear once in a conversion.");
        if (entries.Select(entry => entry.ItemOrder).Distinct().Count() != entries.Count)
            ModelState.AddModelError(nameof(model.ItemsJson), "Item order values must be unique.");
        if (entries.Count > 100) ModelState.AddModelError(nameof(model.ItemsJson), "A conversion can contain at most 100 item types.");

        if (!ModelState.IsValid)
        {
            model.Message = "Correct the highlighted fields and try again.";
            await PopulateItemConversionPageAsync(model, cancellationToken);
            return View("ItemConversion", model);
        }

        try
        {
            var table = new DataTable();
            table.Columns.Add("SlNo", typeof(int));
            table.Columns.Add("ItemTypeId", typeof(int));
            table.Columns.Add("ItemOrder", typeof(int));
            for (var index = 0; index < entries.Count; index++)
                table.Rows.Add(index + 1, entries[index].ItemTypeId, entries[index].ItemOrder);

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            await using var command = _context.Database.GetDbConnection().CreateCommand();
            command.Transaction = transaction.GetDbTransaction();
            command.CommandType = CommandType.StoredProcedure;
            command.CommandText = "USP_DML_Conversions";
            command.Parameters.Add(new SqlParameter("@ConvesionId", SqlDbType.Int)
            {
                Value = model.EditId.HasValue ? model.EditId.Value : DBNull.Value
            });
            command.Parameters.Add(new SqlParameter("@TVP_ItemConversion", SqlDbType.Structured)
            {
                TypeName = "dbo.TT_ItemConversion",
                Value = table
            });
            command.Parameters.Add(new SqlParameter("@ConversionName", SqlDbType.VarChar, 50) { Value = model.ConversionName });
            command.Parameters.Add(new SqlParameter("@DMLTYPE", SqlDbType.Char, 1) { Value = model.EditId.HasValue ? "U" : "I" });
            command.Parameters.Add(new SqlParameter("@CreatedBy", SqlDbType.Int)
            {
                Value = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : 0
            });
            var resultParameter = new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
            command.Parameters.Add(resultParameter);
            command.Parameters.Add(new SqlParameter("@IsActive", SqlDbType.Bit) { Value = model.IsActive });

            await command.ExecuteNonQueryAsync(cancellationToken);
            var resultId = resultParameter.Value is DBNull ? 0 : Convert.ToInt32(resultParameter.Value);
            if (resultId <= 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                model.Message = "The conversion could not be saved. Please try again.";
                await PopulateItemConversionPageAsync(model, cancellationToken);
                return View("ItemConversion", model);
            }

            await transaction.CommitAsync(cancellationToken);
            return RedirectToAction(nameof(ItemConversion), new
            {
                search = model.Search,
                message = model.EditId.HasValue ? "Conversion updated successfully." : "Conversion saved successfully.",
                success = true
            });
        }
        catch (Exception)
        {
            model.Message = "The conversion could not be saved. Please try again.";
            await PopulateItemConversionPageAsync(model, cancellationToken);
            return View("ItemConversion", model);
        }
    }

    private async Task PopulateItemConversionPageAsync(ItemConversionManagementViewModel model, CancellationToken cancellationToken)
    {
        ViewBag.CanManageConversions = User.FindFirstValue(ClaimTypes.Role) == "1";
        model.Conversions = await _context.FwMasterConversions.AsNoTracking()
            .Select(row => new ItemConversionListRowViewModel { Id = row.ConversionId, ConversionName = row.ConversionName, IsActive = row.IsActive == true })
            .ToListAsync(cancellationToken);
        model.Conversions = model.Conversions.GroupBy(row => row.Id).Select(group => group.First()).OrderBy(row => row.ConversionName).ToList();
        model.ItemTypes = await _context.FwMasterItemTypes.AsNoTracking()
            .Where(type => type.IsActive == true)
            .OrderBy(type => type.TypeName)
            .Select(type => new ItemConversionItemTypeViewModel { Id = type.Id, Name = type.TypeName })
            .ToListAsync(cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> Items(int? itemId = null, string? message = null, bool success = false, CancellationToken cancellationToken = default)
    {
        LoadMenusFromSession();
        ViewBag.CanManageItems = User.FindFirstValue(ClaimTypes.Role) == "1";
        var model = new ItemManagementViewModel { Message = message, IsSuccess = success };
        if (itemId is > 0)
        {
            var item = await _context.FwMasterItems.AsNoTracking()
                .FirstOrDefaultAsync(row => row.ItemId == itemId.Value, cancellationToken);
            if (item is not null)
            {
                model.EditId = item.ItemId;
                model.ItemCode = item.ItemCode;
                model.ItemName = item.ItemName;
                model.ItemTypeId = item.ItemType;
                model.CompanyId = item.CompanyId;
                model.CategoryId = item.CategoryId;
                model.SubCategoryId = item.SubCategoryId;
                model.ConversionId = item.ConversionId;
                model.HsnId = item.Hsnid;
                model.WholeSalePrice = item.WholeSalePrice;
                model.SemiWholeSalePrice = item.SemiWholeSalePrice;
                model.RetailPrice = item.RetailPrice;
                model.IsActive = item.IsActive == true;
                model.Quantities = await (
                    from conversion in _context.FwMasterConversions.AsNoTracking()
                    join quantity in _context.FwMasterItemsConversions.AsNoTracking()
                        on conversion.ItemTypeId equals quantity.ItemTypeId
                    join type in _context.FwMasterItemTypes.AsNoTracking() on quantity.ItemTypeId equals type.Id
                    where conversion.ConversionId == item.ConversionId && quantity.ItemId == item.ItemId
                    orderby conversion.SlNo
                    select new ItemQuantityRowViewModel
                    {
                        ItemTypeId = quantity.ItemTypeId,
                        ItemTypeName = type.TypeName,
                        Quantity = quantity.Quantity,
                        WholeSale = quantity.WholeSale,
                        SemiWholeSale = quantity.SemiWholeSale,
                        Retail = quantity.Retail
                    }).ToListAsync(cancellationToken);
            }
        }

        await LoadItemFormLookupsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> GetItemConversionTypes(int conversionId, CancellationToken cancellationToken = default)
    {
        if (conversionId <= 0) return Json(new { success = false, data = Array.Empty<object>() });

        var rows = await (
            from conversion in _context.FwMasterConversions.AsNoTracking()
            join type in _context.FwMasterItemTypes.AsNoTracking() on conversion.ItemTypeId equals type.Id
            where conversion.ConversionId == conversionId
            orderby conversion.SlNo
            select new
            {
                itemTypeId = conversion.ItemTypeId,
                itemTypeName = type.TypeName,
                itemOrder = conversion.ItemOrder
            }).ToListAsync(cancellationToken);

        return Json(new { success = true, data = rows });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveItem(
        ItemManagementViewModel model,
        CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1") return Forbid();

        model.ItemCode = model.ItemCode?.Trim() ?? string.Empty;
        model.ItemName = model.ItemName?.Trim() ?? string.Empty;
        List<ItemQuantityRowViewModel> quantities;
        try
        {
            quantities = System.Text.Json.JsonSerializer.Deserialize<List<ItemQuantityRowViewModel>>(
                model.QuantitiesJson ?? "[]", new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        }
        catch (System.Text.Json.JsonException)
        {
            quantities = [];
            ModelState.AddModelError(nameof(model.QuantitiesJson), "The conversion quantity rows are invalid.");
        }
        model.Quantities = quantities;

        var company = model.CompanyId is > 0
            ? await _context.FwMasterCompanyNames.AsNoTracking().FirstOrDefaultAsync(row => row.Id == model.CompanyId && row.IsActive == true, cancellationToken)
            : null;
        var itemTypeExists = model.ItemTypeId is > 0 && await _context.FwMasterItemTypes.AnyAsync(row => row.Id == model.ItemTypeId && row.IsActive == true, cancellationToken);
        var categoryExists = model.CategoryId is > 0 && await _context.FwMasterCategories.AnyAsync(row => row.Id == model.CategoryId && row.IsActive == true, cancellationToken);
        var subcategoryExists = model.SubCategoryId is > 0 && model.CategoryId is > 0 && await _context.FwMasterSubCategories.AnyAsync(
            row => row.Id == model.SubCategoryId && row.CategoryId == model.CategoryId && row.IsActive == true, cancellationToken);
        var conversion = model.ConversionId is > 0
            ? await _context.FwMasterConversions.AsNoTracking()
                .Where(row => row.ConversionId == model.ConversionId && row.IsActive == true)
                .OrderBy(row => row.SlNo)
                .Select(row => new { row.ItemTypeId, row.SlNo })
                .ToListAsync(cancellationToken)
            : [];
        var hsnExists = model.HsnId is > 0 && await _context.FwMasterHsns.AnyAsync(row => row.Hsnid == model.HsnId && row.IsActive == true, cancellationToken);

        if (company is null) ModelState.AddModelError(nameof(model.CompanyId), "Select an active company.");
        if (!itemTypeExists) ModelState.AddModelError(nameof(model.ItemTypeId), "Select an active item type.");
        if (!categoryExists) ModelState.AddModelError(nameof(model.CategoryId), "Select an active category.");
        if (!subcategoryExists) ModelState.AddModelError(nameof(model.SubCategoryId), "Select an active subcategory for the selected category.");
        if (!hsnExists) ModelState.AddModelError(nameof(model.HsnId), "Select an active HSN code.");
        if (conversion.Count == 0) ModelState.AddModelError(nameof(model.ConversionId), "Select an active conversion.");
        if (quantities.Count != conversion.Count || !quantities.Select(row => row.ItemTypeId).SequenceEqual(conversion.Select(row => row.ItemTypeId)))
            ModelState.AddModelError(nameof(model.QuantitiesJson), "The conversion item types do not match the selected conversion.");
        if (quantities.Any(row => row.Quantity is null or <= 0))
            ModelState.AddModelError(nameof(model.QuantitiesJson), "Enter a quantity greater than zero for every conversion row.");
        if (quantities.Count > 0 && quantities[0].Quantity != 1)
            ModelState.AddModelError(nameof(model.QuantitiesJson), "The first conversion quantity must be 1.");
        const decimal maxPrice = 99_999_999.99m;
        var wholesale = model.WholeSalePrice ?? 0m;
        var semiWholesale = model.SemiWholeSalePrice ?? 0m;
        var retail = model.RetailPrice ?? 0m;
        decimal quantityPerType = 1m;
        var computedRatesValid = true;
        for (var index = quantities.Count - 1; index >= 0; index--)
        {
            quantities[index].WholeSale = decimal.Round(wholesale * quantityPerType, 2);
            quantities[index].SemiWholeSale = decimal.Round(semiWholesale * quantityPerType, 2);
            quantities[index].Retail = decimal.Round(retail * quantityPerType, 2);
            if (quantities[index].WholeSale > maxPrice || quantities[index].SemiWholeSale > maxPrice || quantities[index].Retail > maxPrice)
                computedRatesValid = false;

            quantityPerType *= quantities[index].Quantity ?? 0;
            if (quantityPerType > int.MaxValue) computedRatesValid = false;
        }
        if (!computedRatesValid) ModelState.AddModelError(nameof(model.QuantitiesJson), "A conversion quantity or calculated unit price exceeds the supported limit.");

        if (!ModelState.IsValid)
        {
            model.Message = "Correct the highlighted fields and try again.";
            await LoadItemFormLookupsAsync(model, cancellationToken);
            return View("Items", model);
        }

        try
        {
            var table = new DataTable();
            table.Columns.Add("ItemTypeId", typeof(int));
            table.Columns.Add("Quantity", typeof(int));
            table.Columns.Add("QtyPerType", typeof(int));
            table.Columns.Add("WholeSale", typeof(decimal));
            table.Columns.Add("SemiWholeSale", typeof(decimal));
            table.Columns.Add("Retail", typeof(decimal));

            quantityPerType = 1m;
            var rowValues = new object[quantities.Count][];
            for (var index = quantities.Count - 1; index >= 0; index--)
            {
                var quantity = quantities[index];
                rowValues[index] = [quantity.ItemTypeId, quantity.Quantity!.Value, checked((int)quantityPerType),
                    decimal.Round(wholesale * quantityPerType, 2), decimal.Round(semiWholesale * quantityPerType, 2), decimal.Round(retail * quantityPerType, 2)];
                quantityPerType *= quantity.Quantity.Value;
            }
            foreach (var row in rowValues) table.Rows.Add(row);

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            await using var command = _context.Database.GetDbConnection().CreateCommand();
            command.Transaction = transaction.GetDbTransaction();
            command.CommandType = CommandType.StoredProcedure;
            command.CommandText = "USP_DML_Items";
            command.Parameters.Add(new SqlParameter("@ItemId", SqlDbType.Int) { Value = model.EditId.HasValue ? model.EditId.Value : DBNull.Value });
            command.Parameters.Add(new SqlParameter("@ItemCode", SqlDbType.VarChar, 15) { Value = model.ItemCode });
            command.Parameters.Add(new SqlParameter("@ItemName", SqlDbType.VarChar, 100) { Value = model.ItemName });
            command.Parameters.Add(new SqlParameter("@ItemType", SqlDbType.Int) { Value = model.ItemTypeId!.Value });
            command.Parameters.Add(new SqlParameter("@CompanyId", SqlDbType.Int) { Value = model.CompanyId!.Value });
            command.Parameters.Add(new SqlParameter("@CategoryId", SqlDbType.Int) { Value = model.CategoryId!.Value });
            command.Parameters.Add(new SqlParameter("@SubCategoryID", SqlDbType.Int) { Value = model.SubCategoryId!.Value });
            command.Parameters.Add(new SqlParameter("@DefaultSaleType", SqlDbType.Int) { Value = model.ItemTypeId.Value });
            command.Parameters.Add(CreateItemPriceParameter("@WholeSalePrice", wholesale));
            command.Parameters.Add(CreateItemPriceParameter("@SemiWholeSalePrice", semiWholesale));
            command.Parameters.Add(CreateItemPriceParameter("@RetailPrice", retail));
            command.Parameters.Add(new SqlParameter("@DMLTYPE", SqlDbType.Char, 1) { Value = model.EditId.HasValue ? "U" : "I" });
            var resultParameter = new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
            command.Parameters.Add(resultParameter);
            command.Parameters.Add(new SqlParameter("@ConversionId", SqlDbType.Int) { Value = model.ConversionId!.Value });
            command.Parameters.Add(new SqlParameter("@CreatedBy", SqlDbType.Int)
            {
                Value = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : 0
            });
            command.Parameters.Add(new SqlParameter("@TVP_TT_ItemQuantity", SqlDbType.Structured)
            {
                TypeName = "dbo.TT_ItemQuantity",
                Value = table
            });
            command.Parameters.Add(new SqlParameter("@IsActive", SqlDbType.Bit) { Value = model.IsActive });
            command.Parameters.Add(new SqlParameter("@HSNId", SqlDbType.Int) { Value = model.HsnId!.Value });

            await command.ExecuteNonQueryAsync(cancellationToken);
            var resultId = resultParameter.Value is DBNull ? 0 : Convert.ToInt32(resultParameter.Value);
            if (resultId <= 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                model.Message = "The item could not be saved. Please try again.";
                await LoadItemFormLookupsAsync(model, cancellationToken);
                return View("Items", model);
            }

            await transaction.CommitAsync(cancellationToken);
            return RedirectToAction(nameof(Items), new
            {
                message = model.EditId.HasValue ? "Item updated successfully." : "Item saved successfully.",
                success = true
            });
        }
        catch (SqlException exception) when (exception.Message.Contains("IX_FW_Master_Items_ItemCode", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.ItemCode), "Item code already exists.");
        }
        catch (SqlException exception) when (exception.Message.Contains("IX_FW_Master_Items_ItemName", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.ItemName), "Item name already exists.");
        }
        catch (Exception)
        {
            model.Message = "The item could not be saved. Please try again.";
        }

        model.Message ??= "Correct the highlighted fields and try again.";
        await LoadItemFormLookupsAsync(model, cancellationToken);
        return View("Items", model);
    }

    private static SqlParameter CreateItemPriceParameter(string name, decimal value) => new(name, SqlDbType.Decimal)
    {
        Precision = 10,
        Scale = 2,
        Value = value
    };

    private async Task LoadItemFormLookupsAsync(ItemManagementViewModel model, CancellationToken cancellationToken)
    {
        ViewBag.CanManageItems = User.FindFirstValue(ClaimTypes.Role) == "1";
        model.Companies = await _context.FwMasterCompanyNames.AsNoTracking()
            .Where(row => row.IsActive == true || row.Id == model.CompanyId)
            .OrderBy(row => row.CompanyName)
            .Select(row => new ItemFormOptionViewModel { Id = row.Id, Name = row.CompanyName, SemiWholeSaleMargin = row.SemiWholeSale, RetailMargin = row.Retail })
            .ToListAsync(cancellationToken);
        model.ItemTypes = await _context.FwMasterItemTypes.AsNoTracking()
            .Where(row => row.IsActive == true || row.Id == model.ItemTypeId)
            .OrderBy(row => row.TypeName)
            .Select(row => new ItemFormOptionViewModel { Id = row.Id, Name = row.TypeName })
            .ToListAsync(cancellationToken);
        model.Categories = await _context.FwMasterCategories.AsNoTracking()
            .Where(row => row.IsActive == true || row.Id == model.CategoryId)
            .OrderBy(row => row.CatDescription)
            .Select(row => new ItemFormOptionViewModel { Id = row.Id, Name = row.CatDescription })
            .ToListAsync(cancellationToken);
        model.SubCategories = await _context.FwMasterSubCategories.AsNoTracking()
            .Where(row => row.IsActive == true || row.Id == model.SubCategoryId)
            .OrderBy(row => row.SubCatDescription)
            .Select(row => new ItemFormSubCategoryOptionViewModel { Id = row.Id, CategoryId = row.CategoryId, Name = row.SubCatDescription })
            .ToListAsync(cancellationToken);
        model.Conversions = await _context.FwMasterConversions.AsNoTracking()
            .Where(row => row.IsActive == true || row.ConversionId == model.ConversionId)
            .OrderBy(row => row.ConversionName)
            .Select(row => new ItemFormOptionViewModel { Id = row.ConversionId, Name = row.ConversionName })
            .ToListAsync(cancellationToken);
        model.Conversions = model.Conversions.GroupBy(row => row.Id).Select(group => group.First()).OrderBy(row => row.Name).ToList();
        model.Hsns = await _context.FwMasterHsns.AsNoTracking()
            .Where(row => row.Hsnid <= int.MaxValue && (row.IsActive == true || row.Hsnid == model.HsnId))
            .OrderBy(row => row.Hsncode)
            .Select(row => new ItemFormHsnOptionViewModel { Id = (int)row.Hsnid, Name = row.Hsncode })
            .ToListAsync(cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> Category(
        string? search = null,
        int? editId = null,
        string? message = null,
        bool success = false,
        CancellationToken cancellationToken = default)
    {
        LoadMenusFromSession();
        ViewBag.CanManageCategories = User.FindFirstValue(ClaimTypes.Role) == "1";

        var searchTerm = search?.Trim() ?? string.Empty;
        var query = _context.FwMasterCategories.AsNoTracking();
        if (searchTerm.Length > 0)
        {
            query = query.Where(category => EF.Functions.Like(category.CatDescription, $"%{searchTerm}%"));
        }

        var categories = await query
            .OrderBy(category => category.CatDescription)
            .Select(category => new CategoryManagementRowViewModel
            {
                Id = category.Id,
                CategoryName = category.CatDescription,
                IsActive = category.IsActive == true
            })
            .ToListAsync(cancellationToken);

        var model = new CategoryManagementViewModel
        {
            Search = searchTerm,
            Categories = categories,
            Message = message,
            IsSuccess = success
        };

        if (editId is > 0)
        {
            var category = await _context.FwMasterCategories
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == editId.Value, cancellationToken);
            if (category is not null)
            {
                model.EditId = category.Id;
                model.CategoryName = category.CatDescription;
                model.IsActive = category.IsActive == true;
            }
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCategory(
        CategoryManagementViewModel model,
        CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1")
        {
            return Forbid();
        }

        model.CategoryName = model.CategoryName?.Trim() ?? string.Empty;
        var searchTerm = model.Search?.Trim() ?? string.Empty;
        model.Search = searchTerm;

        if (ModelState.IsValid)
        {
            var duplicate = await _context.FwMasterCategories.AnyAsync(category =>
                category.CatDescription == model.CategoryName &&
                (!model.EditId.HasValue || category.Id != model.EditId.Value), cancellationToken);

            if (duplicate)
            {
                ModelState.AddModelError(nameof(model.CategoryName), "A category with this name already exists.");
            }
            else
            {
                var userIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
                var userId = int.TryParse(userIdText, out var parsedUserId) ? parsedUserId : 0;

                if (model.EditId is > 0)
                {
                    var category = await _context.FwMasterCategories
                        .FirstOrDefaultAsync(item => item.Id == model.EditId.Value, cancellationToken);
                    if (category is null)
                    {
                        return NotFound();
                    }

                    category.CatDescription = model.CategoryName;
                    category.IsActive = model.IsActive;
                    category.ModifiedBy = userId;
                    category.ModifiedDate = DateTime.Now;
                }
                else
                {
                    _context.FwMasterCategories.Add(new FwMasterCategory
                    {
                        CatDescription = model.CategoryName,
                        IsActive = model.IsActive,
                        CreatedBy = userId,
                        CreatedDate = DateTime.Now
                    });
                }

                await _context.SaveChangesAsync(cancellationToken);
                return RedirectToAction(nameof(Category), new
                {
                    search = searchTerm,
                    message = model.EditId.HasValue ? "Category updated." : "Category added.",
                    success = true
                });
            }
        }

        LoadMenusFromSession();
        ViewBag.CanManageCategories = true;
        var validationMessages = ModelState.Values
            .SelectMany(entry => entry.Errors)
            .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                ? error.Exception?.GetBaseException().Message
                : error.ErrorMessage)
            .Where(message => !string.IsNullOrWhiteSpace(message))
            .Distinct()
            .ToList();
        model.Message = validationMessages.Count > 0
            ? string.Join(" ", validationMessages)
            : "Please correct the highlighted fields.";
        model.IsSuccess = false;
        model.Categories = await _context.FwMasterCategories
            .AsNoTracking()
            .Where(category => searchTerm.Length == 0 ||
                EF.Functions.Like(category.CatDescription, $"%{searchTerm}%"))
            .OrderBy(category => category.CatDescription)
            .Select(category => new CategoryManagementRowViewModel
            {
                Id = category.Id,
                CategoryName = category.CatDescription,
                IsActive = category.IsActive == true
            })
            .ToListAsync(cancellationToken);
        return View("Category", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCategory(
        int id,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1")
        {
            return Forbid();
        }

        var searchTerm = search?.Trim() ?? string.Empty;
        var category = await _context.FwMasterCategories
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (category is null)
        {
            return RedirectToAction(nameof(Category), new
            {
                search = searchTerm,
                message = "Category was not found.",
                success = false
            });
        }

        var hasSubcategories = await _context.FwMasterSubCategories
            .AnyAsync(item => item.CategoryId == id, cancellationToken);
        var hasItems = await _context.FwMasterItems
            .AnyAsync(item => item.CategoryId == id, cancellationToken);
        if (hasSubcategories || hasItems)
        {
            return RedirectToAction(nameof(Category), new
            {
                search = searchTerm,
                message = "This category cannot be deleted because subcategories or items reference it.",
                success = false
            });
        }

        _context.FwMasterCategories.Remove(category);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return RedirectToAction(nameof(Category), new
            {
                search = searchTerm,
                message = "This category cannot be deleted because another record references it.",
                success = false
            });
        }

        return RedirectToAction(nameof(Category), new
        {
            search = searchTerm,
            message = "Category deleted.",
            success = true
        });
    }

    [HttpGet]
    public async Task<IActionResult> SubCategory(
        string? search = null,
        int? editId = null,
        string? message = null,
        bool success = false,
        CancellationToken cancellationToken = default)
    {
        LoadMenusFromSession();
        ViewBag.CanManageCategories = User.FindFirstValue(ClaimTypes.Role) == "1";

        var searchTerm = search?.Trim() ?? string.Empty;
        var query = _context.FwMasterSubCategories.AsNoTracking();
        if (searchTerm.Length > 0)
        {
            query = query.Where(subcategory =>
                EF.Functions.Like(subcategory.SubCatDescription, $"%{searchTerm}%") ||
                (subcategory.Category != null && EF.Functions.Like(subcategory.Category.CatDescription, $"%{searchTerm}%")));
        }

        var subcategories = await query
            .OrderBy(subcategory => subcategory.Category!.CatDescription)
            .ThenBy(subcategory => subcategory.SubCatDescription)
            .Select(subcategory => new SubCategoryManagementRowViewModel
            {
                Id = subcategory.Id,
                SubCategoryName = subcategory.SubCatDescription,
                CategoryId = subcategory.CategoryId,
                CategoryName = subcategory.Category != null ? subcategory.Category.CatDescription : string.Empty,
                IsActive = subcategory.IsActive == true
            })
            .ToListAsync(cancellationToken);

        var model = new SubCategoryManagementViewModel
        {
            Search = searchTerm,
            SubCategories = subcategories,
            Categories = await LoadSubCategoryOptionsAsync(null, cancellationToken),
            Message = message,
            IsSuccess = success
        };

        if (editId is > 0)
        {
            var subcategory = await _context.FwMasterSubCategories
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == editId.Value, cancellationToken);
            if (subcategory is not null)
            {
                model.EditId = subcategory.Id;
                model.SubCategoryName = subcategory.SubCatDescription;
                model.CategoryId = subcategory.CategoryId;
                model.IsActive = subcategory.IsActive == true;
                model.Categories = await LoadSubCategoryOptionsAsync(subcategory.CategoryId, cancellationToken);
            }
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSubCategory(
        SubCategoryManagementViewModel model,
        CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1")
        {
            return Forbid();
        }

        model.SubCategoryName = model.SubCategoryName?.Trim() ?? string.Empty;
        var searchTerm = model.Search?.Trim() ?? string.Empty;
        var userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedUserId)
            ? parsedUserId
            : 0;
        FwMasterSubCategory? existing = null;
        if (model.EditId is > 0)
        {
            existing = await _context.FwMasterSubCategories
                .FirstOrDefaultAsync(item => item.Id == model.EditId.Value, cancellationToken);
            if (existing is null)
            {
                return NotFound();
            }
        }

        var selectedCategory = model.CategoryId is > 0
            ? await _context.FwMasterCategories.FirstOrDefaultAsync(
                category => category.Id == model.CategoryId.Value, cancellationToken)
            : null;

        if (ModelState.IsValid)
        {
            var categoryCanBeUsed = selectedCategory is not null &&
                (selectedCategory.IsActive == true || existing?.CategoryId == selectedCategory.Id);
            if (!categoryCanBeUsed)
            {
                ModelState.AddModelError(nameof(model.CategoryId), "Select an active category.");
            }
            else
            {
                var duplicate = await _context.FwMasterSubCategories.AnyAsync(subcategory =>
                    subcategory.CategoryId == model.CategoryId &&
                    subcategory.SubCatDescription == model.SubCategoryName &&
                    (!model.EditId.HasValue || subcategory.Id != model.EditId.Value), cancellationToken);

                if (duplicate)
                {
                    ModelState.AddModelError(nameof(model.SubCategoryName),
                        "A subcategory with this name already exists under the selected category.");
                }
                else if (existing is not null)
                {
                    existing.SubCatDescription = model.SubCategoryName;
                    existing.CategoryId = model.CategoryId;
                    existing.IsActive = model.IsActive;
                    await _context.SaveChangesAsync(cancellationToken);
                    return RedirectToAction(nameof(SubCategory), new
                    {
                        search = searchTerm,
                        message = "Subcategory updated.",
                        success = true
                    });
                }
                else
                {
                    _context.FwMasterSubCategories.Add(new FwMasterSubCategory
                    {
                        SubCatDescription = model.SubCategoryName,
                        CategoryId = model.CategoryId,
                        IsActive = model.IsActive,
                        CreatedBy = userId,
                        CreatedDate = DateTime.Now
                    });
                    await _context.SaveChangesAsync(cancellationToken);
                    return RedirectToAction(nameof(SubCategory), new
                    {
                        search = searchTerm,
                        message = "Subcategory added.",
                        success = true
                    });
                }
            }
        }

        LoadMenusFromSession();
        ViewBag.CanManageCategories = true;
        model.Search = searchTerm;
        model.Message = string.Join(" ", ModelState.Values
            .SelectMany(entry => entry.Errors)
            .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                ? error.Exception?.GetBaseException().Message
                : error.ErrorMessage)
            .Where(message => !string.IsNullOrWhiteSpace(message))
            .Distinct());
        model.IsSuccess = false;
        model.Categories = await LoadSubCategoryOptionsAsync(existing?.CategoryId, cancellationToken);
        model.SubCategories = await LoadSubCategoryRowsAsync(searchTerm, cancellationToken);
        return View("SubCategory", model);
    }

    [HttpGet]
    public async Task<IActionResult> ItemType(
        string? search = null,
        int? editId = null,
        string? message = null,
        bool success = false,
        CancellationToken cancellationToken = default)
    {
        LoadMenusFromSession();
        ViewBag.CanManageCategories = User.FindFirstValue(ClaimTypes.Role) == "1";

        var searchTerm = search?.Trim() ?? string.Empty;
        var query = _context.FwMasterItemTypes.AsNoTracking();
        if (searchTerm.Length > 0)
        {
            query = query.Where(itemType => EF.Functions.Like(itemType.TypeName, $"%{searchTerm}%"));
        }

        var model = new ItemTypeManagementViewModel
        {
            Search = searchTerm,
            ItemTypes = await query
                .OrderBy(itemType => itemType.TypeName)
                .Select(itemType => new ItemTypeManagementRowViewModel
                {
                    Id = itemType.Id,
                    TypeName = itemType.TypeName,
                    IsActive = itemType.IsActive == true
                })
                .ToListAsync(cancellationToken),
            Message = message,
            IsSuccess = success
        };

        if (editId is > 0)
        {
            var itemType = await _context.FwMasterItemTypes
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == editId.Value, cancellationToken);
            if (itemType is not null)
            {
                model.EditId = itemType.Id;
                model.TypeName = itemType.TypeName;
                model.IsActive = itemType.IsActive == true;
            }
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Hsn(
        string? search = null,
        long? editId = null,
        string? message = null,
        bool success = false,
        CancellationToken cancellationToken = default)
    {
        LoadMenusFromSession();
        ViewBag.CanManageCategories = User.FindFirstValue(ClaimTypes.Role) == "1";

        var searchTerm = search?.Trim() ?? string.Empty;
        var model = new HsnManagementViewModel
        {
            Search = searchTerm,
            Hsns = await LoadHsnRowsAsync(searchTerm, cancellationToken),
            Message = message,
            IsSuccess = success
        };

        if (editId is > 0)
        {
            var hsn = await _context.FwMasterHsns
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.Hsnid == editId.Value, cancellationToken);
            if (hsn is not null)
            {
                model.EditId = hsn.Hsnid;
                model.HsnCode = hsn.Hsncode;
                model.Cgst = hsn.Cgst;
                model.Sgst = hsn.Sgst;
                model.Igst = hsn.Igst;
                model.IsActive = hsn.IsActive == true;
            }
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveHsn(
        HsnManagementViewModel model,
        CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1")
        {
            return Forbid();
        }

        model.HsnCode = model.HsnCode?.Trim() ?? string.Empty;
        var searchTerm = model.Search?.Trim() ?? string.Empty;
        model.Search = searchTerm;

        if (ModelState.IsValid)
        {
            var duplicate = await _context.FwMasterHsns.AnyAsync(hsn =>
                hsn.Hsncode == model.HsnCode &&
                (!model.EditId.HasValue || hsn.Hsnid != model.EditId.Value), cancellationToken);
            if (duplicate)
            {
                ModelState.AddModelError(nameof(model.HsnCode), "An HSN code with this value already exists.");
            }
            else
            {
                var userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedUserId)
                    ? parsedUserId
                    : 0;
                if (model.EditId is > 0)
                {
                    var hsn = await _context.FwMasterHsns
                        .FirstOrDefaultAsync(item => item.Hsnid == model.EditId.Value, cancellationToken);
                    if (hsn is null)
                    {
                        return NotFound();
                    }

                    hsn.Hsncode = model.HsnCode;
                    hsn.Cgst = model.Cgst!.Value;
                    hsn.Sgst = model.Sgst!.Value;
                    hsn.Igst = model.Igst!.Value;
                    hsn.IsActive = model.IsActive;
                    hsn.ModifiedBy = userId;
                    hsn.ModifiedDate = DateTime.Now;
                }
                else
                {
                    _context.FwMasterHsns.Add(new FwMasterHsn
                    {
                        Hsncode = model.HsnCode,
                        Cgst = model.Cgst!.Value,
                        Sgst = model.Sgst!.Value,
                        Igst = model.Igst!.Value,
                        IsActive = model.IsActive,
                        CreatedBy = userId,
                        CreatedDate = DateTime.Now
                    });
                }

                await _context.SaveChangesAsync(cancellationToken);
                return RedirectToAction(nameof(Hsn), new
                {
                    search = searchTerm,
                    message = model.EditId.HasValue ? "HSN updated." : "HSN added.",
                    success = true
                });
            }
        }

        LoadMenusFromSession();
        ViewBag.CanManageCategories = true;
        var validationMessages = ModelState.Values
            .SelectMany(entry => entry.Errors)
            .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                ? error.Exception?.GetBaseException().Message
                : error.ErrorMessage)
            .Where(error => !string.IsNullOrWhiteSpace(error))
            .Distinct();
        model.Message = string.Join(" ", validationMessages);
        model.IsSuccess = false;
        model.Hsns = await LoadHsnRowsAsync(searchTerm, cancellationToken);
        return View("Hsn", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteHsn(
        long id,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1")
        {
            return Forbid();
        }

        var searchTerm = search?.Trim() ?? string.Empty;
        var hsn = await _context.FwMasterHsns
            .FirstOrDefaultAsync(item => item.Hsnid == id, cancellationToken);
        if (hsn is null)
        {
            return RedirectToAction(nameof(Hsn), new
            {
                search = searchTerm,
                message = "HSN was not found.",
                success = false
            });
        }

        var isReferenced = await _context.FwMasterItems
            .AnyAsync(item => item.Hsnid == id, cancellationToken);
        if (isReferenced)
        {
            return RedirectToAction(nameof(Hsn), new
            {
                search = searchTerm,
                message = "This HSN cannot be deleted because inventory items reference it.",
                success = false
            });
        }

        _context.FwMasterHsns.Remove(hsn);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return RedirectToAction(nameof(Hsn), new
            {
                search = searchTerm,
                message = "This HSN cannot be deleted because another record references it.",
                success = false
            });
        }

        return RedirectToAction(nameof(Hsn), new
        {
            search = searchTerm,
            message = "HSN deleted.",
            success = true
        });
    }

    private async Task<List<HsnManagementRowViewModel>> LoadHsnRowsAsync(
        string searchTerm,
        CancellationToken cancellationToken)
    {
        var query = _context.FwMasterHsns.AsNoTracking();
        if (searchTerm.Length > 0)
        {
            query = query.Where(hsn => EF.Functions.Like(hsn.Hsncode, $"%{searchTerm}%"));
        }

        return await query
            .OrderBy(hsn => hsn.Hsncode)
            .Select(hsn => new HsnManagementRowViewModel
            {
                Id = hsn.Hsnid,
                HsnCode = hsn.Hsncode,
                Cgst = hsn.Cgst,
                Sgst = hsn.Sgst,
                Igst = hsn.Igst,
                IsActive = hsn.IsActive == true
            })
            .ToListAsync(cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveItemType(
        ItemTypeManagementViewModel model,
        CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1")
        {
            return Forbid();
        }

        model.TypeName = model.TypeName?.Trim() ?? string.Empty;
        var searchTerm = model.Search?.Trim() ?? string.Empty;
        model.Search = searchTerm;

        if (ModelState.IsValid)
        {
            var duplicate = await _context.FwMasterItemTypes.AnyAsync(itemType =>
                itemType.TypeName == model.TypeName &&
                (!model.EditId.HasValue || itemType.Id != model.EditId.Value), cancellationToken);
            if (duplicate)
            {
                ModelState.AddModelError(nameof(model.TypeName), "An item type with this name already exists.");
            }
            else if (model.EditId is > 0)
            {
                var itemType = await _context.FwMasterItemTypes
                    .FirstOrDefaultAsync(item => item.Id == model.EditId.Value, cancellationToken);
                if (itemType is null)
                {
                    return NotFound();
                }

                itemType.TypeName = model.TypeName;
                itemType.IsActive = model.IsActive;
                await _context.SaveChangesAsync(cancellationToken);
                return RedirectToAction(nameof(ItemType), new
                {
                    search = searchTerm,
                    message = "Item type updated.",
                    success = true
                });
            }
            else
            {
                var userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedUserId)
                    ? parsedUserId
                    : 0;
                _context.FwMasterItemTypes.Add(new FwMasterItemType
                {
                    TypeName = model.TypeName,
                    IsActive = model.IsActive,
                    CreatedBy = userId,
                    CreatedDate = DateTime.Now
                });
                await _context.SaveChangesAsync(cancellationToken);
                return RedirectToAction(nameof(ItemType), new
                {
                    search = searchTerm,
                    message = "Item type added.",
                    success = true
                });
            }
        }

        LoadMenusFromSession();
        ViewBag.CanManageCategories = true;
        var validationMessages = ModelState.Values
            .SelectMany(entry => entry.Errors)
            .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                ? error.Exception?.GetBaseException().Message
                : error.ErrorMessage)
            .Where(error => !string.IsNullOrWhiteSpace(error))
            .Distinct();
        model.Message = string.Join(" ", validationMessages);
        model.IsSuccess = false;
        model.ItemTypes = await LoadItemTypeRowsAsync(searchTerm, cancellationToken);
        return View("ItemType", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteItemType(
        int id,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1")
        {
            return Forbid();
        }

        var searchTerm = search?.Trim() ?? string.Empty;
        var itemType = await _context.FwMasterItemTypes
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (itemType is null)
        {
            return RedirectToAction(nameof(ItemType), new
            {
                search = searchTerm,
                message = "Item type was not found.",
                success = false
            });
        }

        var isReferenced =
            await _context.FwMasterItemsConversions.AnyAsync(item => item.ItemTypeId == id, cancellationToken) ||
            await _context.FwMasterItems.AnyAsync(item => item.ItemType == id || item.DefaultSaleType == id, cancellationToken) ||
            await _context.FwBillsItems.AnyAsync(item => item.ItemTypeId == id, cancellationToken) ||
            await _context.FwInvoiceItems.AnyAsync(item => item.ItemTypeId == id, cancellationToken);
        if (isReferenced)
        {
            return RedirectToAction(nameof(ItemType), new
            {
                search = searchTerm,
                message = "This item type cannot be deleted because inventory, conversion, bill, or invoice records reference it.",
                success = false
            });
        }

        _context.FwMasterItemTypes.Remove(itemType);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return RedirectToAction(nameof(ItemType), new
            {
                search = searchTerm,
                message = "This item type cannot be deleted because another record references it.",
                success = false
            });
        }

        return RedirectToAction(nameof(ItemType), new
        {
            search = searchTerm,
            message = "Item type deleted.",
            success = true
        });
    }

    private async Task<List<ItemTypeManagementRowViewModel>> LoadItemTypeRowsAsync(
        string searchTerm,
        CancellationToken cancellationToken)
    {
        var query = _context.FwMasterItemTypes.AsNoTracking();
        if (searchTerm.Length > 0)
        {
            query = query.Where(itemType => EF.Functions.Like(itemType.TypeName, $"%{searchTerm}%"));
        }

        return await query
            .OrderBy(itemType => itemType.TypeName)
            .Select(itemType => new ItemTypeManagementRowViewModel
            {
                Id = itemType.Id,
                TypeName = itemType.TypeName,
                IsActive = itemType.IsActive == true
            })
            .ToListAsync(cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSubCategory(
        int id,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1")
        {
            return Forbid();
        }

        var searchTerm = search?.Trim() ?? string.Empty;
        var subcategory = await _context.FwMasterSubCategories
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (subcategory is null)
        {
            return RedirectToAction(nameof(SubCategory), new
            {
                search = searchTerm,
                message = "Subcategory was not found.",
                success = false
            });
        }

        var hasItems = await _context.FwMasterItems
            .AnyAsync(item => item.SubCategoryId == id, cancellationToken);
        if (hasItems)
        {
            return RedirectToAction(nameof(SubCategory), new
            {
                search = searchTerm,
                message = "This subcategory cannot be deleted because items reference it.",
                success = false
            });
        }

        _context.FwMasterSubCategories.Remove(subcategory);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return RedirectToAction(nameof(SubCategory), new
            {
                search = searchTerm,
                message = "This subcategory cannot be deleted because another record references it.",
                success = false
            });
        }

        return RedirectToAction(nameof(SubCategory), new
        {
            search = searchTerm,
            message = "Subcategory deleted.",
            success = true
        });
    }

    private async Task<List<CategoryOptionViewModel>> LoadSubCategoryOptionsAsync(
        int? includeCategoryId,
        CancellationToken cancellationToken)
    {
        return await _context.FwMasterCategories
            .AsNoTracking()
            .Where(category => category.IsActive == true ||
                (includeCategoryId.HasValue && category.Id == includeCategoryId.Value))
            .OrderBy(category => category.CatDescription)
            .Select(category => new CategoryOptionViewModel
            {
                Id = category.Id,
                Name = category.CatDescription,
                IsActive = category.IsActive == true
            })
            .ToListAsync(cancellationToken);
    }

    private async Task<List<SubCategoryManagementRowViewModel>> LoadSubCategoryRowsAsync(
        string searchTerm,
        CancellationToken cancellationToken)
    {
        var query = _context.FwMasterSubCategories.AsNoTracking();
        if (searchTerm.Length > 0)
        {
            query = query.Where(subcategory =>
                EF.Functions.Like(subcategory.SubCatDescription, $"%{searchTerm}%") ||
                (subcategory.Category != null && EF.Functions.Like(subcategory.Category.CatDescription, $"%{searchTerm}%")));
        }

        return await query
            .OrderBy(subcategory => subcategory.Category!.CatDescription)
            .ThenBy(subcategory => subcategory.SubCatDescription)
            .Select(subcategory => new SubCategoryManagementRowViewModel
            {
                Id = subcategory.Id,
                SubCategoryName = subcategory.SubCatDescription,
                CategoryId = subcategory.CategoryId,
                CategoryName = subcategory.Category != null ? subcategory.Category.CatDescription : string.Empty,
                IsActive = subcategory.IsActive == true
            })
            .ToListAsync(cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> AddStock(CancellationToken cancellationToken = default)
    {
        LoadMenusFromSession();
        ViewBag.Godowns = await _context.FwMasterGodowns
            .AsNoTracking()
            .Where(g => g.IsActive == true)
            .OrderBy(g => g.GodownDescription)
            .ToListAsync(cancellationToken);
        ViewBag.Companies = await _context.FwMasterCompanyNames
            .AsNoTracking()
            .Where(c => c.IsActive == true)
            .OrderBy(c => c.CompanyName)
            .ToListAsync(cancellationToken);
        return View();
    }

    [HttpGet]
    public IActionResult ViewStockList()
    {
        LoadMenusFromSession();
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> GetStockList(
        int page = 1,
        int pageSize = 15,
        string? stockFrom = null,
        string? invoiceNo = null,
        int? itemId = null,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = from stock in _context.FwStocks.AsNoTracking()
                    select new StockListRowDto
                    {
                        StockId = stock.StockId,
                        StockFrom = stock.StockFrom,
                        Godown = stock.Godown.GodownDescription,
                        // Stock entries created within the same minute represent the same
                        // received time for the list; ignore seconds and milliseconds so
                        // they can be collapsed by Distinct below.
                        ReceivedDate = stock.CreatedDate
                            .AddSeconds(-stock.CreatedDate.Second)
                            .AddMilliseconds(-stock.CreatedDate.Millisecond),
                        GodownId = stock.GodownId,
                        InvoiceNo = stock.InvoiceNo,
                        ArrivalDate = stock.ArrivalDt,
                        Comments = stock.Comments
                    };

        query = query.Distinct();

        if (!string.IsNullOrWhiteSpace(stockFrom))
        {
            var value = stockFrom.Trim();
            query = query.Where(row => row.StockFrom != null && row.StockFrom.Contains(value));
        }

        if (!string.IsNullOrWhiteSpace(invoiceNo))
        {
            var value = invoiceNo.Trim();
            query = query.Where(row => row.InvoiceNo != null && row.InvoiceNo.Contains(value));
        }

        if (itemId is > 0)
        {
            query = query.Where(row => _context.FwStocks.Any(stock =>
                stock.StockId == row.StockId && stock.ItemId == itemId.Value));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(row => row.StockId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return Json(new StockListResponse
        {
            Data = rows,
            Page = page,
            Total = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize)
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetStockReceipt(long stockId, CancellationToken cancellationToken = default)
    {
        var stocks = await (from row in _context.FwStocks.AsNoTracking()
                            join item in _context.FwMasterItems.AsNoTracking() on row.ItemId equals item.ItemId
                            where row.StockId == stockId
                            select new
                            {
                                stockId = row.StockId,
                                godownId = row.GodownId,
                                itemId = row.ItemId,
                                itemCode = item.ItemCode,
                                itemName = item.ItemName,
                                quantity = row.Quantity,
                                itemTypeId = _context.FwMasterItemsConversions
                                    .Where(conversion => conversion.ItemId == row.ItemId && conversion.IsActive == true)
                                    .Select(conversion => conversion.ItemTypeId)
                                    .FirstOrDefault(),
                                itemTypeName = (from conversion in _context.FwMasterItemsConversions
                                                join type in _context.FwMasterItemTypes on conversion.ItemTypeId equals type.Id
                                                where conversion.ItemId == row.ItemId && conversion.IsActive == true
                                                select type.TypeName).FirstOrDefault(),
                                stockFrom = row.StockFrom,
                                invoiceNo = row.InvoiceNo,
                                arrivalDate = row.ArrivalDt,
                                comments = row.Comments
                            })
            .ToListAsync(cancellationToken);

        return stocks.Count == 0
            ? NotFound(new { message = "Stock entry not found." })
            : Json(new
            {
                stockId,
                godownId = stocks[0].godownId,
                stockFrom = stocks[0].stockFrom,
                invoiceNo = stocks[0].invoiceNo,
                arrivalDate = stocks[0].arrivalDate,
                comments = stocks[0].comments,
                items = stocks.Select(row => new
                {
                    row.itemId,
                    row.itemCode,
                    row.itemName,
                    row.quantity,
                    row.itemTypeId,
                    row.itemTypeName
                })
            });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveStock(
        [FromBody] StockReceiptRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request == null || request.GodownId <= 0 || request.Items.Count == 0)
        {
            return BadRequest(new { message = "Godown and at least one valid stock item are required." });
        }

        if (string.IsNullOrWhiteSpace(request.StockFrom) || string.IsNullOrWhiteSpace(request.InvoiceNo))
        {
            return BadRequest(new { message = "Stock From and Invoice No are required." });
        }

        //if (request.StockId is > 0 && request.Items.Count != 1)
        //{
        //    return BadRequest(new { message = "An existing stock entry can contain only one item." });
        //}

        if (request.Items.GroupBy(item => item.ItemId).Any(group => group.Count() > 1))
        {
            return BadRequest(new { message = "The same item cannot be added more than once in one stock entry." });
        }

        var godownExists = await _context.FwMasterGodowns.AnyAsync(g => g.Id == request.GodownId && g.IsActive == true, cancellationToken);
        var itemIds = request.Items.Select(item => item.ItemId).Distinct().ToArray();
        var itemCount = await _context.FwMasterItems
            .CountAsync(item => itemIds.Contains(item.ItemId) && item.IsActive == true, cancellationToken);
        var conversions = await _context.FwMasterItemsConversions
            .AsNoTracking()
            .Where(row => itemIds.Contains(row.ItemId) && row.IsActive == true)
            .Select(row => new { row.ItemId, row.ItemTypeId, row.QtyPerType })
            .ToListAsync(cancellationToken);

        if (!godownExists || itemCount != itemIds.Length || request.Items.Any(item => item.ItemId <= 0 || item.ItemTypeId <= 0 || item.Quantity <= 0))
        {
            return BadRequest(new { message = "The selected godown or one of the stock items is invalid." });
        }

        var conversionMap = conversions.ToDictionary(row => (row.ItemId, row.ItemTypeId), row => row.QtyPerType.GetValueOrDefault(1));
        if (request.Items.Any(item => !conversionMap.ContainsKey((item.ItemId, item.ItemTypeId)) ||
                                      conversionMap[(item.ItemId, item.ItemTypeId)] <= 0 ||
                                      (!request.IsBaseQuantity || request.StockId is not > 0) &&
                                      item.Quantity > int.MaxValue / conversionMap[(item.ItemId, item.ItemTypeId)]))
        {
            return BadRequest(new { message = "One or more item types are invalid or have a quantity that is too large." });
        }

        var userId = int.TryParse(User.FindFirstValue("UserId"), out var parsedUserId) ? parsedUserId : 0;
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            var nextStockId = (await _context.FwStocks.Select(row => (long?)row.StockId).MaxAsync(cancellationToken) ?? 0) + 1;
            var entryStockId = request.StockId ?? nextStockId;
            var existingStocks = request.StockId is > 0
                ? await _context.FwStocks.Where(row => row.StockId == request.StockId.Value).ToListAsync(cancellationToken)
                : new List<FwStock>();

            if (request.StockId is > 0 && existingStocks.Count == 0)
            {
                throw new InvalidOperationException("Stock entry not found.");
            }

            if (existingStocks.Count > 0 && existingStocks.Any(stock => stock.GodownId != request.GodownId))
            {
                return BadRequest(new { message = "The godown cannot be changed when editing stock." });
            }

            foreach (var item in request.Items)
            {
                var stock = existingStocks.FirstOrDefault(row => row.ItemId == item.ItemId)
                    ?? new FwStock
                    {
                        StockId = entryStockId,
                        CreatedBy = userId,
                        CreatedDate = DateTime.Now
                    };
                var qtyPerType = conversionMap[(item.ItemId, item.ItemTypeId)];

                stock.StockId = entryStockId;
                stock.GodownId = request.GodownId;
                stock.ItemId = item.ItemId;
                stock.Quantity = request.IsBaseQuantity
                    ? item.Quantity
                    : checked(item.Quantity * qtyPerType);
                stock.StockFrom = request.StockFrom.Trim();
                stock.InvoiceNo = request.InvoiceNo.Trim();
                stock.ArrivalDt = request.ArrivalDate;
                stock.Comments = string.IsNullOrWhiteSpace(request.Comments) ? null : request.Comments.Trim();

                if (!existingStocks.Contains(stock))
                {
                    _context.FwStocks.Add(stock);
                }
            }

            var requestedItemIds = request.Items.Select(item => item.ItemId).ToHashSet();
            var deletedStocks = existingStocks
                .Where(stock => !requestedItemIds.Contains(stock.ItemId))
                .ToList();
            if (deletedStocks.Count > 0)
            {
                _context.FwStocks.RemoveRange(deletedStocks);
            }

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Json(new { success = true, stockId = entryStockId });
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            return NotFound(new { message = ex.Message });
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            var loggedUserId = User.FindFirstValue("UserId") ?? "Unknown";
            await _errorLogService.LogErrorAsync(loggedUserId, "MastersController.SaveStock",
                $"StockId={request.StockId}; GodownId={request.GodownId}", exception);
            return StatusCode(500, new { message = "Unable to save stock entry." });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteStock(long stockId, CancellationToken cancellationToken = default)
    {
        var stocks = await _context.FwStocks.Where(row => row.StockId == stockId).ToListAsync(cancellationToken);
        if (stocks.Count == 0)
        {
            return NotFound(new { message = "Stock entry not found." });
        }

        _context.FwStocks.RemoveRange(stocks);
        await _context.SaveChangesAsync(cancellationToken);
        return Json(new { success = true });
    }

    // InventoryCompare and direct stored-proc diagnostics removed — EF-only implementation retained

    [HttpGet]
    public async Task<IActionResult> GetCompanyMargins(int companyId, CancellationToken cancellationToken = default)
    {
        try
        {
            if (companyId <= 0) return Json(new { success = false, message = "Invalid companyId" });

            var comp = await _context.FwMasterCompanyNames
                .AsNoTracking()
                .Where(c => c.Id == companyId && c.IsActive == true)
                .Select(c => new { semi = c.SemiWholeSale ?? 0m, retail = c.Retail ?? 0m })
                .FirstOrDefaultAsync(cancellationToken);

            if (comp == null) return Json(new { success = false, message = "Company not found" });

            return Json(new { success = true, data = new { semiWholeSale = comp.semi, retail = comp.retail } });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error fetching company margins: {ex.Message}");
            return Json(new { success = false, message = "Error fetching company margins" });
        }
    }


    public IActionResult Inventory()
    {
        LoadMenusFromSession();
        ViewBag.CanUpdatePrices = User.FindFirstValue(ClaimTypes.Role) == "1";
        ViewBag.CanManageItems = User.FindFirstValue(ClaimTypes.Role) == "1";
        ViewBag.InventoryTitle = "Inventory";
        ViewBag.InactiveItemsOnly = false;
        return View();
    }

    public IActionResult InactiveItems()
    {
        LoadMenusFromSession();
        ViewBag.CanUpdatePrices = User.FindFirstValue(ClaimTypes.Role) == "1";
        ViewBag.CanManageItems = User.FindFirstValue(ClaimTypes.Role) == "1";
        ViewBag.InventoryTitle = "Inactive Items";
        ViewBag.InactiveItemsOnly = true;
        return View("Inventory");
    }

    [HttpGet]
    public async Task<IActionResult> SuggestItems(
        string? term,
        string? q,
        int? customerType,
        decimal price = 0,
        int? godownId = null,
        bool reservePackedStock = false,
        bool inactiveOnly = false,
        long? billId = null,
        CancellationToken cancellationToken = default)
    {
        var searchTerm = (term ?? q)?.Trim() ?? string.Empty;
        if (searchTerm.Length < 2)
        {
            return Json(new { success = true, data = Array.Empty<object>() });
        }

        var query = _context.FwMasterItems
            .AsNoTracking()
            .Where(item => item.IsActive == !inactiveOnly &&
                (EF.Functions.Like(item.ItemName, $"%{searchTerm}%") ||
                 EF.Functions.Like(item.ItemCode, $"%{searchTerm}%")));

        if (customerType.HasValue)
        {
            query = query.Where(item => item.WholeSalePrice > price &&
                                        item.SemiWholeSalePrice > price &&
                                        item.RetailPrice > price);
        }

        if (godownId is > 0)
        {
            query = query.Where(item => _context.FwStocks.Any(stock =>
                stock.ItemId == item.ItemId && stock.GodownId == godownId.Value && stock.Quantity != 0));
        }

        var matches = await query
            .OrderBy(item => item.ItemName)
            .Take(15)
            .Select(item => new
            {
                item.ItemId,
                item.ItemCode,
                item.ItemName,
                item.ItemType,
                item.ConversionId,
                TypeName = item.ItemTypeNavigation.TypeName,
                QtyPerType = _context.FwMasterItemsConversions
                    .Where(conversion => conversion.ItemId == item.ItemId &&
                                         conversion.ItemTypeId == item.ItemType &&
                                         conversion.IsActive == true)
                    .Select(conversion => conversion.QtyPerType)
                    .FirstOrDefault() ?? 1,
                ItemPrice = customerType == 2 ? item.SemiWholeSalePrice :
                    customerType == 3 ? item.RetailPrice : item.WholeSalePrice,
                Cgst = item.Hsnid.HasValue
                    ? _context.FwMasterHsns.Where(hsn => hsn.Hsnid == item.Hsnid.Value).Select(hsn => (decimal?)hsn.Cgst).FirstOrDefault() ?? 0m
                    : 0m,
                Sgst = item.Hsnid.HasValue
                    ? _context.FwMasterHsns.Where(hsn => hsn.Hsnid == item.Hsnid.Value).Select(hsn => (decimal?)hsn.Sgst).FirstOrDefault() ?? 0m
                    : 0m,
                Igst = item.Hsnid.HasValue
                    ? _context.FwMasterHsns.Where(hsn => hsn.Hsnid == item.Hsnid.Value).Select(hsn => (decimal?)hsn.Igst).FirstOrDefault() ?? 0m
                    : 0m,
                StockQuantity = _context.FwStocks
                    .Where(stock => stock.ItemId == item.ItemId && (!godownId.HasValue || stock.GodownId == godownId.Value))
                    .Select(stock => (int?)stock.Quantity).Sum() ?? 0
            })
            .ToListAsync(cancellationToken);

        var itemIds = matches.Select(item => item.ItemId).ToArray();
        var conversionIds = matches
            .Where(item => item.ConversionId.HasValue)
            .Select(item => item.ConversionId!.Value)
            .Distinct()
            .ToArray();
        var conversionRows = await (from itemConversion in _context.FwMasterItemsConversions.AsNoTracking()
                                    join conversion in _context.FwMasterConversions.AsNoTracking()
                                        on itemConversion.ItemTypeId equals conversion.ItemTypeId
                                    join itemType in _context.FwMasterItemTypes.AsNoTracking()
                                        on itemConversion.ItemTypeId equals itemType.Id
                                    join item in _context.FwMasterItems.AsNoTracking()
                                        on itemConversion.ItemId equals item.ItemId
                                    where itemIds.Contains(itemConversion.ItemId) &&
                                          item.ConversionId.HasValue && conversionIds.Contains(item.ConversionId.Value) &&
                                          conversion.ConversionId == item.ConversionId.Value &&
                                          itemConversion.IsActive == true
                                    orderby itemConversion.ItemId, conversion.ItemOrder
                                    select new
                                    {
                                        itemConversion.ItemId,
                                        itemConversion.ItemTypeId,
                                        itemConversion.QtyPerType,
                                        conversion.ItemOrder,
                                        itemType.TypeName
                                    }).ToListAsync(cancellationToken);
        var conversionTypeSummaries = conversionRows
            .GroupBy(row => row.ItemId)
            .ToDictionary(
                group => group.Key,
                group => string.Join(", ", group
                    .GroupBy(row => row.ItemTypeId)
                    .Select(typeGroup => typeGroup.First())
                    .OrderBy(row => row.ItemOrder)
                    .Select(row => $"{row.TypeName} ({row.QtyPerType.GetValueOrDefault(1).ToString("N0")})")));
        var reservedByItem = reservePackedStock && itemIds.Length > 0
            ? await _context.FwBillsItems.AsNoTracking()
                .Where(row => itemIds.Contains(row.ItemId) && row.IsPacked == true &&
                              (!billId.HasValue || row.BillId != billId.Value))
                .GroupBy(row => row.ItemId)
                .Select(group => new { ItemId = group.Key, Quantity = group.Sum(row => row.Quantity) })
                .ToDictionaryAsync(row => row.ItemId, row => row.Quantity, cancellationToken)
            : new Dictionary<int, int>();

        Dictionary<int, int> availableByItem;
        if (reservePackedStock && itemIds.Length > 0)
        {
            var stockByGodown = await _context.FwStocks.AsNoTracking()
                .Where(stock => itemIds.Contains(stock.ItemId) && (!godownId.HasValue || stock.GodownId == godownId.Value))
                .GroupBy(stock => new { stock.ItemId, stock.GodownId })
                .Select(group => new { group.Key.ItemId, Quantity = group.Sum(stock => stock.Quantity) })
                .ToListAsync(cancellationToken);
            availableByItem = stockByGodown.GroupBy(row => row.ItemId)
                .ToDictionary(group => group.Key,
                    group => group.Sum(row => Math.Max(row.Quantity - reservedByItem.GetValueOrDefault(row.ItemId), 0)));
        }
        else
        {
            availableByItem = matches.ToDictionary(item => item.ItemId, item => item.StockQuantity);
        }

        var options = matches.Select(item => new
        {
            id = item.ItemId,
            label = $"{item.ItemName} ({item.ItemCode})",
            value = item.ItemName,
            itemId = item.ItemId,
            itemCode = item.ItemCode,
            itemName = item.ItemName,
            itemType = item.ItemType,
            typeName = item.TypeName,
            conversionTypeSummary = conversionTypeSummaries.GetValueOrDefault(item.ItemId, string.Empty),
            itemPrice = item.ItemPrice,
            stockPosition = GetItemStockDescriptionRequest(_context, item.ItemId, item.StockQuantity),
            cgst = item.Cgst,
            sgst = item.Sgst,
            igst = item.Igst,
            stockQuantity = item.StockQuantity,
            physicalStockQuantity = item.StockQuantity,
            reservedQuantity = reservedByItem.GetValueOrDefault(item.ItemId),
            availableQuantity = availableByItem.GetValueOrDefault(item.ItemId)
        });

        return Json(new { success = true, data = options });
    }

    [HttpGet]
    public async Task<IActionResult> SuggestCompanies(string? term, CancellationToken cancellationToken)
    {
        var searchTerm = term?.Trim() ?? string.Empty;
        var options = await _context.FwMasterCompanyNames
            .AsNoTracking()
            .Where(company => company.IsActive == true &&
                (searchTerm.Length == 0 || EF.Functions.Like(company.CompanyName, $"%{searchTerm}%")))
            .OrderBy(company => company.CompanyName)
            .Take(15)
            .Select(company => new InventoryAutocompleteOptionDto
            {
                Id = company.Id,
                Label = company.CompanyName,
                Value = company.CompanyName,
                SemiWholeSaleMargin = company.SemiWholeSale,
                RetailMargin = company.Retail
            })
            .ToListAsync(cancellationToken);

        return Json(options);
    }

    [HttpGet]
    public async Task<IActionResult> SuggestCategories(string? term, CancellationToken cancellationToken)
    {
        var searchTerm = term?.Trim() ?? string.Empty;
        var options = await _context.FwMasterCategories
            .AsNoTracking()
            .Where(category => category.IsActive == true &&
                (searchTerm.Length == 0 || EF.Functions.Like(category.CatDescription, $"%{searchTerm}%")))
            .OrderBy(category => category.CatDescription)
            .Take(15)
            .Select(category => new InventoryAutocompleteOptionDto
            {
                Id = category.Id,
                Label = category.CatDescription,
                Value = category.CatDescription
            })
            .ToListAsync(cancellationToken);

        return Json(options);
    }

    [HttpGet]
    public async Task<IActionResult> SuggestSubcategories(
        string? term,
        int? categoryId,
        CancellationToken cancellationToken)
    {
        var searchTerm = term?.Trim() ?? string.Empty;
        var query = _context.FwMasterSubCategories
            .AsNoTracking()
            .Where(subcategory => subcategory.IsActive == true);

        if (categoryId is > 0)
        {
            query = query.Where(subcategory => subcategory.CategoryId == categoryId);
        }

        if (searchTerm.Length > 0)
        {
            query = query.Where(subcategory => EF.Functions.Like(subcategory.SubCatDescription, $"%{searchTerm}%"));
        }

        var options = await query
            .OrderBy(subcategory => subcategory.SubCatDescription)
            .Take(15)
            .Select(subcategory => new InventoryAutocompleteOptionDto
            {
                Id = subcategory.Id,
                Label = subcategory.SubCatDescription,
                Value = subcategory.SubCatDescription
            })
            .ToListAsync(cancellationToken);

        return Json(options);
    }

    [HttpGet]
    public async Task<IActionResult> SuggestItemTypes(string? term, int? itemId, CancellationToken cancellationToken = default)
    {
        var searchTerm = term?.Trim() ?? string.Empty;
        List<InventoryAutocompleteOptionDto> options;
        if (itemId is > 0)
        {
            options = await (from itemConversion in _context.FwMasterItemsConversions.AsNoTracking()
                             join item in _context.FwMasterItems.AsNoTracking() on itemConversion.ItemId equals item.ItemId
                             join type in _context.FwMasterItemTypes.AsNoTracking() on itemConversion.ItemTypeId equals type.Id
                             from conversion in _context.FwMasterConversions.AsNoTracking()
                             where itemConversion.ItemId == itemId.Value && itemConversion.IsActive == true && type.IsActive == true &&
                                   item.ConversionId.HasValue && conversion.ConversionId == item.ConversionId.Value &&
                                   conversion.ItemTypeId == itemConversion.ItemTypeId &&
                                   (searchTerm.Length == 0 || EF.Functions.Like(type.TypeName, $"%{searchTerm}%"))
                             select new InventoryAutocompleteOptionDto
                             {
                                 Id = type.Id,
                                 ItemTypeId = type.Id,
                                 TypeName = type.TypeName,
                                 Label = type.TypeName + " (" + (itemConversion.QtyPerType ?? 0) + ")",
                                 Value = type.TypeName,
                                 QtyPerType = itemConversion.QtyPerType ?? 0,
                                 ItemOrder = conversion.ItemOrder
                             }).Distinct().OrderBy(option => option.ItemOrder).Take(15).ToListAsync(cancellationToken);
        }
        else
        {
            options = await _context.FwMasterItemTypes.AsNoTracking()
                .Where(type => type.IsActive == true &&
                               (searchTerm.Length == 0 || EF.Functions.Like(type.TypeName, $"%{searchTerm}%")))
                .OrderBy(type => type.TypeName).Take(15)
                .Select(type => new InventoryAutocompleteOptionDto
                {
                    Id = type.Id,
                    ItemTypeId = type.Id,
                    TypeName = type.TypeName,
                    Label = type.TypeName,
                    Value = type.TypeName
                }).ToListAsync(cancellationToken);
        }
        return Json(new { success = true, data = options });
    }

    [HttpGet]
    public async Task<IActionResult> SuggestConversions(string? term, CancellationToken cancellationToken = default)
    {
        var searchTerm = term?.Trim() ?? string.Empty;
        var options = await _context.FwMasterConversions.AsNoTracking()
            .Where(row => row.IsActive == true && (searchTerm.Length == 0 || EF.Functions.Like(row.ConversionName, $"%{searchTerm}%")))
            .GroupBy(row => row.ConversionId)
            .Select(group => new InventoryAutocompleteOptionDto
            {
                Id = group.Key,
                Label = group.Max(row => row.ConversionName),
                Value = group.Max(row => row.ConversionName)
            })
            .OrderBy(option => option.Label).Take(15)
            .ToListAsync(cancellationToken);
        return Json(options);
    }

    [HttpGet]
    public async Task<IActionResult> SuggestHsns(string? term, CancellationToken cancellationToken = default)
    {
        var searchTerm = term?.Trim() ?? string.Empty;
        var options = await _context.FwMasterHsns.AsNoTracking()
            .Where(row => row.IsActive == true && row.Hsnid <= int.MaxValue &&
                          (searchTerm.Length == 0 || EF.Functions.Like(row.Hsncode, $"%{searchTerm}%")))
            .OrderBy(row => row.Hsncode).Take(15)
            .Select(row => new InventoryAutocompleteOptionDto { Id = (int)row.Hsnid, Label = row.Hsncode, Value = row.Hsncode })
            .ToListAsync(cancellationToken);
        return Json(options);
    }

    [HttpGet]
    public async Task<IActionResult> SuggestGodowns(string? term, CancellationToken cancellationToken = default)
    {
        var searchTerm = term?.Trim() ?? string.Empty;
        var options = await _context.FwMasterGodowns.AsNoTracking()
            .Where(row => (row.IsActive == null || row.IsActive == true) &&
                          (searchTerm.Length == 0 || EF.Functions.Like(row.GodownDescription, $"%{searchTerm}%")))
            .OrderBy(row => row.GodownDescription).Take(15)
            .Select(row => new InventoryAutocompleteOptionDto { Id = row.Id, Label = row.GodownDescription, Value = row.GodownDescription, Address = row.Address ?? string.Empty })
            .ToListAsync(cancellationToken);
        return Json(options);
    }

    [HttpGet]
    public async Task<IActionResult> InventoryData(
        int page = 1,
        int pageSize = 20,
        string? itemName = null,
        int? itemId = null,
        int? companyId = null,
        int? categoryId = null,
        int? subcategoryId = null,
        bool inactiveOnly = false,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaximumPageSize);

        var query = _context.FwMasterItems
            .AsNoTracking()
            .Where(item => item.IsActive == !inactiveOnly);

        if (itemId is > 0)
        {
            query = query.Where(item => item.ItemId == itemId.Value);
        }
        else if (!string.IsNullOrWhiteSpace(itemName))
        {
            var searchTerm = itemName.Trim();
            query = query.Where(item => EF.Functions.Like(item.ItemName, $"%{searchTerm}%") ||
                                        EF.Functions.Like(item.ItemCode, $"%{searchTerm}%"));
        }

        if (companyId is > 0)
        {
            query = query.Where(item => item.CompanyId == companyId.Value);
        }

        if (categoryId is > 0)
        {
            query = query.Where(item => item.CategoryId == categoryId.Value);
        }

        if (subcategoryId is > 0)
        {
            query = query.Where(item => item.SubCategoryId == subcategoryId.Value);
        }

        var total = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, totalPages);
        var skip = (page - 1) * pageSize;

        var selectedItems = await query
            .OrderBy(item => item.ItemCode)
            .ThenBy(item => item.ItemId)
            .Skip(skip)
            .Take(pageSize)
            .Select(item => new
            {
                item.ItemId,
                item.ItemCode,
                item.ItemName,
                item.WholeSalePrice,
                item.SemiWholeSalePrice,
                item.RetailPrice,
                item.ConversionId,
                item.CompanyId,
                SemiWholeSaleMargin = item.Company.SemiWholeSale ?? 0m,
                RetailMargin = item.Company.Retail ?? 0m,
                CompanyName = item.Company.CompanyName,
                CategoryName = item.Category.CatDescription,
                SubCategoryName = item.SubCategory.SubCatDescription,
                StockQuantity = _context.FwStocks
                    .Where(stock => stock.ItemId == item.ItemId)
                    .Select(stock => (int?)stock.Quantity)
                    .Sum() ?? 0,
                PackedQuantity = _context.FwBillsItems
                    .Where(billItem => billItem.ItemId == item.ItemId && billItem.IsPacked == true)
                    .Select(billItem => (int?)billItem.Quantity)
                    .Sum() ?? 0,
            })
            .ToListAsync(cancellationToken);

        var selectedItemIds = selectedItems.Select(item => item.ItemId).ToArray();
        // The original single-query join could not be translated by EF Core in some schemas.
        // Load the minimal data in separate queries and perform the join in-memory to avoid translation issues
        var conversionRows = new List<InventoryConversionDescriptionRow>();
        // prepare holders for conversion metadata used later
        List<(int ConversionId, int ItemOrder, int ItemTypeId)> conversions = new();
        List<WebApp.Models.FwMasterItemType> itemTypes = new();
        if (selectedItemIds.Length > 0)
        {
            // load item conversions for selected items
            var itemConversions = await _context.FwMasterItemsConversions
                .AsNoTracking()
                .Where(ic => selectedItemIds.Contains(ic.ItemId))
                .ToListAsync(cancellationToken);

            // load the conversion records that might be referenced by these items
            var conversionIdsForItems = selectedItems
                .Where(si => si.ConversionId.HasValue)
                .Select(si => si.ConversionId!.Value)
                .Distinct()
                .ToArray();

            if (conversionIdsForItems.Length == 0)
            {
                conversions = new List<(int ConversionId, int ItemOrder, int ItemTypeId)>();
            }
            else
            {
                conversions = (await _context.FwMasterConversions
                    .AsNoTracking()
                    .Where(c => conversionIdsForItems.Contains(c.ConversionId))
                    .Select(c => new { c.ConversionId, c.ItemOrder, c.ItemTypeId })
                    .ToListAsync(cancellationToken))
                    .Select(x => (x.ConversionId, x.ItemOrder, x.ItemTypeId))
                    .ToList();
            }

            // load item types referenced by the item conversions
            var itemTypeIds = itemConversions.Select(ic => ic.ItemTypeId).Distinct().ToArray();
            itemTypes = itemTypeIds.Length == 0
                ? new List<WebApp.Models.FwMasterItemType>()
                : await _context.FwMasterItemTypes
                    .AsNoTracking()
                    .Where(t => itemTypeIds.Contains(t.Id))
                    .ToListAsync(cancellationToken);

            // perform the join in memory
            foreach (var ic in itemConversions)
            {
                var selItem = selectedItems.FirstOrDefault(si => si.ItemId == ic.ItemId);
                if (selItem == null || selItem.ConversionId == null) continue;

                var type = itemTypes.FirstOrDefault(t => t.Id == ic.ItemTypeId);
                var typeName = type?.TypeName ?? string.Empty;
                foreach (var conv in conversions.Where(c => c.ConversionId == selItem.ConversionId.Value && c.ItemTypeId == ic.ItemTypeId))
                {
                    conversionRows.Add(new InventoryConversionDescriptionRow(
                        ic.ItemId,
                        ic.ItemTypeId,
                        ic.QtyPerType,
                        conv.ItemOrder,
                        typeName));
                }
            }

            // ensure deterministic ordering and deduplication (record equality works)
            conversionRows = conversionRows.Distinct()
                .OrderBy(r => r.ItemId)
                .ThenBy(r => r.ItemOrder)
                .ToList();
        }

        var conversionsByItem = conversionRows
            .GroupBy(row => row.ItemId)
            .ToDictionary(group => group.Key, group => group.ToList());

        // Build lookups for conversions by ConversionId (from FwMasterConversions query) and item types
        var conversionsByConversionId = conversions
            .GroupBy(c => c.ConversionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var itemTypesLookup = itemTypes.ToDictionary(t => t.Id, t => t);

        var conversionIds = selectedItems
            .Where(item => item.ConversionId.HasValue)
            .Select(item => item.ConversionId!.Value)
            .Distinct()
            .ToArray();

        var conversionNames = new Dictionary<int, string>();
        if (conversionIds.Length > 0)
        {
            var conversionRecords = await _context.FwMasterConversions
                .AsNoTracking()
                .Where(conversion => conversionIds.Contains(conversion.ConversionId))
                .Select(conversion => new { conversion.ConversionId, conversion.ConversionName })
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var record in conversionRecords)
            {
                if (!conversionNames.ContainsKey(record.ConversionId))
                {
                    conversionNames[record.ConversionId] = record.ConversionName;
                }
            }
        }

        var rows = selectedItems.Select((item, index) =>
    {
        var netStock = item.StockQuantity - item.PackedQuantity;
        var itemConversions = conversionsByItem.GetValueOrDefault(item.ItemId) ?? new List<InventoryConversionDescriptionRow>();
        var firstLevelRow = itemConversions.OrderBy(c => c.ItemOrder).FirstOrDefault();
        var firstLevelDivisor = firstLevelRow?.QtyPerType.GetValueOrDefault() ?? 1;
        if (firstLevelDivisor == 0)
        {
            firstLevelDivisor = 1;
        }

        // QtyPerType: first conversion row per ItemId ordered by ItemTypeId (ROW_NUMBER partition semantics)
        var firstRow = itemConversions.OrderBy(c => c.ItemOrder).FirstOrDefault();
        var qtyPerTypeForContains = firstRow?.QtyPerType;

        // Unit label selection: prefer FwMasterConversions row with ItemOrder == 2 for the item's ConversionId.
        // Use the preloaded conversions list (conversionsByConversionId) to find the ItemTypeId, then lookup TypeName.
        string? stockDisplayType = null;
        if (item.ConversionId.HasValue && conversionsByConversionId.TryGetValue(item.ConversionId.Value, out var convList) && convList.Count > 0)
        {
            // try to find ItemOrder == 2 first
            var convOrder2 = convList.FirstOrDefault(c => c.ItemOrder == convList.Max(e => e.ItemOrder));
            if (!convOrder2.Equals(default))
            {
                itemTypesLookup.TryGetValue(convOrder2.ItemTypeId, out var it);
                stockDisplayType = it?.TypeName;
            }

            // fallback: lowest ItemOrder in convList
            if (stockDisplayType == null)
            {
                var fallback = convList.OrderBy(c => c.ItemOrder).FirstOrDefault();
                if (!fallback.Equals(default))
                {
                    itemTypesLookup.TryGetValue(fallback.ItemTypeId, out var it2);
                    stockDisplayType = it2?.TypeName;
                }
            }
        }

        string contains;
        if (qtyPerTypeForContains.HasValue && !string.IsNullOrWhiteSpace(stockDisplayType))
        {
            contains = $"{qtyPerTypeForContains.Value} {stockDisplayType}'s";
        }
        else if (item.ConversionId.HasValue && conversionNames.TryGetValue(item.ConversionId.Value, out var convName) && !string.IsNullOrWhiteSpace(convName))
        {
            contains = $"1 {convName}";
        }
        else
        {
            contains = string.Empty;
        }

        return new InventoryRowDto
        {
            SlNo = skip + index + 1,
            ItemId = item.ItemId,
            ItemCode = item.ItemCode,
            ItemName = item.ItemName,
            StockPosition = ItemTypeDescriptionHelper.GetItemTypewiseDescription(_context, item.ItemId, netStock),
            FirstLevelQuantity = firstLevelRow is null ? 0 : Math.Max(0, netStock) / firstLevelDivisor,
            FirstLevelUnit = firstLevelRow?.TypeName ?? string.Empty,
            WholeSalePrice = item.WholeSalePrice,
            SemiWholeSalePrice = item.SemiWholeSalePrice,
            RetailPrice = item.RetailPrice,
            CompanyId = item.CompanyId,
            SemiWholeSaleMargin = item.SemiWholeSaleMargin,
            RetailMargin = item.RetailMargin,
            CompanyName = item.CompanyName,
            CategoryName = item.CategoryName,
            SubCategoryName = item.SubCategoryName,
            ConversionName = item.ConversionId.HasValue && conversionNames.TryGetValue(item.ConversionId.Value, out var name)
                ? name
                : string.Empty,
            Contains = contains,
            ConversionId = item.ConversionId
        };
    }).ToList();

        return Json(new InventoryGridResponseDto
        {
            Data = rows,
            Page = page,
            TotalPages = totalPages,
            Total = total
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateInventoryPrices(
        [FromBody] List<InventoryPriceUpdateDto>? items,
        CancellationToken cancellationToken)
    {
        if (User.FindFirstValue(ClaimTypes.Role) != "1")
        {
            return Forbid();
        }

        if (items is null || items.Count == 0)
        {
            return BadRequest(new { message = "No modified inventory rows were supplied." });
        }

        if (items.Any(item => item.ItemId <= 0 ||
                              item.WholeSalePrice < 0 || item.WholeSalePrice > MaximumPrice ||
                              item.SemiWholeSalePrice < 0 || item.SemiWholeSalePrice > MaximumPrice ||
                              item.RetailPrice < 0 || item.RetailPrice > MaximumPrice) ||
            items.Select(item => item.ItemId).Distinct().Count() != items.Count)
        {
            return BadRequest(new { message = "One or more inventory prices are invalid." });
        }

        var itemIds = items.Select(item => item.ItemId).ToArray();
        var entities = await _context.FwMasterItems
            .Where(item => itemIds.Contains(item.ItemId) && item.IsActive == true)
            .ToDictionaryAsync(item => item.ItemId, cancellationToken);

        if (entities.Count != items.Count)
        {
            return NotFound(new { message = "One or more inventory items were not found." });
        }

        // Prepare a DataTable for TVP parameter
        var table = new DataTable();
        table.Columns.Add(new DataColumn("RowId", typeof(int)));
        table.Columns.Add(new DataColumn("ItemId", typeof(int)));
        table.Columns.Add(new DataColumn("WholeSalePrice", typeof(decimal)));
        table.Columns.Add(new DataColumn("SemiWholeSalePrice", typeof(decimal)));
        table.Columns.Add(new DataColumn("RetailPrice", typeof(decimal)));

        var rowId = 1;
        foreach (var update in items)
        {
            table.Rows.Add(rowId++, update.ItemId, update.WholeSalePrice, update.SemiWholeSalePrice, update.RetailPrice);
        }

        // Execute stored procedure USP_DML_Items_Price with TVP parameter and an output Result
        var conn = _context.Database.GetDbConnection();
        try
        {
            if (conn.State != ConnectionState.Open) await conn.OpenAsync(cancellationToken);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "USP_DML_Items_Price";
            cmd.CommandType = CommandType.StoredProcedure;

            var tvpParam = new SqlParameter("@P_TVP_Items_Update", SqlDbType.Structured)
            {
                TypeName = "dbo.TVP_Items_Update",
                Value = table
            };
            cmd.Parameters.Add(tvpParam);

            var outParam = new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
            cmd.Parameters.Add(outParam);
            var dbCmd = (DbCommand)cmd;
            await dbCmd.ExecuteNonQueryAsync(cancellationToken);

            var result = outParam.Value != DBNull.Value ? Convert.ToInt32(outParam.Value) : 0;
            if (result > 0)
            {
                return Ok(new { message = "Inventory prices updated successfully." });
            }
            else
            {
                return StatusCode(500, new { message = "Stored procedure reported failure updating prices." });
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error executing price update stored proc: {ex.Message}");
            return StatusCode(500, new { message = "Error updating inventory prices." });
        }
        finally
        {
            if (conn.State == ConnectionState.Open) conn.Close();
        }
    }

    private static string FormatStockPosition(
        int quantity,
        IReadOnlyList<InventoryConversionDescriptionRow> conversions)
    {
        if (quantity <= 0 || conversions.Count == 0)
        {
            return string.Empty;
        }

        var balance = quantity;
        var parts = new List<string>(conversions.Count);
        foreach (var conversion in conversions.OrderBy(row => row.ItemOrder))
        {
            var quantityPerType = conversion.QtyPerType.GetValueOrDefault();
            var divisor = quantityPerType == 0 ? 1 : quantityPerType;
            var convertedQuantity = balance / divisor;
            balance %= divisor;
            // Match legacy formatting (e.g., "Case's", "Box's") including apostrophe
            parts.Add($"{convertedQuantity} {conversion.TypeName}'s");
        }

        return string.Join(" ", parts);
    }

    private sealed record InventoryConversionDescriptionRow(
        int ItemId,
        int ItemTypeId,
        int? QtyPerType,
        int ItemOrder,
        string TypeName);
}
