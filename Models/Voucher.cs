using System;
using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models
{
    public class Voucher
    {
        public int Id { get; set; }

        [Required]
        public string Code { get; set; }

        public decimal DiscountPercent { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal MinOrderAmount { get; set; }
        public DateTime ExpiryDate { get; set; }
        public bool IsActive { get; set; } = true;
        public int Quantity { get; set; } = 0;
        public string EligibleUserEmails { get; set; } = string.Empty;
        public string RequiredCustomerRank { get; set; } = string.Empty;
        public int MinRewardPoints { get; set; } = 0;
    }
}
