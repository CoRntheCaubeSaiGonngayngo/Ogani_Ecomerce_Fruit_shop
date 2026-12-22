using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;
using WebApplication1.Data;

namespace WebApplication1.Controllers
{
    public class WishlistController : Controller
    {
        private readonly ManageAppDbContext _context;

        public WishlistController(ManageAppDbContext context)
        {
            _context = context;
        }

        // Hàm xử lý Bấm Tim (Nếu chưa thích thì Thêm, nếu thích rồi thì Bỏ)
        [HttpPost]
        public IActionResult ToggleWishlist(int productId)
        {
            var product = _context.Products.Find(productId);
            if (product == null)
            {
                return Json(new { success = false, message = "Sản phẩm không tồn tại!" });
            }

            var wishlist = GetWishlist();
            bool isAdded = false;
            string message = "";

            if (wishlist.Contains(productId))
            {
                wishlist.Remove(productId);
                message = $"Đã xóa {product.Name} khỏi danh sách yêu thích!";
            }
            else
            {
                wishlist.Add(productId);
                isAdded = true;
                message = $"Đã thêm {product.Name} vào danh sách yêu thích!";
            }

            SaveWishlist(wishlist);

            return Json(new
            {
                success = true,
                isAdded = isAdded,
                message = message,
                wishlistCount = wishlist.Count
            });
        }

        // Lấy danh sách ID sản phẩm yêu thích từ Session
        private List<int> GetWishlist()
        {
            var json = HttpContext.Session.GetString("Wishlist");
            return string.IsNullOrEmpty(json)
                ? new List<int>()
                : JsonConvert.DeserializeObject<List<int>>(json);
        }

        // Lưu danh sách ID sản phẩm yêu thích vào Session
        private void SaveWishlist(List<int> wishlist)
        {
            var json = JsonConvert.SerializeObject(wishlist);
            HttpContext.Session.SetString("Wishlist", json);
        }
    }
}