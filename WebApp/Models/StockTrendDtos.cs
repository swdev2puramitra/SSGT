namespace WebApp.Models;

public sealed class StockTrendCustomerTypeDto
{
    public int TypeId { get; set; }

    public string CustomerTypeName { get; set; } = string.Empty;
}

public sealed class StockTrendRowDto
{
    public int SlNo { get; set; }

    public string BillNo { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;

    public DateTime BillDate { get; set; }

    public decimal TotalBillAmount { get; set; }
}

public sealed class StockTrendResponseDto
{
    public IReadOnlyList<StockTrendRowDto> Data { get; set; } = Array.Empty<StockTrendRowDto>();

    public int Page { get; set; }

    public int TotalPages { get; set; }

    public int Total { get; set; }

    public decimal TotalBillAmount { get; set; }
}
