using System;
using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models
{
    public class ProductQuestion
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public Product Product { get; set; }

        public string UserEmail { get; set; }
        public string UserName { get; set; }

        [Required]
        public string QuestionText { get; set; }

        public string AnswerText { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public bool IsAnswered { get; set; } = false;
    }
}
