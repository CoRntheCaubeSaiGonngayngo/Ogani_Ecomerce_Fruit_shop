using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Areas.Admin.Models
{
    public class UserAdminViewModel
    {
        public string Id { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
        public string DisplayName { get; set; }
        public DateTime BirthDay { get; set; }
        public string Address1 { get; set; }
        public string Address2 { get; set; }
        public string BankAccountInfo { get; set; }
        public int RewardPoints { get; set; }
        public string CustomerRank { get; set; }
        public string RoleName { get; set; }
        public IList<string> Roles { get; set; } = new List<string>();
    }

    public class UserAdminEditViewModel
    {
        public string Id { get; set; }

        [Required]
        public string UserName { get; set; }

        [Required]
        [EmailAddress]
        public string Email { get; set; }

        public string PhoneNumber { get; set; }
        public string DisplayName { get; set; }
        public DateTime BirthDay { get; set; } = DateTime.Today;
        public string Address1 { get; set; }
        public string Address2 { get; set; }
        public string BankAccountInfo { get; set; }
        public int RewardPoints { get; set; }
        public string CustomerRank { get; set; } = "Thuong";
        public string RoleName { get; set; } = "Customer";
        public string NewPassword { get; set; }
    }
}
