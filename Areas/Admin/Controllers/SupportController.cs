using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.Data;
using WebApplication1.Models;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class SupportController : Controller
    {
        private readonly ManageAppDbContext _context;

        public SupportController(ManageAppDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Questions()
        {
            var questions = await _context.ProductQuestions
                .Include(q => q.Product)
                .OrderBy(q => q.IsAnswered)
                .ThenByDescending(q => q.CreatedAt)
                .ToListAsync();

            return View(questions);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AnswerQuestion(int id, string answerText)
        {
            var question = await _context.ProductQuestions.FindAsync(id);
            if (question == null)
            {
                return NotFound();
            }

            question.AnswerText = answerText;
            question.IsAnswered = !string.IsNullOrWhiteSpace(answerText);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã lưu câu trả lời cho khách hàng.";
            return RedirectToAction(nameof(Questions));
        }

        public async Task<IActionResult> Reviews()
        {
            var reviews = await _context.Reviews
                .Include(r => r.Product)
                .OrderByDescending(r => r.Id)
                .ToListAsync();

            return View(reviews);
        }

        public async Task<IActionResult> Chat(string sessionId)
        {
            var sessions = await _context.ChatMessages
                .GroupBy(m => m.SessionId)
                .Select(g => new ChatSessionSummary
                {
                    SessionId = g.Key,
                    LastMessage = g.OrderByDescending(m => m.Timestamp).Select(m => m.Message).FirstOrDefault(),
                    LastAt = g.Max(m => m.Timestamp),
                    Count = g.Count()
                })
                .OrderByDescending(s => s.LastAt)
                .ToListAsync();

            sessionId ??= sessions.FirstOrDefault()?.SessionId;
            var messages = string.IsNullOrWhiteSpace(sessionId)
                ? new System.Collections.Generic.List<ChatMessage>()
                : await _context.ChatMessages
                    .Where(m => m.SessionId == sessionId)
                    .OrderBy(m => m.Timestamp)
                    .ToListAsync();

            ViewBag.Sessions = sessions;
            ViewBag.SelectedSessionId = sessionId;
            return View(messages);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReplyChat(string sessionId, string message)
        {
            if (!string.IsNullOrWhiteSpace(sessionId) && !string.IsNullOrWhiteSpace(message))
            {
                _context.ChatMessages.Add(new ChatMessage
                {
                    SessionId = sessionId,
                    SenderName = "Admin",
                    Message = message,
                    IsAdminReply = true,
                    Timestamp = DateTime.Now
                });

                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã gửi phản hồi cho khách hàng.";
            }

            return RedirectToAction(nameof(Chat), new { sessionId });
        }
    }

    public class ChatSessionSummary
    {
        public string SessionId { get; set; }
        public string LastMessage { get; set; }
        public DateTime LastAt { get; set; }
        public int Count { get; set; }
    }
}
