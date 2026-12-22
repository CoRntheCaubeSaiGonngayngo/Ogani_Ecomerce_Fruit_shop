using System;
using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models
{
    public class ChatMessage
    {
        public int Id { get; set; }
        public string SenderId { get; set; }
        public string SenderName { get; set; }

        [Required]
        public string Message { get; set; }

        public bool IsAdminReply { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public string SessionId { get; set; }
    }
}
