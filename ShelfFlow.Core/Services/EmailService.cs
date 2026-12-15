
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace ShelfFlow.API.Services
{
    public sealed class EmailService(
        HttpClient httpClient,
        IConfiguration configuration
    ) : IEmailService
    {
        public async Task SendInvitationAsync(
            string recipient,
            string staffName,
            string invitationLink,
            CancellationToken cancellationToken)
        {
            // 1. Read Resend settings.
            var apiKey = configuration["Resend:ApiKey"];
            var senderEmail = configuration["Resend:SenderEmail"];
            var senderName = configuration["Resend:SenderName"];

            // 2. Ensure required settings exist.
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException(
                    "Resend API key is not configured.");
            }

            if (string.IsNullOrWhiteSpace(senderEmail))
            {
                throw new InvalidOperationException(
                    "Resend sender email is not configured.");
            }

            // 3. Prepare safe HTML values.
            var safeName = WebUtility.HtmlEncode(staffName);
            var safeLink = WebUtility.HtmlEncode(invitationLink);

            // 4. Build the invitation email.
            var emailHtml = $"""
                <!DOCTYPE html>
                <html>
                <body style="font-family: Arial, sans-serif; color: #333;">

                    <h2>Welcome to ShelfFlow!</h2>

                    <p>Hello {safeName},</p>

                    <p>
                        You have been invited to join ShelfFlow
                        as a Sales Assistant.
                    </p>

                    <p>
                        Click the button below to accept your
                        invitation and create your password.
                    </p>

                    <p style="margin: 30px 0;">
                        <a href="{safeLink}"
                           style="
                               background-color: #176B45;
                               color: white;
                               padding: 14px 24px;
                               text-decoration: none;
                               border-radius: 6px;
                               font-weight: bold;
                           ">
                            Accept Invitation
                        </a>
                    </p>

                    <p>
                        This invitation expires in 24 hours.
                    </p>

                    <p>
                        If you were not expecting this invitation,
                        you can ignore this email.
                    </p>

                    <p>Regards,<br />ShelfFlow Team</p>

                </body>
                </html>
                """;

            // 5. Prepare the email request for Resend.
            var emailData = new
            {
                from = $"{senderName ?? "ShelfFlow"} <{senderEmail}>",
                to = new[] { recipient },
                subject = "Your ShelfFlow Staff Invitation",
                html = emailHtml
            };

            // 6. Create the HTTP request.
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://api.resend.com/emails");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", apiKey);

            request.Content = JsonContent.Create(emailData);

            // 7. Send the email.
            using var response = await httpClient.SendAsync(
                request,
                cancellationToken);

            // 8. Check the response.
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                throw new HttpRequestException(
                    $"Resend email delivery request failed. " +
                    $"Status: {(int)response.StatusCode}. " +
                    $"Response: {error}");
            }
        }
    }
}
