using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace WebApplication1.Data.Entities
{
    public class ManageUser:IdentityUser
    {
       
        public string DisPlayName { get; set; }

        public DateTime BirthDay { get; set; }
        public string Address1 { get; set; }
        public string Address2 { get; set; }
        public string BankAccountInfo { get; set; }
        public int RewardPoints { get; set; } = 0;
        public string CustomerRank { get; set; } = "Thuong";
        public string RoleName { get; set; } = "Customer";


    }
}
