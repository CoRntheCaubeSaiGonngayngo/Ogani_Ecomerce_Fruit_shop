using WebApplication1.Models;

namespace WebApplication1.Services
{
    public interface ISePayPaymentService
    {
        string CreateQrUrl(string paymentCode, decimal amount);
        void ValidateConfiguration();
    }
}
