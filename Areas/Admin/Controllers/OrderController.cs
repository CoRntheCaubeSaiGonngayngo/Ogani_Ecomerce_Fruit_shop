using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;
using System.Threading.Tasks;
using System.Linq;
using Microsoft.AspNetCore.Authorization;
using System.Collections.Generic;
using System;
using Microsoft.AspNetCore.Identity;
using WebApplication1.Data.Entities;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class OrderController : Controller
    {
        private readonly ManageAppDbContext _context;
        private readonly UserManager<ManageUser> _userManager;

        public OrderController(ManageAppDbContext context, UserManager<ManageUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: Admin/Order
        public async Task<IActionResult> Index(DateTime? fromDate, DateTime? toDate, string status)
        {
            var ordersQuery = _context.Orders
                .Include(o => o.OrderDetails)
                .AsQueryable();

            if (fromDate.HasValue)
            {
                ordersQuery = ordersQuery.Where(o => o.OrderDate >= fromDate.Value.Date);
            }

            if (toDate.HasValue)
            {
                ordersQuery = ordersQuery.Where(o => o.OrderDate < toDate.Value.Date.AddDays(1));
            }

            if (!string.IsNullOrWhiteSpace(status) && status != "All")
            {
                ordersQuery = ordersQuery.Where(o => o.Status == status);
            }

            var orders = await ordersQuery
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
            ViewBag.SelectedStatus = status ?? "All";
            ViewBag.Statuses = OrderStatuses.All;
            return View(orders);
        }

        // GET: Admin/Order/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                Console.WriteLine("Details: Id is null.");
                return NotFound();
            }

            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (order == null)
            {
                Console.WriteLine($"Details: Order with Id {id} not found.");
                return NotFound();
            }

            Console.WriteLine($"Details: Found order with Id {id}, Status: {order.Status}");
            return View(order);
        }

        // POST: Admin/Order/UpdateStatus/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            Console.WriteLine($"UpdateStatus called - Id: {id}, Status: {status}");

            if (id <= 0)
            {
                Console.WriteLine("UpdateStatus: Invalid Id.");
                return Json(new { success = false, message = "ID đơn hàng không hợp lệ." });
            }

            if (string.IsNullOrEmpty(status))
            {
                Console.WriteLine("UpdateStatus: Status is null or empty.");
                return Json(new { success = false, message = "Vui lòng chọn trạng thái." });
            }

            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.Id == id);
            if (order == null)
            {
                Console.WriteLine($"UpdateStatus: Order with Id {id} not found.");
                return Json(new { success = false, message = "Không tìm thấy đơn hàng." });
            }

            var validStatuses = OrderStatuses.All;
            if (!validStatuses.Contains(status))
            {
                Console.WriteLine($"UpdateStatus: Invalid status: {status}");
                return Json(new { success = false, message = "Trạng thái không hợp lệ." });
            }

            try
            {
                var oldStatus = order.Status;
                if (oldStatus != OrderStatuses.Cancelled && status == OrderStatuses.Cancelled)
                {
                    foreach (var detail in order.OrderDetails)
                    {
                        if (detail.Product != null)
                        {
                            detail.Product.Stock += detail.Quantity;
                            detail.Product.SoldCount = Math.Max(0, detail.Product.SoldCount - detail.Quantity);
                        }
                    }

                    await RestoreVoucherQuantityAsync(order.VoucherCode);
                }

                if (oldStatus != OrderStatuses.Delivered && status == OrderStatuses.Delivered && !string.IsNullOrEmpty(order.UserId))
                {
                    var user = await _userManager.FindByIdAsync(order.UserId);
                    if (user != null)
                    {
                        user.RewardPoints += (int)Math.Floor(order.TotalAmount / 1000);
                        user.CustomerRank = GetCustomerRank(user.RewardPoints);
                        await _userManager.UpdateAsync(user);
                    }
                }

                order.Status = status;
                _context.Orders.Update(order);
                await _context.SaveChangesAsync();
                Console.WriteLine($"UpdateStatus: Order status updated to: {status}");
                return Json(new { success = true, message = "Cập nhật trạng thái thành công!" });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"UpdateStatus: Error saving changes: {ex.Message}");
                return Json(new { success = false, message = "Có lỗi xảy ra khi cập nhật trạng thái: " + ex.Message });
            }
        }

        private static string GetCustomerRank(int rewardPoints)
        {
            if (rewardPoints >= 5000) return "The Bach Kim";
            if (rewardPoints >= 2000) return "The Vang";
            if (rewardPoints >= 500) return "The Bac";
            return "Thuong";
        }

        private async Task RestoreVoucherQuantityAsync(string voucherCode)
        {
            if (string.IsNullOrWhiteSpace(voucherCode))
            {
                return;
            }

            var voucher = await _context.Vouchers.FirstOrDefaultAsync(v => v.Code == voucherCode);
            if (voucher != null)
            {
                voucher.Quantity += 1;
            }
        }
    }
}
