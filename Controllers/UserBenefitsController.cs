using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.Data;
using WebApplication1.Data.Entities;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Controllers
{
    [Authorize]
    public class UserBenefitsController : Controller
    {
        private readonly ManageAppDbContext _context;
        private readonly UserManager<ManageUser> _userManager;

        public UserBenefitsController(ManageAppDbContext context, UserManager<ManageUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [HttpGet("User/MyVouchers")]
        public async Task<IActionResult> MyVouchers()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return Challenge();
            }

            var deliveredOrders = await _context.Orders
                .Where(o => o.UserId == user.Id &&
                    (o.Status == OrderStatuses.Delivered || o.Status == "Đã giao hàng" || o.Status == "Giao thành công"))
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            var expectedPoints = (int)Math.Floor(deliveredOrders.Sum(o => o.TotalAmount) / 1000);
            if (expectedPoints > user.RewardPoints)
            {
                user.RewardPoints = expectedPoints;
                user.CustomerRank = GetCustomerRank(user.RewardPoints);
                await _userManager.UpdateAsync(user);
            }

            var vouchers = await _context.Vouchers
                .Where(v => v.IsActive && v.Quantity > 0 && v.ExpiryDate.Date >= DateTime.Today)
                .OrderBy(v => v.MinOrderAmount)
                .ToListAsync();

            vouchers = vouchers
                .Where(v => VoucherEligibilityService.IsUsableBy(v, user))
                .ToList();

            return View(new MyVouchersViewModel
            {
                User = user,
                AvailableVouchers = vouchers,
                DeliveredOrders = deliveredOrders
            });
        }

        private static string GetCustomerRank(int rewardPoints)
        {
            if (rewardPoints >= 5000) return "The Bach Kim";
            if (rewardPoints >= 2000) return "The Vang";
            if (rewardPoints >= 500) return "The Bac";
            return "Thuong";
        }
    }
}
