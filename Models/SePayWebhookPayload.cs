using System;

namespace WebApplication1.Models
{
    public class SePayWebhookPayload
    {
        // public long Id { get; set; }
       // public string Gateway { get; set; }
        //public DateTime? TransactionDate { get; set; }
        //public string AccountNumber { get; set; }

        //public string Code { get; set; }
        //public string Content { get; set; }
        //public string TransferType { get; set; }
        //public decimal TransferAmount { get; set; }
        //public string ReferenceCode { get; set; }
        //public string subAccount { get; set; }
        //public decimal accumulated { get; set; }
    
        //public string description { get; set; }
        public long? Id { get; set; }
    public string? Gateway { get; set; }
    public string? TransactionDate { get; set; }
    public string? AccountNumber { get; set; }
    public string? SubAccount { get; set; }
    public string? Code { get; set; }
    public string? Content { get; set; }
    public string? TransferType { get; set; }
    public decimal TransferAmount { get; set; }
    public decimal? Accumulated { get; set; }
    public string? ReferenceCode { get; set; }
    public string? Description { get; set; }
       
    }
}
