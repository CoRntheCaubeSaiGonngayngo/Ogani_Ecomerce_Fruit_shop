using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.Data;
using WebApplication1.Models;

namespace WebApplication1.Controllers
{
    public class SupportController : Controller
    {
        private readonly ManageAppDbContext _context;

        public SupportController(ManageAppDbContext context)
        {
            _context = context;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AskProductQuestion(int productId, string userName, string userEmail, string questionText)
        {
            if (!string.IsNullOrWhiteSpace(questionText))
            {
                _context.ProductQuestions.Add(new ProductQuestion
                {
                    ProductId = productId,
                    UserName = userName,
                    UserEmail = userEmail,
                    QuestionText = questionText,
                    CreatedAt = DateTime.Now
                });

                await _context.SaveChangesAsync();
                TempData["QuestionMessage"] = "Câu hỏi của bạn đã được gửi.";
            }

            return RedirectToAction("Details", "Shop", new { id = productId });
        }

        [HttpGet]
        public async Task<IActionResult> ChatMessages(string sessionId)
        {
            sessionId = GetChatSessionId(sessionId);
            var messages = await _context.ChatMessages
                .Where(m => m.SessionId == sessionId)
                .OrderBy(m => m.Timestamp)
                .Select(m => new
                {
                    m.SenderName,
                    m.Message,
                    m.IsAdminReply,
                    time = m.Timestamp.ToString("HH:mm")
                })
                .ToListAsync();

            return Json(new { sessionId, messages });
        }

        [HttpPost]
        public async Task<IActionResult> SendChatMessage(string sessionId, string senderName, string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return Json(new { success = false, message = "Vui lòng nhập nội dung." });
            }

            sessionId = GetChatSessionId(sessionId);
            _context.ChatMessages.Add(new ChatMessage
            {
                SessionId = sessionId,
                SenderName = string.IsNullOrWhiteSpace(senderName) ? "Khách hàng" : senderName,
                Message = message,
                IsAdminReply = false,
                Timestamp = DateTime.Now
            });

            await _context.SaveChangesAsync();
            return Json(new { success = true, sessionId });
        }

        private string GetChatSessionId(string sessionId)
        {
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                sessionId = HttpContext.Session.GetString("ChatSessionId");
            }

            if (string.IsNullOrWhiteSpace(sessionId))
            {
                sessionId = Guid.NewGuid().ToString("N");
            }

            HttpContext.Session.SetString("ChatSessionId", sessionId);
            return sessionId;
        }
    }
}
