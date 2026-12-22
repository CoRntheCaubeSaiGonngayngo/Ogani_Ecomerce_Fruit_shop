using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.Data;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class VouchersController : Controller
    {
        private readonly ManageAppDbContext _context;

        public VouchersController(ManageAppDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var vouchers = await _context.Vouchers
                .OrderByDescending(v => v.Id)
                .ToListAsync();

            return View(vouchers);
        }

        public IActionResult Create()
        {
            return View(new Voucher { ExpiryDate = DateTime.Today.AddMonths(1), IsActive = true, Quantity = 10 });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Voucher voucher)
        {
            voucher.Code = voucher.Code?.Trim().ToUpper();
            ValidateVoucher(voucher);

            if (await _context.Vouchers.AnyAsync(v => v.Code == voucher.Code))
            {
                ModelState.AddModelError(nameof(Voucher.Code), "Mã voucher đã tồn tại.");
            }

            if (!ModelState.IsValid)
            {
                return View(voucher);
            }

            _context.Vouchers.Add(new Voucher
            {
                Code = voucher.Code,
                DiscountPercent = Math.Max(0, voucher.DiscountPercent),
                DiscountAmount = Math.Max(0, voucher.DiscountAmount),
                MinOrderAmount = Math.Max(0, voucher.MinOrderAmount),
                ExpiryDate = voucher.ExpiryDate == default ? DateTime.Today.AddMonths(1) : voucher.ExpiryDate,
                IsActive = voucher.IsActive,
                Quantity = Math.Max(0, voucher.Quantity),
                EligibleUserEmails = NormalizeEmails(voucher.EligibleUserEmails),
                RequiredCustomerRank = voucher.RequiredCustomerRank?.Trim() ?? string.Empty,
                MinRewardPoints = Math.Max(0, voucher.MinRewardPoints)
            });
            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã thêm voucher thành công.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int id)
        {
            var voucher = await _context.Vouchers.FindAsync(id);
            if (voucher == null)
            {
                return NotFound();
            }

            return View(voucher);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Voucher voucher)
        {
            if (id != voucher.Id)
            {
                return NotFound();
            }

            voucher.Code = voucher.Code?.Trim().ToUpper();
            ValidateVoucher(voucher);

            if (await _context.Vouchers.AnyAsync(v => v.Id != id && v.Code == voucher.Code))
            {
                ModelState.AddModelError(nameof(Voucher.Code), "Mã voucher đã tồn tại.");
            }

            if (!ModelState.IsValid)
            {
                return View(voucher);
            }

            var existing = await _context.Vouchers.FindAsync(id);
            if (existing == null)
            {
                return NotFound();
            }

            existing.Code = voucher.Code;
            existing.DiscountPercent = Math.Max(0, voucher.DiscountPercent);
            existing.DiscountAmount = Math.Max(0, voucher.DiscountAmount);
            existing.MinOrderAmount = Math.Max(0, voucher.MinOrderAmount);
            existing.ExpiryDate = voucher.ExpiryDate == default ? DateTime.Today.AddMonths(1) : voucher.ExpiryDate;
            existing.IsActive = voucher.IsActive;
            existing.Quantity = Math.Max(0, voucher.Quantity);
            existing.EligibleUserEmails = NormalizeEmails(voucher.EligibleUserEmails);
            existing.RequiredCustomerRank = voucher.RequiredCustomerRank?.Trim() ?? string.Empty;
            existing.MinRewardPoints = Math.Max(0, voucher.MinRewardPoints);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã cập nhật voucher thành công.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Delete(int id)
        {
            var voucher = await _context.Vouchers.FindAsync(id);
            if (voucher == null)
            {
                return NotFound();
            }

            return View(voucher);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var voucher = await _context.Vouchers.FindAsync(id);
            if (voucher == null)
            {
                return NotFound();
            }

            _context.Vouchers.Remove(voucher);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã xóa voucher.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var voucher = await _context.Vouchers.FindAsync(id);
            if (voucher == null)
            {
                return NotFound();
            }

            voucher.IsActive = !voucher.IsActive;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã cập nhật trạng thái voucher.";
            return RedirectToAction(nameof(Index));
        }

        private void ValidateVoucher(Voucher voucher)
        {
            if (string.IsNullOrWhiteSpace(voucher.Code))
            {
                ModelState.AddModelError(nameof(Voucher.Code), "Vui lòng nhập mã voucher.");
            }

            if (voucher.DiscountPercent <= 0 && voucher.DiscountAmount <= 0)
            {
                ModelState.AddModelError(string.Empty, "Voucher cần có phần trăm giảm hoặc số tiền giảm.");
            }

            if (voucher.DiscountPercent < 0 || voucher.DiscountPercent > 100)
            {
                ModelState.AddModelError(nameof(Voucher.DiscountPercent), "Phần trăm giảm phải từ 0 đến 100.");
            }

            if (voucher.DiscountAmount < 0 || voucher.MinOrderAmount < 0 || voucher.Quantity < 0)
            {
                ModelState.AddModelError(string.Empty, "Giá trị tiền và số lượng không được âm.");
            }

            if (voucher.ExpiryDate != default && voucher.ExpiryDate.Date < DateTime.Today)
            {
                ModelState.AddModelError(nameof(Voucher.ExpiryDate), "Hạn dùng không được nhỏ hơn hôm nay.");
            }

            foreach (var email in VoucherEligibilityService.ParseEmails(voucher.EligibleUserEmails))
            {
                if (!email.Contains("@") || !email.Contains("."))
                {
                    ModelState.AddModelError(nameof(Voucher.EligibleUserEmails), $"Email không hợp lệ: {email}");
                }
            }
        }

        private static string NormalizeEmails(string emails)
        {
            return string.Join(", ", VoucherEligibilityService.ParseEmails(emails));
        }
    }
}
