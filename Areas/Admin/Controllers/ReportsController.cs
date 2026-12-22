using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.Areas.Admin.Models;
using WebApplication1.Data;
using WebApplication1.Models;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class ReportsController : Controller
    {
        private readonly ManageAppDbContext _context;

        public ReportsController(ManageAppDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Revenue(DateTime? fromDate, DateTime? toDate, string status)
        {
            var ordersQuery = _context.Orders.AsQueryable();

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

            var deliveredQuery = ordersQuery.Where(o => o.Status == OrderStatuses.Delivered);
            var model = new RevenueReportViewModel
            {
                FromDate = fromDate,
                ToDate = toDate,
                Status = status ?? "All",
                TotalRevenue = await deliveredQuery.SumAsync(o => o.TotalAmount),
                TotalOrders = await ordersQuery.CountAsync(),
                StatusRows = await ordersQuery
                    .GroupBy(o => o.Status)
                    .Select(g => new ReportStatusRow
                    {
                        Status = g.Key,
                        Count = g.Count(),
                        Revenue = g.Where(o => o.Status == OrderStatuses.Delivered).Sum(o => o.TotalAmount)
                    })
                    .OrderBy(r => r.Status)
                    .ToListAsync(),
                Orders = await ordersQuery
                    .OrderByDescending(o => o.OrderDate)
                    .Take(200)
                    .Select(o => new ReportOrderRow
                    {
                        Id = o.Id,
                        OrderDate = o.OrderDate,
                        CustomerName = (o.FirstName + " " + o.LastName).Trim(),
                        Status = o.Status,
                        TotalAmount = o.TotalAmount
                    })
                    .ToListAsync()
            };

            ViewBag.Statuses = OrderStatuses.All;
            return View(model);
        }
    }
}
