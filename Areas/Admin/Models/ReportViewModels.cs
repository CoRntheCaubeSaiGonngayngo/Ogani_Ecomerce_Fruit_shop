using System;
using System.Collections.Generic;

namespace WebApplication1.Areas.Admin.Models
{
    public class RevenueReportViewModel
    {
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string Status { get; set; }
        public decimal TotalRevenue { get; set; }
        public int TotalOrders { get; set; }
        public List<ReportStatusRow> StatusRows { get; set; } = new List<ReportStatusRow>();
        public List<ReportOrderRow> Orders { get; set; } = new List<ReportOrderRow>();
    }

    public class ReportStatusRow
    {
        public string Status { get; set; }
        public int Count { get; set; }
        public decimal Revenue { get; set; }
    }

    public class ReportOrderRow
    {
        public int Id { get; set; }
        public DateTime OrderDate { get; set; }
        public string CustomerName { get; set; }
        public string Status { get; set; }
        public decimal TotalAmount { get; set; }
    }
}
