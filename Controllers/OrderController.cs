using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;
using System.Threading.Tasks;
using System.Linq;
using Microsoft.AspNetCore.Authorization;
using System.Collections.Generic;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using WebApplication1.Data.Entities;
using System;

namespace WebApplication1.Controllers
{
    [Authorize]
    public class OrderController : Controller
    {
        private readonly ManageAppDbContext _context;
        private readonly UserManager<ManageUser> _userManager;

        public OrderController(ManageAppDbContext context, UserManager<ManageUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: Order/Index
        public async Task<IActionResult> Index(string status, DateTime? fromDate, DateTime? toDate)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var ordersQuery = _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .Where(o => o.UserId == user.Id);

            if (!string.IsNullOrEmpty(status))
            {
                ordersQuery = ordersQuery.Where(o => o.Status == status);
            }

            if (fromDate.HasValue)
            {
                ordersQuery = ordersQuery.Where(o => o.OrderDate >= fromDate.Value.Date);
            }

            if (toDate.HasValue)
            {
                ordersQuery = ordersQuery.Where(o => o.OrderDate < toDate.Value.Date.AddDays(1));
            }

            var orders = await ordersQuery.OrderByDescending(o => o.OrderDate).ToListAsync();

            var statuses = new List<SelectListItem>
            {
                new SelectListItem { Value = "", Text = "Tất cả" },
                new SelectListItem { Value = "Pending", Text = "Pending" },
                new SelectListItem { Value = "Approved", Text = "Approved" },
                new SelectListItem { Value = "Shipping", Text = "Shipping" },
                new SelectListItem { Value = "Delivered", Text = "Delivered" },
                new SelectListItem { Value = "Failed", Text = "Failed" },
                new SelectListItem { Value = "Cancelled", Text = "Cancelled" }
            };

            ViewBag.Statuses = statuses;
            ViewBag.SelectedStatus = status;
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");

            return View(orders);
        }

        [AllowAnonymous]
        public async Task<IActionResult> Track(int? orderId, string phone)
        {
            Order order = null;

            if (orderId.HasValue || !string.IsNullOrWhiteSpace(phone))
            {
                var query = _context.Orders
                    .Include(o => o.OrderDetails)
                        .ThenInclude(od => od.Product)
                    .AsQueryable();

                if (orderId.HasValue)
                {
                    query = query.Where(o => o.Id == orderId.Value);
                }

                if (!string.IsNullOrWhiteSpace(phone))
                {
                    query = query.Where(o => o.Phone == phone.Trim());
                }

                order = await query.OrderByDescending(o => o.OrderDate).FirstOrDefaultAsync();
                if (order == null)
                {
                    ViewBag.Message = "Không tìm thấy đơn hàng phù hợp.";
                }
            }

            ViewBag.OrderId = orderId;
            ViewBag.Phone = phone;
            return View(order);
        }

        // GET: Order/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(m => m.Id == id && m.UserId == user.Id);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.Id == id && o.UserId == user.Id);

            if (order == null)
            {
                return NotFound();
            }

            if (order.Status != OrderStatuses.Pending)
            {
                TempData["OrderMessage"] = "Chỉ có thể hủy đơn hàng đang chờ duyệt.";
                return RedirectToAction(nameof(Details), new { id });
            }

            foreach (var detail in order.OrderDetails)
            {
                if (detail.Product != null)
                {
                    detail.Product.Stock += detail.Quantity;
                    detail.Product.SoldCount = Math.Max(0, detail.Product.SoldCount - detail.Quantity);
                }
            }

            if (!string.IsNullOrWhiteSpace(order.VoucherCode))
            {
                var voucher = await _context.Vouchers.FirstOrDefaultAsync(v => v.Code == order.VoucherCode);
                if (voucher != null)
                {
                    voucher.Quantity += 1;
                }
            }

            order.Status = OrderStatuses.Cancelled;
            await _context.SaveChangesAsync();

            TempData["OrderMessage"] = "Đã hủy đơn hàng và hoàn lại tồn kho.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: Order/SubmitReview
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitReview(int productId, int orderDetailId, int rating, string comment)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            // Kiểm tra orderDetailId có hợp lệ và thuộc về người dùng không
            var orderDetail = await _context.OrderDetails
                .Include(od => od.Order)
                .FirstOrDefaultAsync(od => od.Id == orderDetailId && od.Order.UserId == user.Id);

            if (orderDetail == null || orderDetail.ProductId != productId || orderDetail.IsComment || !IsDeliveredStatus(orderDetail.Order.Status))
            {
                return BadRequest("Không thể đánh giá sản phẩm này.");
            }

            if (rating < 1 || rating > 5)
            {
                return BadRequest("Điểm đánh giá phải từ 1 đến 5.");
            }

            // Lưu đánh giá (giả sử có bảng Review)
            var review = new Review
            {
                ProductId = productId,
                UserId = user.Id,
                Rating = rating,
                Comment = comment,
            };

            _context.Reviews.Add(review);

            // Cập nhật IsComment = true
            orderDetail.IsComment = true;

            await _context.SaveChangesAsync();

            // Tính lại Rating của sản phẩm
            var product = await _context.Products
                .Include(p => p.Reviews)
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product != null)
            {
                var totalRating = product.Reviews.Sum(r => r.Rating); // Tổng điểm đánh giá
                var numberOfReviews = product.Reviews.Count; // Số lượng đánh giá
                product.Rating = numberOfReviews > 0 ? (double)totalRating / numberOfReviews : 0; // Tính trung bình

                // Lưu Rating mới
                await _context.SaveChangesAsync();
            }

            TempData["OrderMessage"] = "Cảm ơn bạn đã đánh giá sản phẩm.";
            return RedirectToAction("Details", new { id = orderDetail.OrderId });
        }

        private static bool IsDeliveredStatus(string status)
        {
            return status == OrderStatuses.Delivered
                || status == "Đã giao hàng"
                || status == "Giao thành công"
                || status == "Delivered";
        }
    }
}
