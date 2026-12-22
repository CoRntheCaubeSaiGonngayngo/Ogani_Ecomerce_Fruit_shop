using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RestSharp;
using RestSharp.Authenticators;
using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using WebApplication1.Models;

namespace WebApplication1.Services
{
    public class EmailSenderService : IEmailSender
    {
        private readonly EmailSettings _emailSettings;
        private readonly ILogger<EmailSenderService> _logger;
        private readonly RestClient _client;

        public EmailSenderService(IOptions<EmailSettings> emailOptions, ILogger<EmailSenderService> logger)
        {
            _emailSettings = emailOptions.Value;
            _logger = logger;

            var options = new RestClientOptions((_emailSettings.ApiBaseUri ?? string.Empty).TrimEnd('/'))
            {
                Authenticator = new HttpBasicAuthenticator("api", _emailSettings.ApiKey)
            };
            _client = new RestClient(options);
        }

        public async Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                _logger.LogWarning("Bỏ qua gửi email vì địa chỉ nhận rỗng.");
                return;
            }

            ValidateSettings();

            _logger.LogInformation("Đang gửi email '{Subject}' tới {Email} qua Mailgun domain {Domain}.", subject, email, _emailSettings.Domain);

            var request = new RestRequest("{domain}/messages", Method.Post);
            request.AlwaysMultipartFormData = true;
            request.AddHeader("Accept", "application/json");
            request.AddUrlSegment("domain", _emailSettings.Domain);
            request.AddParameter("from", ResolveSender());
            request.AddParameter("to", email);
            request.AddParameter("subject", subject);
            request.AddParameter("html", htmlMessage);
            request.AddParameter("text", StripHtml(htmlMessage));

            var response = await _client.ExecuteAsync(request);
            if (!response.IsSuccessful)
            {
                var error = string.IsNullOrWhiteSpace(response.Content) ? response.ErrorMessage : response.Content;
                _logger.LogError(
                    response.ErrorException,
                    "Mailgun trả lỗi khi gửi email tới {Email}. StatusCode={StatusCode}, Error={Error}",
                    email,
                    response.StatusCode,
                    error);
                throw new InvalidOperationException($"Gửi email thất bại: {(int)response.StatusCode} {response.StatusCode} - {error}");
            }

            _logger.LogInformation("Đã gửi email '{Subject}' tới {Email}.", subject, email);
        }

        private void ValidateSettings()
        {
            if (string.IsNullOrWhiteSpace(_emailSettings.ApiBaseUri) ||
                string.IsNullOrWhiteSpace(_emailSettings.ApiKey) ||
                string.IsNullOrWhiteSpace(_emailSettings.Domain))
            {
                throw new InvalidOperationException("Chưa cấu hình EmailSettings: ApiBaseUri, ApiKey hoặc Domain.");
            }

            if (!_emailSettings.ApiKey.TrimStart().StartsWith("key-", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("ApiKey Mailgun có vẻ không đúng định dạng. Private key thường bắt đầu bằng 'key-'.");
            }
        }

        private string ResolveSender()
        {
            var domain = _emailSettings.Domain?.Trim();
            var from = _emailSettings.From?.Trim();
            var fromName = string.IsNullOrWhiteSpace(_emailSettings.FromName) ? "Ogani" : _emailSettings.FromName.Trim();

            if (string.IsNullOrWhiteSpace(from) || !from.EndsWith("@" + domain, StringComparison.OrdinalIgnoreCase))
            {
                from = $"postmaster@{domain}";
            }

            return $"{fromName} <{from}>";
        }

        private static string StripHtml(string html)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return string.Empty;
            }

            return Regex.Replace(html, "<.*?>", " ").Replace("&nbsp;", " ").Trim();
        }
    }
}
