using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity.UI.Services;
using WebApplication1.Data;
using WebApplication1.Data.Entities;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Controllers
{
    public class CheckOutController : Controller
    {
        private readonly ManageAppDbContext _context;
        private readonly ISePayPaymentService _sePayPaymentService;
        private readonly SePaySettings _sePaySettings;
        private readonly UserManager<ManageUser> _userManager;
        private readonly IEmailSender _emailSender;
        private readonly ILogger<CheckOutController> _logger;

        public CheckOutController(ManageAppDbContext context, ISePayPaymentService sePayPaymentService, Microsoft.Extensions.Configuration.IConfiguration configuration, UserManager<ManageUser> userManager, IEmailSender emailSender, ILogger<CheckOutController> logger)
        {
            _context = context;
            _sePayPaymentService = sePayPaymentService;
            _sePaySettings = new SePaySettings
            {
                BankName = configuration["SePay:BankName"],
                BankAccountNumber = configuration["SePay:BankAccountNumber"],
                BankAccountName = configuration["SePay:BankAccountName"],
                WebhookApiKey = configuration["SePay:WebhookApiKey"],
                PaymentCodePrefix = configuration["SePay:PaymentCodePrefix"]
            };
            _userManager = userManager;
            _emailSender = emailSender;
            _logger = logger;
        }

        // Hiển thị trang checkout
        public async Task<IActionResult> Index()
        {
            var cartJson = HttpContext.Session.GetString("Cart");
            if (string.IsNullOrEmpty(cartJson))
            {
                return RedirectToAction("Index", "Cart");
            }

            var cart = JsonConvert.DeserializeObject<List<CartItem>>(cartJson);
            ViewBag.IsVoucherAllowed = User.Identity?.IsAuthenticated == true;
            if (ViewBag.IsVoucherAllowed)
            {
                var user = await _userManager.GetUserAsync(User);
                var vouchers = await _context.Vouchers
                    .Where(v => v.IsActive && v.Quantity > 0 && v.ExpiryDate.Date >= DateTime.Today)
                    .OrderBy(v => v.MinOrderAmount)
                    .ToListAsync();

                ViewBag.AvailableVouchers = vouchers
                    .Where(v => VoucherEligibilityService.IsUsableBy(v, user))
                    .ToList();
            }
            else
            {
                ViewBag.AvailableVouchers = new List<Voucher>();
            }

            return View(cart);
        }

        [HttpPost]
        public async Task<IActionResult> ValidateVoucher(string voucherCode)
        {
            var cartJson = HttpContext.Session.GetString("Cart");
            if (string.IsNullOrEmpty(cartJson))
            {
                return Json(new { success = false, message = "Giỏ hàng đang trống." });
            }

            var cart = JsonConvert.DeserializeObject<List<CartItem>>(cartJson);
            if (cart == null || !cart.Any())
            {
                return Json(new { success = false, message = "Giỏ hàng đang trống." });
            }

            var cartValidation = await ValidateAndPriceCartAsync(cart);
            if (!cartValidation.Success)
            {
                return Json(new { success = false, message = cartValidation.Message });
            }

            var voucherResult = await ApplyVoucherAsync(voucherCode, cartValidation.Subtotal);
            if (!voucherResult.Success)
            {
                return Json(new { success = false, message = voucherResult.Message });
            }

            var total = cartValidation.Subtotal - voucherResult.DiscountAmount;
            return Json(new
            {
                success = true,
                message = voucherResult.DiscountAmount > 0 ? "Áp dụng voucher thành công." : "Chưa nhập mã voucher.",
                code = voucherResult.Code,
                subtotal = cartValidation.Subtotal,
                discountAmount = voucherResult.DiscountAmount,
                totalAmount = total,
                subtotalText = FormatCurrency(cartValidation.Subtotal),
                discountText = FormatCurrency(voucherResult.DiscountAmount),
                totalText = FormatCurrency(total)
            });
        }

        // Tạo giao dịch SePay và QR chuyển khoản động.
        [HttpPost]
        public async Task<IActionResult> Checkout(string firstName, string lastName, string country, string address, string address2, string city, string phone, string email, string orderNotes, string paymentMethod, string orderDescription, string voucherCode)
        {
            var cartJson = HttpContext.Session.GetString("Cart");
            if (string.IsNullOrEmpty(cartJson))
            {
                return Json(new { success = false, message = "Cart data not found." });
            }

            var cart = JsonConvert.DeserializeObject<List<CartItem>>(cartJson);
            if (cart == null || !cart.Any())
            {
                return Json(new { success = false, message = "Your cart is empty." });
            }

            var cartValidation = await ValidateAndPriceCartAsync(cart);
            if (!cartValidation.Success)
            {
                return Json(new { success = false, message = cartValidation.Message });
            }

            var subtotalAmount = cartValidation.Subtotal;
            var voucherResult = await ApplyVoucherAsync(voucherCode, subtotalAmount);
            if (!voucherResult.Success)
            {
                return Json(new { success = false, message = voucherResult.Message });
            }

            if (!string.Equals(paymentMethod, "sepay", StringComparison.OrdinalIgnoreCase))
            {
                return Json(new { success = false, message = "Vui lòng chọn thanh toán SePay." });
            }

            var totalAmount = subtotalAmount - voucherResult.DiscountAmount;
            var paymentCode = CreatePaymentCode();

            var order = new Order
            {
                FirstName = firstName,
                LastName = lastName,
                Country = country,
                Address = address,
                Address2 = address2,
                City = city,
                Phone = phone,
                Email = email,
                OrderNotes = orderNotes,
                PaymentMethod = paymentMethod,
                TotalAmount = totalAmount,
                VoucherCode = voucherResult.Code,
                DiscountAmount = voucherResult.DiscountAmount,
                OrderDetails = cart.Select(item => new OrderDetail
                {
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    UnitPrice = item.Price
                }).ToList()
            };

            var user = await _userManager.GetUserAsync(User);
            if (user != null)
            {
                order.UserId = user.Id;
            }

            try
            {
                _sePayPaymentService.ValidateConfiguration();

                var transaction = new Transaction
                {
                    OrderDescription = paymentCode,
                    PaymentCode = paymentCode,
                    PendingOrderJson = JsonConvert.SerializeObject(order),
                    Amount = totalAmount,
                    Status = "Pending",
                    CreatedAt = DateTime.Now
                };

                _context.Transactions.Add(transaction);
                await _context.SaveChangesAsync();

                var qrUrl = _sePayPaymentService.CreateQrUrl(paymentCode, totalAmount);
                return Json(new
                {
                    success = true,
                    transactionId = transaction.Id,
                    paymentCode,
                    qrUrl,
                    totalAmount,
                    totalText = FormatCurrency(totalAmount),
                    bankName = _sePaySettings.BankName,
                    bankAccountNumber = _sePaySettings.BankAccountNumber,
                    bankAccountName = _sePaySettings.BankAccountName
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Không thể tạo giao dịch SePay.");
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> SePayPaymentStatus(int transactionId)
        {
            var transaction = await _context.Transactions.FindAsync(transactionId);
            if (transaction == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy giao dịch SePay." });
            }

            if (transaction.Status == "Success")
            {
                HttpContext.Session.Remove("Cart");
            }

            return Json(new
            {
                success = true,
                status = transaction.Status,
                orderId = transaction.OrderId,
                message = transaction.Status == "Success" ? "Thanh toán đã được SePay xác nhận." : "Đang chờ SePay xác nhận thanh toán."
            });
        }

        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [HttpPost("/api/sepay/webhook")]
        public async Task<IActionResult> SePayWebhook([FromBody] SePayWebhookPayload payload)
        {
            Console.WriteLine("====== WEBHOOK ĐÃ GỌI VÀO CONTROLLER THÀNH CÔNG ======");
            if (!IsValidSePayRequest())
            {
                _logger.LogWarning("SePay webhook bị từ chối do API key không hợp lệ.");
                return Unauthorized(new { success = false });
            }

            if (payload == null)// || payload.Id <= 0 || string.IsNullOrWhiteSpace(payload.Code))
            {
                return BadRequest(new { success = false, message = "Payload SePay không hợp lệ." });
            }
            

            if (!string.Equals(payload.TransferType, "in", StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new { success = true, message = "Bỏ qua giao dịch không phải tiền vào." });
            }

           // if (!string.IsNullOrWhiteSpace(_sePaySettings.BankAccountNumber) &&
             //   !string.Equals(payload.AccountNumber?.Trim(), _sePaySettings.BankAccountNumber.Trim(), StringComparison.OrdinalIgnoreCase))
           // {
             //   _logger.LogWarning("Webhook SePay {SePayTransactionId} dùng sai tài khoản nhận.", payload.Id);
               // return BadRequest(new { success = false, message = "Tài khoản nhận không khớp." });
            //}

            // Kiểm tra khớp AccountNumber HOẶC SubAccount
           var accNum = payload.AccountNumber?.Trim();
if (accNum != "0000000000" && accNum != "0000000001")
{
    var configuredAccount = _sePaySettings.BankAccountNumber?.Trim();
    if (!string.IsNullOrWhiteSpace(configuredAccount) && 
        !string.Equals(accNum, configuredAccount, StringComparison.OrdinalIgnoreCase) && 
        !string.Equals(payload.SubAccount?.Trim(), configuredAccount, StringComparison.OrdinalIgnoreCase))
    {
        _logger.LogWarning("Webhook SePay dùng sai tài khoản nhận.");
        return BadRequest(new { success = false, message = "Tài khoản nhận không khớp." });
    }
}
        // Tạo mã giao dịch an toàn
        var sePayTransactionId = (payload.Id.HasValue && payload.Id.Value > 0) 
        ? payload.Id.Value.ToString() 
        : (!string.IsNullOrWhiteSpace(payload.ReferenceCode) ? payload.ReferenceCode : Guid.NewGuid().ToString("N"));

            //var sePayTransactionId = payload.Id.ToString();
            var existingSePayTransaction = await _context.Transactions
                .FirstOrDefaultAsync(transaction => transaction.SePayTransactionId == sePayTransactionId);
            if (existingSePayTransaction != null)
            {
                return Ok(new { success = true, message = "Webhook đã được xử lý." });
            }

            var transaction = await _context.Transactions
                .FirstOrDefaultAsync(item => item.PaymentCode == payload.Code);
            if (transaction == null)
            {
                return BadRequest(new { success = false, message = "Không tìm thấy mã thanh toán." });
            }

            if (transaction.Status == "Success")
            {
                return Ok(new { success = true, message = "Giao dịch đã hoàn tất." });
            }

            if (payload.TransferAmount < transaction.Amount)
            {
                _logger.LogWarning("Giao dịch SePay {SePayTransactionId} có số tiền {ReceivedAmount}, nhỏ hơn {ExpectedAmount}.", payload.Id, payload.TransferAmount, transaction.Amount);
                return BadRequest(new { success = false, message = "Số tiền thanh toán chưa đủ." });
            }

            var order = JsonConvert.DeserializeObject<Order>(transaction.PendingOrderJson ?? string.Empty);
            if (order?.OrderDetails == null || !order.OrderDetails.Any())
            {
                transaction.Status = "Failed";
                transaction.SePayTransactionId = sePayTransactionId;
                transaction.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();
                _logger.LogError("Giao dịch SePay {SePayTransactionId} không có dữ liệu đơn hàng hợp lệ.", payload.Id);
                return Ok(new { success = true, message = "Đã ghi nhận giao dịch cần xử lý thủ công." });
            }

            var completed = await CompleteOrderAsync(order);
            if (!completed.Success)
            {
                transaction.Status = "Failed";
                transaction.SePayTransactionId = sePayTransactionId;
                transaction.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();
                _logger.LogError("Không thể hoàn tất đơn cho giao dịch SePay {SePayTransactionId}: {Message}", payload.Id, completed.Message);
                return Ok(new { success = true, message = "Đã ghi nhận giao dịch cần xử lý thủ công." });
            }

            transaction.Status = "Success";
            transaction.SePayTransactionId = sePayTransactionId;
            transaction.OrderId = completed.Order.Id;
            transaction.PaidAt = DateTime.Now;
            transaction.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            return Ok(new { success = true, orderId = completed.Order.Id });
        }

        private async Task<(bool Success, string Message, decimal Subtotal)> ValidateAndPriceCartAsync(List<CartItem> cart)
        {
            var productIds = cart.Select(i => i.ProductId).ToList();
            var products = await _context.Products
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            foreach (var item in cart)
            {
                if (!products.TryGetValue(item.ProductId, out var product) || !product.IsVisible)
                {
                    return (false, $"Sản phẩm {item.ProductName} không còn được bán.", 0);
                }

                if (item.Quantity > product.Stock)
                {
                    return (false, $"Sản phẩm {product.Name} chỉ còn {product.Stock} trong kho.", 0);
                }

                item.Price = product.Price;
                item.ProductName = product.Name;
                item.ImageUrl = product.ImageUrl;
            }

            return (true, null, cart.Sum(i => i.Price * i.Quantity));
        }

        private async Task<(bool Success, string Message, string Code, decimal DiscountAmount)> ApplyVoucherAsync(string voucherCode, decimal subtotal)
        {
            if (string.IsNullOrWhiteSpace(voucherCode))
            {
                return (true, null, null, 0);
            }

            if (User.Identity?.IsAuthenticated != true)
            {
                return (false, "Bạn cần đăng nhập tài khoản để sử dụng voucher.", null, 0);
            }

            var normalizedCode = voucherCode.Trim().ToUpper();
            var voucher = await _context.Vouchers.FirstOrDefaultAsync(v => v.Code.ToUpper() == normalizedCode);
            if (voucher == null || !voucher.IsActive || voucher.ExpiryDate.Date < DateTime.Today || voucher.Quantity <= 0)
            {
                return (false, "Mã giảm giá không hợp lệ hoặc đã hết hạn.", null, 0);
            }

            if (subtotal < voucher.MinOrderAmount)
            {
                return (false, $"Đơn hàng cần tối thiểu {voucher.MinOrderAmount:N0} VNĐ để dùng mã này.", null, 0);
            }

            var user = await _userManager.GetUserAsync(User);
            if (!VoucherEligibilityService.IsUsableBy(voucher, user))
            {
                return (false, "Voucher này không thuộc tài khoản hoặc hạng thành viên của bạn.", null, 0);
            }

            var percentDiscount = voucher.DiscountPercent > 0 ? subtotal * voucher.DiscountPercent / 100 : 0;
            var discountAmount = Math.Max(percentDiscount, voucher.DiscountAmount);
            discountAmount = Math.Min(discountAmount, subtotal);

            return (true, null, voucher.Code, discountAmount);
        }

        private string CreatePaymentCode()
        {
            var prefix = string.IsNullOrWhiteSpace(_sePaySettings.PaymentCodePrefix)
                ? "OGANI"
                : _sePaySettings.PaymentCodePrefix.Trim().ToUpperInvariant();

            return prefix + Guid.NewGuid().ToString("N").Substring(0, 12).ToUpperInvariant();
        }

        private bool IsValidSePayRequest()
        {
            if (string.IsNullOrWhiteSpace(_sePaySettings.WebhookApiKey))
            {
                return false;
            }

            var authorization = Request.Headers["Authorization"].FirstOrDefault();
            const string scheme = "Apikey ";
            return !string.IsNullOrWhiteSpace(authorization) &&
                authorization.StartsWith(scheme, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(authorization.Substring(scheme.Length).Trim(), _sePaySettings.WebhookApiKey.Trim(), StringComparison.Ordinal);
        }

        private static string FormatCurrency(decimal amount)
        {
            return amount % 1 == 0 ? amount.ToString("#,##0") + "đ" : amount.ToString("#,##0.##") + "đ";
        }

        private async Task<(bool Success, string Message, Order Order)> CompleteOrderAsync(Order order)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user != null)
            {
                order.UserId = user.Id;
            }

            var productIds = order.OrderDetails.Select(od => od.ProductId).ToList();
            var products = await _context.Products
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            foreach (var detail in order.OrderDetails)
            {
                if (!products.TryGetValue(detail.ProductId, out var product) || !product.IsVisible)
                {
                    return (false, "Một sản phẩm trong đơn không còn được bán.", null);
                }

                if (detail.Quantity > product.Stock)
                {
                    return (false, $"Sản phẩm {product.Name} chỉ còn {product.Stock} trong kho.", null);
                }

                product.Stock -= detail.Quantity;
                product.SoldCount += detail.Quantity;
                detail.UnitPrice = product.Price;
                detail.Product = product;
            }

            if (!string.IsNullOrWhiteSpace(order.VoucherCode))
            {
                var voucher = await _context.Vouchers.FirstOrDefaultAsync(v => v.Code == order.VoucherCode);
                if (voucher != null && voucher.Quantity > 0)
                {
                    voucher.Quantity -= 1;
                }
            }

            order.OrderDate = DateTime.Now;
            order.Status = OrderStatuses.Pending;
            _context.Orders.Add(order);
            await _context.SaveChangesAsync();
            await TrySendOrderConfirmationAsync(order);

            return (true, null, order);
        }

        private async Task TrySendOrderConfirmationAsync(Order order)
        {
            if (string.IsNullOrWhiteSpace(order.Email))
            {
                _logger.LogWarning("Bỏ qua gửi email xác nhận vì đơn hàng {OrderId} không có email khách hàng.", order.Id);
                return;
            }

            try
            {
                _logger.LogInformation("Chuẩn bị gửi email xác nhận đơn hàng {OrderId} tới {Email}.", order.Id, order.Email);

                var details = await _context.OrderDetails
                    .Include(detail => detail.Product)
                    .Where(detail => detail.OrderId == order.Id)
                    .ToListAsync();

                if (!details.Any())
                {
                    details = order.OrderDetails ?? new List<OrderDetail>();
                }

                var rows = string.Join("", details.Select(detail =>
                    $"<tr><td>{WebUtility.HtmlEncode(detail.Product?.Name ?? detail.ProductId.ToString())}</td><td>{detail.Quantity}</td><td>{detail.UnitPrice:N0} VNĐ</td><td>{detail.Quantity * detail.UnitPrice:N0} VNĐ</td></tr>"));

                var html = $@"
                    <h2>Ogani xác nhận đơn hàng #{order.Id}</h2>
                    <p>Xin chào {WebUtility.HtmlEncode(order.FirstName)} {WebUtility.HtmlEncode(order.LastName)}, đơn hàng của bạn đã được ghi nhận.</p>
                    <p>Trạng thái hiện tại: <strong>{order.Status}</strong></p>
                    <table border='1' cellpadding='8' cellspacing='0'>
                        <thead><tr><th>Sản phẩm</th><th>Số lượng</th><th>Đơn giá</th><th>Thành tiền</th></tr></thead>
                        <tbody>{rows}</tbody>
                    </table>
                    {(string.IsNullOrWhiteSpace(order.VoucherCode) ? "" : $"<p>Voucher: {order.VoucherCode} (-{order.DiscountAmount:N0} VNĐ)</p>")}
                    <p><strong>Tổng thanh toán: {order.TotalAmount:N0} VNĐ</strong></p>
                    <p>Bạn có thể theo dõi đơn hàng tại /Order/Track bằng mã đơn #{order.Id} hoặc số điện thoại {order.Phone}.</p>";

                await _emailSender.SendEmailAsync(order.Email, $"Xác nhận đơn hàng Ogani #{order.Id}", html);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Không gửi được email xác nhận đơn hàng {OrderId} tới {Email}.", order.Id, order.Email);
            }
        }

        private async Task TrySendOrderReceivedAsync(Order order)
        {
            if (string.IsNullOrWhiteSpace(order.Email))
            {
                _logger.LogWarning("Bỏ qua gửi email xác nhận đã nhận đơn vì đơn hàng {OrderId} không có email khách hàng.", order.Id);
                return;
            }

            try
            {
                var rows = string.Join("", order.OrderDetails.Select(detail =>
                    $"<tr><td>{WebUtility.HtmlEncode(detail.Product?.Name ?? detail.ProductId.ToString())}</td><td>{detail.Quantity}</td><td>{detail.UnitPrice:N0} VNĐ</td><td>{detail.Quantity * detail.UnitPrice:N0} VNĐ</td></tr>"));

                var html = $@"
                    <h2>Ogani đã tiếp nhận đơn hàng #{order.Id}</h2>
                    <p>Xin chào {WebUtility.HtmlEncode(order.FirstName)} {WebUtility.HtmlEncode(order.LastName)}, chúng tôi đã nhận được đơn hàng của bạn và đang xử lý.</p>
                    <p>Đơn hàng hiện đang ở trạng thái: <strong>{OrderStatuses.Pending}</strong></p>
                    <table border='1' cellpadding='8' cellspacing='0'>
                        <thead><tr><th>Sản phẩm</th><th>Số lượng</th><th>Đơn giá</th><th>Thành tiền</th></tr></thead>
                        <tbody>{rows}</tbody>
                    </table>
                    {(string.IsNullOrWhiteSpace(order.VoucherCode) ? "" : $"<p>Voucher: {order.VoucherCode} (-{order.DiscountAmount:N0} VNĐ)</p>")}
                    <p><strong>Tổng tạm tính: {order.TotalAmount:N0} VNĐ</strong></p>
                    <p>Bạn sẽ nhận thêm thông báo khi thanh toán được xác nhận thành công.</p>";

                await _emailSender.SendEmailAsync(order.Email, $"Ogani đã nhận đơn hàng #{order.Id}", html);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Không gửi được email xác nhận đã nhận đơn hàng {OrderId} tới {Email}.", order.Id, order.Email);
            }
        }

        [HttpGet]
        public async Task<IActionResult> TestMail(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest("Vui lòng truyền email cần test.");
            }

            try
            {
                await _emailSender.SendEmailAsync(email, "Ogani mail test", "<p>Đây là email test từ Ogani.</p>");
                return Ok(new { success = true, message = $"Đã gửi mail test tới {email}." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gửi mail test thất bại tới {Email}.", email);
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

    }
}
