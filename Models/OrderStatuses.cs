using System.Collections.Generic;

namespace WebApplication1.Models
{
    public static class OrderStatuses
    {
        public const string Pending = "Pending";
        public const string Approved = "Approved";
        public const string Shipping = "Shipping";
        public const string Delivered = "Delivered";
        public const string Failed = "Failed";
        public const string Cancelled = "Cancelled";

        public static readonly IReadOnlyList<string> All = new[]
        {
            Pending,
            Approved,
            Shipping,
            Delivered,
            Failed,
            Cancelled
        };
    }
}
