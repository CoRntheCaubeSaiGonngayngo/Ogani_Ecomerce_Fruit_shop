using System.Collections.Generic;
using WebApplication1.Data.Entities;

namespace WebApplication1.Models
{
    public class MyVouchersViewModel
    {
        public ManageUser User { get; set; }
        public List<Voucher> AvailableVouchers { get; set; } = new List<Voucher>();
        public List<Order> DeliveredOrders { get; set; } = new List<Order>();
    }
}
