using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.Data;
using WebApplication1.Models;

namespace WebApplication1.Controllers
{
    public class ShopController : Controller
    {
        private readonly ManageAppDbContext _context;

        public ShopController(ManageAppDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(
            int page = 1,
            int sort = 0,
            decimal? minPrice = null,
            decimal? maxPrice = null,
            int categoryId = 0,
            string keyword = null,
            bool inStockOnly = false,
            bool hotOnly = false,
            bool discountedOnly = false,
            decimal? minRating = null)
        {
            int pageSize = 9;
            var productsQuery = _context.Products
                .Include(p => p.Category)
                .Where(p => p.IsVisible && (p.Stock > 0 || p.IsHot))
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var normalizedKeyword = keyword.Trim();
                productsQuery = productsQuery.Where(p =>
                    p.Name.Contains(normalizedKeyword) ||
                    p.Description.Contains(normalizedKeyword) ||
                    p.Category.Name.Contains(normalizedKeyword));
            }

            if (minPrice.HasValue)
            {
                productsQuery = productsQuery.Where(p => p.Price >= minPrice.Value);
            }
            if (maxPrice.HasValue)
            {
                productsQuery = productsQuery.Where(p => p.Price <= maxPrice.Value);
            }
            if (categoryId != 0)
            {
                productsQuery = productsQuery.Where(p => p.CategoryId == categoryId);
            }
            if (inStockOnly)
            {
                productsQuery = productsQuery.Where(p => p.Stock > 0);
            }
            if (hotOnly)
            {
                productsQuery = productsQuery.Where(p => p.IsHot);
            }
            if (discountedOnly)
            {
                productsQuery = productsQuery.Where(p => p.Discount.HasValue && p.Discount > 0);
            }
            if (minRating.HasValue)
            {
                productsQuery = productsQuery.Where(p => p.Rating >= (double)minRating.Value);
            }

            // Sắp xếp dựa trên giá trị sort
            switch (sort)
            {
                case 1: // Price: Low to High
                    productsQuery = productsQuery.OrderBy(p => p.Price);
                    break;
                case 2: // Price: High to Low
                    productsQuery = productsQuery.OrderByDescending(p => p.Price);
                    break;
                case 3:
                    productsQuery = productsQuery.OrderByDescending(p => p.Id);
                    break;
                case 4:
                    productsQuery = productsQuery.OrderByDescending(p => p.SoldCount);
                    break;
                case 5:
                    productsQuery = productsQuery.OrderByDescending(p => p.Rating);
                    break;
                case 6:
                    productsQuery = productsQuery.OrderByDescending(p => p.Discount ?? 0);
                    break;
                default: // Default
                    productsQuery = productsQuery.OrderBy(p => p.Id);
                    break;
            }

            var totalProducts = await productsQuery.CountAsync();
            var totalPages = (int)Math.Ceiling(totalProducts / (double)pageSize);
            page = Math.Clamp(page, 1, Math.Max(totalPages, 1));
            var pagedProducts = await productsQuery
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var viewModel = new ShopViewModel
            {
                Categories = await _context.Categories.ToListAsync(),
                Products = pagedProducts,
                DiscountedProducts = await _context.Products
                    .Where(p => p.IsVisible && (p.Stock > 0 || p.IsHot) && p.Discount.HasValue && p.Discount > 0)
                    .Take(6)
                    .ToListAsync(),
                LatestProducts = await _context.Products
                    .Where(p => p.IsVisible && (p.Stock > 0 || p.IsHot))
                    .OrderByDescending(p => p.Id)
                    .Take(6)
                    .ToListAsync()
            };
            ViewBag.TotalPages = totalPages;
            ViewBag.CurrentPage = page;
            ViewBag.TotalProducts = totalProducts;
            ViewBag.CurrentSort = sort; // Lưu giá trị sort để giữ trạng thái
            ViewBag.MinPrice = minPrice ?? 0; // Giá trị mặc định nếu không có
            ViewBag.MaxPrice = maxPrice ?? 1000000; // Giá trị mặc định nếu không có
            ViewBag.CurrentCategoryId = categoryId;
            ViewBag.Keyword = keyword;
            ViewBag.InStockOnly = inStockOnly;
            ViewBag.HotOnly = hotOnly;
            ViewBag.DiscountedOnly = discountedOnly;
            ViewBag.MinRating = minRating;
            return View(viewModel);
        }

        public async Task<IActionResult> Details(int id)
        {
            var product = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.ProductImages)
                .Include(p => p.Reviews)
                .Include(p => p.ProductQuestions)
                .FirstOrDefaultAsync(p => p.Id == id && p.IsVisible);

            if (product == null)
            {
                return NotFound();
            }

            // Lấy 4 sản phẩm liên quan (cùng danh mục, khác Id)
            var relatedProducts = await _context.Products
                .Where(p => p.IsVisible && (p.Stock > 0 || p.IsHot) && p.CategoryId == product.CategoryId && p.Id != product.Id)
                .Take(4)
                .ToListAsync();

            ViewBag.RelatedProducts = relatedProducts;

            return View(product);
        }
    }
}
