using Microsoft.Extensions.Options;
using System;
using WebApplication1.Models;

namespace WebApplication1.Services
{
    public class SePayPaymentService : ISePayPaymentService
    {
        private readonly SePaySettings _settings;

        public SePayPaymentService(IOptions<SePaySettings> settings)
        {
            _settings = settings.Value;
        }

        public string CreateQrUrl(string paymentCode, decimal amount)
        {
            ValidateConfiguration();

            var roundedAmount = decimal.ToInt64(decimal.Ceiling(amount));
            return "https://qr.sepay.vn/img?acc=" + Uri.EscapeDataString(_settings.BankAccountNumber)
                + "&bank=" + Uri.EscapeDataString(_settings.BankName)
                + "&amount=" + roundedAmount
                + "&des=" + Uri.EscapeDataString(paymentCode);
        }

        public void ValidateConfiguration()
        {
            if (string.IsNullOrWhiteSpace(_settings.BankName) ||
                string.IsNullOrWhiteSpace(_settings.BankAccountNumber) ||
                string.IsNullOrWhiteSpace(_settings.WebhookApiKey))
            {
                throw new InvalidOperationException("SePay chưa được cấu hình. Xem file SEPAY_SETUP.md trước khi bật thanh toán.");
            }
        }
    }
}
