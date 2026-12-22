using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Security.Claims;
using WebApp.Helpers;
using WebApp.Models;
using WebApp.Services;
using WebApp.Services.Pdf;

namespace WebApp.Controllers
{
    [Authorize]
    public class ReportsController : BaseController
    {
        private readonly SsgtContext _context;
        private readonly IErrorLogService _errorLogService;
        private readonly HsnReportPdfService _hsnReportPdfService;
        private readonly TaxAmountReportPdfService _taxAmountReportPdfService;
        private readonly DispatchedReportPdfService _dispatchedReportPdfService;

        public ReportsController(
            SsgtContext context,
            IMenuService menuService,
            IErrorLogService errorLogService,
            HsnReportPdfService hsnReportPdfService,
            TaxAmountReportPdfService taxAmountReportPdfService,
            DispatchedReportPdfService dispatchedReportPdfService)
        {
            _context = context;
            _errorLogService = errorLogService;
            _hsnReportPdfService = hsnReportPdfService;
            _taxAmountReportPdfService = taxAmountReportPdfService;
            _dispatchedReportPdfService = dispatchedReportPdfService;
        }

        [HttpGet]
        public async Task<IActionResult> StockTrend(CancellationToken cancellationToken = default)
        {
            LoadMenusFromSession();
            ViewBag.CustomerTypes = await _context.FwMasterCustomerTypes
                .AsNoTracking()
                .Where(type => type.IsActive == true)
                .OrderBy(type => type.TypeId)
                .Select(type => new StockTrendCustomerTypeDto
                {
                    TypeId = type.TypeId,
                    CustomerTypeName = type.CustTypeName
                })
                .ToListAsync(cancellationToken);
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> GetStockTrend(
            DateTime? fromDate,
            DateTime? toDate,
            int? customerType,
            int page = 1,
            int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            if (!fromDate.HasValue || !toDate.HasValue)
                return BadRequest(new { message = "Select both a from date and a to date." });

            var startDate = fromDate.Value.Date;
            if (startDate > toDate.Value.Date)
                return BadRequest(new { message = "From date must not be after to date." });
            var endDateExclusive = toDate.Value.Date.AddDays(1);

            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = from bill in _context.FwBills.AsNoTracking()
                        join customer in _context.FwMasterCustomers.AsNoTracking()
                            on bill.CustomerId equals customer.CustomerId
                        where bill.CreatedDate >= startDate && bill.CreatedDate < endDateExclusive
                        select new { bill, customer };

            if (customerType is > 0)
                query = query.Where(row => row.bill.CustomerType == customerType.Value);

            var total = await query.CountAsync(cancellationToken);
            var totalBillAmount = await query.SumAsync(row => row.bill.TotalBillAmount ?? 0m, cancellationToken);
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            page = Math.Min(page, totalPages);

            var data = await query
                .OrderByDescending(row => row.bill.CreatedDate)
                .ThenByDescending(row => row.bill.BillId)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(row => new StockTrendRowDto
                {
                    SlNo = (page - 1) * pageSize + 1,
                    BillNo = row.bill.BillNo ?? string.Empty,
                    CustomerName = row.customer.Name ?? string.Empty,
                    BillDate = row.bill.CreatedDate,
                    TotalBillAmount = row.bill.TotalBillAmount ?? 0m
                })
                .ToListAsync(cancellationToken);

            for (var index = 0; index < data.Count; index++)
                data[index].SlNo += index;

            return Json(new StockTrendResponseDto
            {
                Data = data,
                Page = page,
                TotalPages = totalPages,
                Total = total,
                TotalBillAmount = totalBillAmount
            });
        }

        [HttpGet]
        public IActionResult HsnReport()
        {
            LoadMenusFromSession();
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> GetHsnReport(
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken cancellationToken = default)
        {
            if (!fromDate.HasValue || !toDate.HasValue)
                return BadRequest(new { message = "Select both a from date and a to date." });

            var startDate = fromDate.Value.Date;
            var endDate = toDate.Value.Date;
            if (startDate > endDate)
                return BadRequest(new { message = "From date must not be after to date." });

            try
            {
                var (shopName, rows) = await LoadHsnReportDataAsync(startDate, endDate, cancellationToken);
                var grandTotal = rows.Sum(r => r.InvoicePrice);

                return Json(new HsnReportResponseDto
                {
                    ShopName = shopName,
                    FromDate = startDate,
                    ToDate = endDate,
                    Data = rows,
                    TotalInvoicePrice = grandTotal
                });
            }
            catch (Exception ex)
            {
                var userId = User?.FindFirst("UserId")?.Value ?? User?.Identity?.Name ?? "Unknown";
                await _errorLogService.LogErrorAsync(
                    userId,
                    "ReportsController.GetHsnReport",
                    $"FromDate={startDate:yyyy-MM-dd}, ToDate={endDate:yyyy-MM-dd}",
                    ex);
                return StatusCode(500, new { message = "Unable to load HSN report data." });
            }
        }

        [HttpGet]
        public async Task<IActionResult> PreviewHsnReportPdf(
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken cancellationToken = default)
        {
            if (!fromDate.HasValue || !toDate.HasValue)
                return BadRequest("Select both a from date and a to date.");

            var startDate = fromDate.Value.Date;
            var endDate = toDate.Value.Date;
            if (startDate > endDate)
                return BadRequest("From date must not be after to date.");

            try
            {
                var (shopName, rows) = await LoadHsnReportDataAsync(startDate, endDate, cancellationToken);
                var groups = rows
                    .GroupBy(r => r.HsnCode)
                    .Select(g => new HsnReportGroupDto
                    {
                        HsnCode = g.Key,
                        Items = g.ToList(),
                        HsnTotal = g.Sum(x => x.InvoicePrice)
                    })
                    .ToList();

                var pdfModel = new HsnReportPdfModel
                {
                    ShopName = shopName,
                    FromDate = startDate,
                    ToDate = endDate,
                    PrintDate = DateTime.Today,
                    Groups = groups,
                    GrandTotal = rows.Sum(r => r.InvoicePrice)
                };

                var bytes = _hsnReportPdfService.GeneratePdf(pdfModel);
                return File(bytes, "application/pdf", fileDownloadName: null);
            }
            catch (Exception ex)
            {
                var userId = User?.FindFirst("UserId")?.Value ?? User?.Identity?.Name ?? "Unknown";
                await _errorLogService.LogErrorAsync(
                    userId,
                    "ReportsController.PreviewHsnReportPdf",
                    $"FromDate={startDate:yyyy-MM-dd}, ToDate={endDate:yyyy-MM-dd}",
                    ex);
                return StatusCode(500);
            }
        }

        private async Task<(string ShopName, List<HsnReportRowDto> Rows)> LoadHsnReportDataAsync(
            DateTime startDate,
            DateTime endDate,
            CancellationToken cancellationToken)
        {
            var shop = await _context.FwShopDetails
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken);
            var shopName = shop?.ShopName ?? string.Empty;

            var spRows = await _context.HsnReportRows
                .FromSqlRaw("EXEC dbo.GET_RPT_HSN @FromDate = {0}, @ToDate = {1}", startDate, endDate)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var rows = spRows
                .Select(r => new HsnReportRowDto
                {
                    HsnCode = (r.HSNCode ?? string.Empty).Trim(),
                    TypeName = (r.TypeName ?? string.Empty).Trim(),
                    Quantity = r.Quantity ?? 0,
                    InvoicePrice = r.InvoicePrice ?? 0m
                })
                .OrderBy(r => r.HsnCode, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.TypeName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return (shopName, rows);
        }

        [HttpGet]
        public async Task<IActionResult> CustomerDetails(CancellationToken cancellationToken = default)
        {
            LoadMenusFromSession();
            ViewBag.CustomerTypes = await _context.FwMasterCustomerTypes
                .AsNoTracking()
                .Where(type => type.IsActive == true)
                .OrderBy(type => type.TypeId)
                .Select(type => new StockTrendCustomerTypeDto
                {
                    TypeId = type.TypeId,
                    CustomerTypeName = type.CustTypeName
                })
                .ToListAsync(cancellationToken);
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> GetCustomerDetails(
            string? name,
            string? mobile,
            int? customerType,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var rows = new List<CustomerDetailsRowDto>();
                var conn = _context.Database.GetDbConnection();
                var wasOpen = conn.State == ConnectionState.Open;
                if (!wasOpen)
                    await _context.Database.OpenConnectionAsync(cancellationToken);

                try
                {
                    await using var cmd = conn.CreateCommand();
                    cmd.CommandText = "dbo.USP_GET_Customers";
                    cmd.CommandType = CommandType.StoredProcedure;

                    await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        rows.Add(new CustomerDetailsRowDto
                        {
                            SlNo = reader["SlNo"] == DBNull.Value ? 0 : Convert.ToInt64(reader["SlNo"]),
                            CustomerName = reader["CustomerName"]?.ToString()?.Trim() ?? string.Empty,
                            Address = reader["Address"]?.ToString()?.Trim() ?? string.Empty,
                            Mobile = reader["Mobile"] == DBNull.Value ? string.Empty : reader["Mobile"].ToString()?.Trim() ?? string.Empty,
                            CustomerType = reader["CustomerType"]?.ToString()?.Trim() ?? string.Empty,
                            CustomerTypeId = reader["CustomerTypeId"] == DBNull.Value ? 0 : Convert.ToInt32(reader["CustomerTypeId"])
                        });
                    }
                }
                finally
                {
                    if (!wasOpen)
                        await _context.Database.CloseConnectionAsync();
                }

                IEnumerable<CustomerDetailsRowDto> filtered = rows;
                if (!string.IsNullOrWhiteSpace(name))
                {
                    var nameFilter = name.Trim();
                    filtered = filtered.Where(r => r.CustomerName.Contains(nameFilter, StringComparison.OrdinalIgnoreCase));
                }
                if (!string.IsNullOrWhiteSpace(mobile))
                {
                    var mobileFilter = mobile.Trim();
                    filtered = filtered.Where(r => r.Mobile.Contains(mobileFilter, StringComparison.OrdinalIgnoreCase));
                }
                if (customerType is > 0)
                {
                    filtered = filtered.Where(r => r.CustomerTypeId == customerType.Value);
                }

                var result = filtered.ToList();
                for (var i = 0; i < result.Count; i++)
                    result[i].SlNo = i + 1;

                return Json(result);
            }
            catch (Exception ex)
            {
                var userId = User?.FindFirst("UserId")?.Value ?? User?.Identity?.Name ?? "Unknown";
                await _errorLogService.LogErrorAsync(
                    userId,
                    "ReportsController.GetCustomerDetails",
                    $"Name={name}, Mobile={mobile}, CustomerType={customerType}",
                    ex);
                return StatusCode(500, new { message = "Unable to load customer details." });
            }
        }

        [HttpGet]
        public async Task<IActionResult> PreviewDispatchedReportPdf(
            long billId,
            string? invoiceNo = null,
            CancellationToken cancellationToken = default)
        {
            if (billId <= 0)
                return BadRequest("Invalid bill ID.");

            try
            {
                var bill = await _context.FwBills
                    .AsNoTracking()
                    .Where(b => b.BillId == billId)
                    .Select(b => new { b.BillId, b.BillNo, b.CustomerId })
                    .FirstOrDefaultAsync(cancellationToken);
                if (bill == null)
                    return NotFound("Bill not found.");

                var historyRows = await _context.FwPackingHistories
                    .AsNoTracking()
                    .Where(ph => ph.BillId == billId && ph.QuantityPacked > 0)
                    .Select(ph => new
                    {
                        ph.ItemId,
                        ItemName = ph.Item != null ? ph.Item.ItemName : string.Empty,
                        GodownName = ph.Godown != null ? ph.Godown.GodownDescription : string.Empty,
                        ph.QuantityPacked,
                        DispatchedUserName = ph.PackedByUser != null && ph.PackedByUser.UserName != null
                            ? ph.PackedByUser.UserName
                            : "Unknown",
                        ph.PackedDateTime
                    })
                    .OrderBy(ph => ph.GodownName)
                    .ThenBy(ph => ph.ItemName)
                    .ThenBy(ph => ph.PackedDateTime)
                    .ToListAsync(cancellationToken);

                if (historyRows.Count == 0)
                    return NotFound("No dispatched items found for this bill.");

                var customer = await _context.FwMasterCustomers
                    .AsNoTracking()
                    .Where(c => c.CustomerId == bill.CustomerId)
                    .Select(c => new { c.Name, c.CustAddress })
                    .FirstOrDefaultAsync(cancellationToken);

                var resolvedInvoiceNo = !string.IsNullOrWhiteSpace(invoiceNo)
                    ? invoiceNo.Trim()
                    : await _context.FwInvoices
                        .AsNoTracking()
                        .Where(inv => inv.BillId == billId && inv.CancelledDate == null)
                        .OrderByDescending(inv => inv.CreatedDate)
                        .Select(inv => inv.InvoiceNo)
                        .FirstOrDefaultAsync(cancellationToken) ?? bill.BillNo ?? string.Empty;

                var shop = await _context.FwShopDetails
                    .AsNoTracking()
                    .FirstOrDefaultAsync(cancellationToken);

                var groups = historyRows
                    .GroupBy(r => string.IsNullOrWhiteSpace(r.GodownName) ? "Unknown Godown" : r.GodownName.Trim())
                    .Select(g => new DispatchedReportGodownGroupDto
                    {
                        GodownName = g.Key,
                        Items = g.Select(r => new DispatchedReportItemDto
                        {
                            ItemName = (r.ItemName ?? string.Empty).Trim(),
                            QuantityInDetail = ItemTypeDescriptionHelper.GetItemTypewiseDescription(_context, r.ItemId, r.QuantityPacked),
                            DispatchedUserName = r.DispatchedUserName,
                            DispatchDateTime = r.PackedDateTime
                        }).ToList()
                    })
                    .ToList();

                var pdfModel = new DispatchedReportPdfModel
                {
                    ShopName = shop?.ShopName ?? string.Empty,
                    InvoiceNo = resolvedInvoiceNo,
                    CustomerName = customer?.Name?.Trim() ?? string.Empty,
                    CustomerAddress = customer?.CustAddress?.Trim() ?? string.Empty,
                    PrintDate = DateTime.Today,
                    Groups = groups
                };

                var bytes = _dispatchedReportPdfService.GeneratePdf(pdfModel);
                return File(bytes, "application/pdf", fileDownloadName: null);
            }
            catch (Exception ex)
            {
                var userId = User?.FindFirst("UserId")?.Value ?? User?.Identity?.Name ?? "Unknown";
                await _errorLogService.LogErrorAsync(
                    userId,
                    "ReportsController.PreviewDispatchedReportPdf",
                    $"BillId={billId}, InvoiceNo={invoiceNo}",
                    ex);
                return StatusCode(500);
            }
        }

        [HttpGet]
        public IActionResult TaxAmountReport()
        {
            LoadMenusFromSession();
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> GetTaxAmountReport(
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken cancellationToken = default)
        {
            if (!fromDate.HasValue || !toDate.HasValue)
                return BadRequest(new { message = "Select both a from date and a to date." });

            var startDate = fromDate.Value.Date;
            var endDate = toDate.Value.Date;
            if (startDate > endDate)
                return BadRequest(new { message = "From date must not be after to date." });

            try
            {
                var (shopName, rows) = await LoadTaxAmountReportDataAsync(startDate, endDate, cancellationToken);

                return Json(new TaxAmountReportResponseDto
                {
                    ShopName = shopName,
                    Data = rows,
                    TotalTaxableAmount = rows.Sum(r => r.TaxableAmount),
                    TotalCgst = rows.Sum(r => r.Cgst),
                    TotalSgst = rows.Sum(r => r.Sgst),
                    TotalIgst = rows.Sum(r => r.Igst),
                    GrandTotal = rows.Sum(r => r.Total)
                });
            }
            catch (Exception ex)
            {
                var userId = User?.FindFirst("UserId")?.Value ?? User?.Identity?.Name ?? "Unknown";
                await _errorLogService.LogErrorAsync(
                    userId,
                    "ReportsController.GetTaxAmountReport",
                    $"FromDate={startDate:yyyy-MM-dd}, ToDate={endDate:yyyy-MM-dd}",
                    ex);
                return StatusCode(500, new { message = "Unable to load tax amount report." });
            }
        }

        [HttpGet]
        public async Task<IActionResult> PreviewTaxAmountReportPdf(
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken cancellationToken = default)
        {
            if (!fromDate.HasValue || !toDate.HasValue)
                return BadRequest("Select both a from date and a to date.");

            var startDate = fromDate.Value.Date;
            var endDate = toDate.Value.Date;
            if (startDate > endDate)
                return BadRequest("From date must not be after to date.");

            try
            {
                var (shopName, rows) = await LoadTaxAmountReportDataAsync(startDate, endDate, cancellationToken);
                var groups = rows
                    .GroupBy(r => new { r.BillId, r.BillNo, r.CreatedDate, r.Name, r.CustGstin })
                    .Select(g => new TaxAmountReportGroupDto
                    {
                        BillId = g.Key.BillId,
                        BillNo = g.Key.BillNo,
                        CreatedDate = g.Key.CreatedDate,
                        Name = g.Key.Name,
                        CustGstin = g.Key.CustGstin,
                        Rows = g.ToList()
                    })
                    .ToList();

                var pdfModel = new TaxAmountReportPdfModel
                {
                    ShopName = shopName,
                    FromDate = startDate,
                    ToDate = endDate,
                    PrintDate = DateTime.Today,
                    Groups = groups,
                    TotalTaxableAmount = rows.Sum(r => r.TaxableAmount),
                    TotalCgst = rows.Sum(r => r.Cgst),
                    TotalSgst = rows.Sum(r => r.Sgst),
                    TotalIgst = rows.Sum(r => r.Igst),
                    GrandTotal = rows.Sum(r => r.Total)
                };

                var bytes = _taxAmountReportPdfService.GeneratePdf(pdfModel);
                return File(bytes, "application/pdf", fileDownloadName: null);
            }
            catch (Exception ex)
            {
                var userId = User?.FindFirst("UserId")?.Value ?? User?.Identity?.Name ?? "Unknown";
                await _errorLogService.LogErrorAsync(
                    userId,
                    "ReportsController.PreviewTaxAmountReportPdf",
                    $"FromDate={startDate:yyyy-MM-dd}, ToDate={endDate:yyyy-MM-dd}",
                    ex);
                return StatusCode(500);
            }
        }

        private async Task<(string ShopName, List<TaxAmountReportRowDto> Rows)> LoadTaxAmountReportDataAsync(
            DateTime startDate,
            DateTime endDate,
            CancellationToken cancellationToken)
        {
            var shop = await _context.FwShopDetails
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken);
            var shopName = shop?.ShopName ?? string.Empty;

            var spRows = await _context.TaxAmountReportRows
                .FromSqlRaw("EXEC dbo.USP_GET_TAX_AMOUNT @FromDate = {0}, @ToDate = {1}", startDate, endDate)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var rows = spRows
                .Select(r => new TaxAmountReportRowDto
                {
                    BillId = r.BillId,
                    BillNo = (r.BillNo ?? string.Empty).Trim(),
                    CreatedDate = r.CreatedDate,
                    Name = (r.Name ?? string.Empty).Trim(),
                    CustGstin = (r.CustGSTIN ?? string.Empty).Trim(),
                    Gst = r.GST,
                    TaxableAmount = r.TaxableAmount ?? 0m,
                    Cgst = r.CGST ?? 0m,
                    Sgst = r.SGST ?? 0m,
                    Igst = r.IGST ?? 0m,
                    Total = r.Total ?? 0m
                })
                .OrderBy(r => r.BillNo, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Gst ?? 0m)
                .ToList();

            return (shopName, rows);
        }

        [HttpPost]
        public async Task<IActionResult> SetDispatch([FromBody] WebApp.Models.SetDispatchRequest request)
        {
            try
            {
                if (request == null || request.BillId <= 0)
                    return Json(new { success = false, message = "Invalid request" });

                var bill = await _context.FwBills.FindAsync(request.BillId);
                if (bill == null)
                    return Json(new { success = false, message = "Bill not found" });

                bill.DispatchStatus = request.Status ?? "D";
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Dispatch status set.", dispatchStatus = bill.DispatchStatus });
            }
            catch (Exception ex)
            {
                var userId = User?.FindFirst("UserId")?.Value ?? User?.Identity?.Name ?? "Unknown";
                await _errorLogService.LogErrorAsync(
                    userId,
                    "ReportsController.SetDispatch",
                    $"BillId={request?.BillId}",
                    ex);
                return Json(new { success = false, message = ex.Message });
            }
        }

        public async Task<IActionResult> PackingDashboard(long billId)
        {
            LoadMenusFromSession();

            // Get user role from claims
            var roleClaimValue = User.FindFirst(ClaimTypes.Role)?.Value;
            int.TryParse(roleClaimValue, out var userRole);
            // Get packing details for the bill grouped by godown
            var packingData = await _context.Set<PackingDto>()
                .FromSqlRaw("EXEC USP_GetBillGodownWiseAllocation @BillId = {0}", billId)
                .ToListAsync();

            // The allocation procedure can return one row per dispatch/history join.
            // The dashboard must show one row per bill item and godown; dispatch history
            // is aggregated separately below.
            packingData = packingData
                .GroupBy(x => new { x.BillId, x.ItemId, x.GodownId })
                .Select(group =>
                {
                    var row = group.First();
                    row.AllocatedQty = group.Max(x => x.AllocatedQty);
                    row.GodownStock = group.Max(x => x.GodownStock);
                    return row;
                })
                .ToList();

            var stockDescriptions = new Dictionary<(int ItemId, int Quantity), string>();
            foreach (var packingItem in packingData)
            {
                var key = (packingItem.ItemId, packingItem.AllocatedQty);
                if (!stockDescriptions.TryGetValue(key, out var stockDescription))
                {
                    stockDescription = GetItemStockDescriptionRequest(_context, key.ItemId, key.AllocatedQty);
                    stockDescriptions[key] = stockDescription;
                }

                packingItem.StockDescription = stockDescription;
            }

            if (!packingData.Any())
            {
                ViewBag.Error = "No packing data found for this bill.";
                return View(new List<PackingDto>());
            }

            // Load cumulative packing history for each bill/item/godown.
            try
            {
                var packingHistories = await _context.FwPackingHistories
                    .Where(ph => ph.BillId == billId)
                    .Select(ph => new
                    {
                        ph.BillId,
                        ph.ItemId,
                        ph.GodownId,
                        ph.PackedDateTime,
                        ph.QuantityPacked,
                        PackedByUserName = ph.PackedByUser != null && ph.PackedByUser.UserName != null
                            ? ph.PackedByUser.UserName
                            : "Unknown"
                    })
                    .ToListAsync();

                foreach (var packingItem in packingData)
                {
                    var itemHistory = packingHistories
                        .Where(ph => ph.BillId == packingItem.BillId
                            && ph.ItemId == packingItem.ItemId
                            && ph.GodownId == packingItem.GodownId)
                        .ToList();
                    packingItem.TotalDispatchedQty = itemHistory.Sum(ph => ph.QuantityPacked);
                    packingItem.QuantityPacked = packingItem.TotalDispatchedQty;
                    packingItem.RemainingQty = Math.Max(0, packingItem.AllocatedQty - packingItem.TotalDispatchedQty);

                    var latestHistory = itemHistory.OrderByDescending(ph => ph.PackedDateTime).FirstOrDefault();
                    if (latestHistory != null)
                    {
                        packingItem.PackedByUserName = latestHistory.PackedByUserName;
                        packingItem.PackedDateTime = latestHistory.PackedDateTime;
                    }
                }
            }
            catch (Exception ex)
            {
                var userId = User?.FindFirst("UserId")?.Value ?? User?.Identity?.Name ?? "Unknown";
                await _errorLogService.LogErrorAsync(
                    userId,
                    "ReportsController.PackingDashboard",
                    $"BillId={billId}",
                    ex);
                System.Diagnostics.Debug.WriteLine($"Error loading packing history: {ex.Message}");
                // Continue without packing history if table doesn't exist yet
            }

            // Dispatch details describe the quantity being entered in the current
            // dispatch operation. Do not derive them from the allocation procedure's
            // existing dispatch value; the browser fetches them after a positive
            // dispatch quantity is entered.
            foreach (var packingItem in packingData)
                packingItem.DispatchStockDescription = string.Empty;

            // Get bill header info
            var billNo = packingData.FirstOrDefault()?.BillNo;
            var billInfo = await _context.FwBills
                .Join(_context.FwMasterCustomers,
                    b => b.CustomerId,
                    c => c.CustomerId,
                    (b, c) => new { b.BillId, b.BillNo, CustomerName = c.Name })
                .Where(x => x.BillId == billId)
                .FirstOrDefaultAsync();

            ViewBag.BillId = billId;
            ViewBag.BillNo = billInfo?.BillNo ?? billNo;
            ViewBag.CustomerName = billInfo?.CustomerName ?? "N/A";
            // Expose current user role to the view (used by client-side scripts)
            ViewBag.UserRole = userRole;

            return View(packingData);
        }

        [HttpGet]
        public async Task<IActionResult> ItemStockOrderReport()
        {
            LoadMenusFromSession();
            try
            {
                var stockByItem = await _context.FwStocks.AsNoTracking()
                    .GroupBy(x => x.ItemId)
                    .Select(g => new { ItemId = g.Key, Quantity = g.Sum(x => x.Quantity) })
                    .ToDictionaryAsync(x => x.ItemId, x => x.Quantity);

                // Ordered quantities for this report are limited to bill items that
                // have been packed. Invoice rows are intentionally excluded.
                var estimateOrders = await _context.FwBillsItems.AsNoTracking()
                    .Where(x => x.IsPacked == true)
                    .GroupBy(x => x.ItemId)
                    .Select(g => new { ItemId = g.Key, Quantity = g.Sum(x => x.Quantity) })
                    .ToListAsync();

                var orderedByItem = estimateOrders
                    .GroupBy(x => x.ItemId)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
                var itemIds = stockByItem.Keys.Concat(orderedByItem.Keys).Distinct().ToList();
                var itemInfo = await _context.FwMasterItems.AsNoTracking()
                    .Where(x => itemIds.Contains(x.ItemId))
                    .Select(x => new { x.ItemId, x.ItemCode, x.ItemName })
                    .ToDictionaryAsync(x => x.ItemId);

                var rows = new List<ItemStockOrderReportRow>();
                foreach (var itemId in itemIds)
                {
                    var available = stockByItem.TryGetValue(itemId, out var stock) ? stock : 0;
                    var ordered = orderedByItem.TryGetValue(itemId, out var order) ? order : 0;
                    var required = Math.Max(ordered - available, 0);
                    itemInfo.TryGetValue(itemId, out var info);
                    rows.Add(new ItemStockOrderReportRow
                    {
                        ItemId = itemId,
                        ItemCode = info?.ItemCode ?? string.Empty,
                        ItemName = info?.ItemName ?? $"Item {itemId}",
                        AvailableQuantity = available,
                        AvailableDetails = GetItemStockDescriptionRequest(_context, itemId, Math.Max(available, 0)),
                        OrderedQuantity = ordered,
                        OrderedDetails = GetItemStockDescriptionRequest(_context, itemId, ordered),
                        RequiredQuantity = required,
                        RequiredDetails = GetItemStockDescriptionRequest(_context, itemId, required)
                    });
                }

                var orderedRows = rows.OrderByDescending(x => x.RequiredQuantity).ToList();
                for (var index = 0; index < orderedRows.Count; index++)
                    orderedRows[index].SlNo = index + 1;
                ViewBag.ReportRows = orderedRows;
                return View();
            }
            catch (Exception ex)
            {
                await _errorLogService.LogErrorAsync(User?.FindFirst("UserId")?.Value ?? "Unknown", "ReportsController.ItemStockOrderReport", null, ex);
                ViewBag.ReportRows = new List<ItemStockOrderReportRow>();
                ViewBag.Error = "Unable to load the stock and order report.";
                return View();
            }
        }

        [HttpPost]
        public async Task<IActionResult> UpdateDispatchStatus([FromBody] UpdateDispatchRequest request)
        {
            try
            {
                if (request == null || request.BillId <= 0)
                    return Json(new { success = false, message = "Invalid request" });

                var bill = await _context.FwBills.FindAsync(request.BillId);
                if (bill == null)
                    return Json(new { success = false, message = "Bill not found" });

                var userIdClaim = User.FindFirst("UserId")?.Value;
                if (!int.TryParse(userIdClaim, out var currentUserId))
                    return Json(new { success = false, message = "Invalid user context" });

                var allocationData = await _context.Set<PackingDto>()
                    .FromSqlRaw("EXEC USP_GetBillGodownWiseAllocation @BillId = {0}", request.BillId)
                    .AsNoTracking()
                    .ToListAsync();
                Dictionary<int, int> billItems;
                var isInvoice = string.Equals(bill.IsEstimateInvoice, "I", StringComparison.OrdinalIgnoreCase);
                if (isInvoice)
                {
                    billItems = await (
                        from inv in _context.FwInvoices.AsNoTracking()
                        join ii in _context.FwInvoiceItems.AsNoTracking() on inv.InvoiceId equals ii.InvoiceId
                        where inv.BillId == request.BillId && inv.CancelledDate == null
                        group ii by ii.ItemId into g
                        select new { ItemId = g.Key, Quantity = g.Sum(x => x.Quantity) }
                    ).ToDictionaryAsync(x => x.ItemId, x => x.Quantity);
                }
                else
                {
                    billItems = await _context.FwBillsItems
                        .Where(x => x.BillId == request.BillId)
                        .ToDictionaryAsync(x => x.ItemId, x => x.Quantity);
                }
                var existingHistory = await _context.FwPackingHistories
                    .Where(x => x.BillId == request.BillId)
                    .ToListAsync();

                var requestItems = request.PackedItems ?? new List<PackedItem>();
                var dispatchedRows = requestItems
                    .Select(item => new
                    {
                        Item = item,
                        Quantity = item.DispatchQty > 0 ? item.DispatchQty : item.Qty
                    })
                    .Where(x => x.Quantity > 0)
                    .ToList();
                if (dispatchedRows.Count == 0)
                    return Json(new { success = false, message = "Enter at least one positive dispatch quantity." });

                await using var transaction = await _context.Database.BeginTransactionAsync();
                var dispatchedByGodown = existingHistory
                    .GroupBy(x => (x.ItemId, x.GodownId))
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.QuantityPacked));
                var dispatchedByItem = existingHistory
                    .GroupBy(x => x.ItemId)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.QuantityPacked));

                foreach (var dispatchedRow in dispatchedRows)
                {
                    var item = dispatchedRow.Item;
                    var dispatchQty = dispatchedRow.Quantity;
                    var allocation = allocationData.FirstOrDefault(x => x.ItemId == item.ItemId && x.GodownId == item.GodownId);
                    if (allocation == null)
                        return Json(new { success = false, message = $"No allocation found for item {item.ItemId} in godown {item.GodownId}." });

                    var itemKey = (item.ItemId, item.GodownId);
                    var priorGodownQty = dispatchedByGodown.TryGetValue(itemKey, out var godownQty) ? godownQty : 0;
                    if (priorGodownQty + dispatchQty > allocation.AllocatedQty)
                        return Json(new { success = false, message = $"Dispatch quantity exceeds the allocation for item {item.ItemId} in godown {item.GodownId}." });

                    if (!billItems.TryGetValue(item.ItemId, out var billQty))
                        return Json(new { success = false, message = $"Bill item {item.ItemId} was not found." });

                    var priorBillQty = dispatchedByItem.TryGetValue(item.ItemId, out var totalQty) ? totalQty : 0;
                    if (priorBillQty + dispatchQty > billQty)
                        return Json(new { success = false, message = $"Dispatch quantity exceeds the bill quantity for item {item.ItemId}." });

                    var cumulativeGodownQty = priorGodownQty + dispatchQty;
                    var packingHistory = new FwPackingHistory
                    {
                        BillId = request.BillId,
                        ItemId = item.ItemId,
                        GodownId = item.GodownId,
                        AllocatedQty = allocation.AllocatedQty,
                        QuantityPacked = dispatchQty,
                        DispatchType = cumulativeGodownQty == allocation.AllocatedQty ? "Full" : "Partial",
                        PackedByUserId = currentUserId,
                        PackedDateTime = DateTime.Now,
                        PackingStatus = cumulativeGodownQty == allocation.AllocatedQty ? "C" : "P",
                        CreatedDateTime = DateTime.Now
                    };
                    _context.FwPackingHistories.Add(packingHistory);
                    dispatchedByGodown[itemKey] = cumulativeGodownQty;
                    dispatchedByItem[item.ItemId] = priorBillQty + dispatchQty;
                }

                await _context.SaveChangesAsync();

                var finalHistory = await _context.FwPackingHistories
                    .Where(x => x.BillId == request.BillId)
                    .GroupBy(x => x.ItemId)
                    .Select(g => new { ItemId = g.Key, Quantity = g.Sum(x => x.QuantityPacked) })
                    .ToDictionaryAsync(x => x.ItemId, x => x.Quantity);
                if (!isInvoice)
                {
                    foreach (var billItem in await _context.FwBillsItems.Where(x => x.BillId == request.BillId).ToListAsync())
                        billItem.IsPacked = finalHistory.TryGetValue(billItem.ItemId, out var quantity) && quantity >= billItem.Quantity;
                }

                bill.DispatchStatus = billItems.All(x => finalHistory.TryGetValue(x.Key, out var quantity) && quantity >= x.Value) ? "C" : "P";
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Json(new { success = true, message = "Dispatch recorded successfully", dispatchStatus = bill.DispatchStatus });
            }
            catch (Exception ex)
            {
                var userId = User?.FindFirst("UserId")?.Value ?? User?.Identity?.Name ?? "Unknown";
                await _errorLogService.LogErrorAsync(
                    userId,
                    "ReportsController.UpdatePackingStatus",
                    $"BillId={request?.BillId}",
                    ex);
                return Json(new { success = false, message = ex.Message });
            }
        }
    }
}
