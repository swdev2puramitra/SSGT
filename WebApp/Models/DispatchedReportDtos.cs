namespace WebApp.Models;

public sealed class DispatchedReportItemDto
{
    public string ItemName { get; set; } = string.Empty;

    public string QuantityInDetail { get; set; } = string.Empty;

    public string DispatchedUserName { get; set; } = string.Empty;

    public DateTime DispatchDateTime { get; set; }
}

public sealed class DispatchedReportGodownGroupDto
{
    public string GodownName { get; set; } = string.Empty;

    public IReadOnlyList<DispatchedReportItemDto> Items { get; set; } = Array.Empty<DispatchedReportItemDto>();
}

public sealed class DispatchedReportPdfModel
{
    public string ShopName { get; set; } = string.Empty;

    public string InvoiceNo { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;

    public string CustomerAddress { get; set; } = string.Empty;

    public DateTime PrintDate { get; set; }

    public IReadOnlyList<DispatchedReportGodownGroupDto> Groups { get; set; } = Array.Empty<DispatchedReportGodownGroupDto>();
}

