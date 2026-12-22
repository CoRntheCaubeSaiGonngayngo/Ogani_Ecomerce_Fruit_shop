namespace WebApplication1.Models
{
    public class SePaySettings
    {
        public string BankName { get; set; }
        public string BankAccountNumber { get; set; }
        public string BankAccountName { get; set; }
        public string WebhookApiKey { get; set; }
        public string PaymentCodePrefix { get; set; } = "OGANI";
    }
}
