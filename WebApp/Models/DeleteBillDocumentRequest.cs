namespace WebApp.Models;

public sealed class DeleteBillDocumentRequest
{
    public long BillId { get; set; }
    public long? InvoiceId { get; set; }
}
