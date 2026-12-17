namespace WebApp.Models;

public sealed class CustomerDetailsRowDto
{
    public long SlNo { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public string Mobile { get; set; } = string.Empty;

    public string CustomerType { get; set; } = string.Empty;

    public int CustomerTypeId { get; set; }
}

