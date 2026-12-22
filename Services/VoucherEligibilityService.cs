using System;
using System.Linq;
using WebApplication1.Data.Entities;
using WebApplication1.Models;

namespace WebApplication1.Services
{
    public static class VoucherEligibilityService
    {
        public static bool IsUsableBy(Voucher voucher, ManageUser user, decimal subtotal = 0)
        {
            if (voucher == null || user == null)
            {
                return false;
            }

            if (!voucher.IsActive || voucher.Quantity <= 0 || voucher.ExpiryDate.Date < DateTime.Today)
            {
                return false;
            }

            if (subtotal > 0 && subtotal < voucher.MinOrderAmount)
            {
                return false;
            }

            if (voucher.MinRewardPoints > 0 && user.RewardPoints < voucher.MinRewardPoints)
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(voucher.RequiredCustomerRank) &&
                RankValue(user.CustomerRank) < RankValue(voucher.RequiredCustomerRank))
            {
                return false;
            }

            var eligibleEmails = ParseEmails(voucher.EligibleUserEmails);
            return !eligibleEmails.Any() || eligibleEmails.Contains((user.Email ?? string.Empty).Trim().ToLowerInvariant());
        }

        public static string AudienceLabel(Voucher voucher)
        {
            var parts = new[]
            {
                ParseEmails(voucher.EligibleUserEmails).Any() ? "Email riêng" : null,
                string.IsNullOrWhiteSpace(voucher.RequiredCustomerRank) ? null : $"Từ hạng {voucher.RequiredCustomerRank}",
                voucher.MinRewardPoints > 0 ? $"Từ {voucher.MinRewardPoints:N0} điểm" : null
            }.Where(x => !string.IsNullOrWhiteSpace(x));

            return parts.Any() ? string.Join(", ", parts) : "Tất cả tài khoản";
        }

        public static string[] ParseEmails(string emails)
        {
            return (emails ?? string.Empty)
                .Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(email => email.Trim().ToLowerInvariant())
                .Where(email => !string.IsNullOrWhiteSpace(email))
                .Distinct()
                .ToArray();
        }

        private static int RankValue(string rank)
        {
            return (rank ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "the bach kim" => 3,
                "bạch kim" => 3,
                "bach kim" => 3,
                "the vang" => 2,
                "thẻ vàng" => 2,
                "vang" => 2,
                "the bac" => 1,
                "thẻ bạc" => 1,
                "bac" => 1,
                _ => 0
            };
        }
    }
}
