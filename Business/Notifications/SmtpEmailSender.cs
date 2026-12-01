using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FindIt.Business.Notifications
{
    // SmtpEmailSender (M2): implements IEmailSender. The only component that talks to the email service (T8).
    public class SmtpEmailSender : IEmailSender
    {
        private readonly NotificationOptions _options;
        private readonly EmailOutageSwitch _outage;
        private readonly ILogger<SmtpEmailSender> _logger;

        public SmtpEmailSender(IOptions<NotificationOptions> options, EmailOutageSwitch outage, ILogger<SmtpEmailSender> logger)
        {
            _options = options.Value;
            _outage = outage;
            _logger = logger;
        }

        public async Task<EmailSendResult> SendAsync(Guid messageId, string to, string subject, string body)
        {
            if (_outage.IsOn)
            {
                return EmailSendResult.TemporaryFailure;
            }

            SmtpSettings smtp = _options.Smtp;

            using MailMessage message = new MailMessage
            {
                From = new MailAddress(ParseAddress(_options.From).Address, ParseAddress(_options.From).DisplayName),
                Subject = subject,
                Body = body,
                IsBodyHtml = true
            };

            try
            {
                message.To.Add(new MailAddress(to));
            }
            catch (FormatException)
            {
                // The address can never work, so trying again is useless.
                return EmailSendResult.PermanentFailure;
            }

            // The same message id on every attempt: a provider that already accepted it can drop the repeat (QAS5).
            message.Headers.Add("Message-ID", $"<{messageId:N}@findit.local>");
            message.Headers.Add("X-FindIt-Message-Id", messageId.ToString());

            using SmtpClient client = new SmtpClient(smtp.Host, smtp.Port)
            {
                EnableSsl = smtp.EnableSsl,
                Timeout = smtp.TimeoutSeconds * 1000,
                DeliveryMethod = SmtpDeliveryMethod.Network
            };

            if (string.IsNullOrEmpty(smtp.UserName) == false)
            {
                client.Credentials = new NetworkCredential(smtp.UserName, smtp.Password);
            }

            try
            {
                await client.SendMailAsync(message);
                return EmailSendResult.Sent;
            }
            catch (SmtpFailedRecipientException ex) when (IsPermanent(ex.StatusCode))
            {
                _logger.LogWarning("Email {MessageId} rejected permanently: {Status}", messageId, ex.StatusCode);
                return EmailSendResult.PermanentFailure;
            }
            catch (SmtpException ex) when (IsPermanent(ex.StatusCode))
            {
                _logger.LogWarning("Email {MessageId} rejected permanently: {Status}", messageId, ex.StatusCode);
                return EmailSendResult.PermanentFailure;
            }
            catch (Exception ex)
            {
                // Connection refused, timeout, 4xx answers: try again later.
                _logger.LogWarning("Email {MessageId} not sent (temporary): {Message}", messageId, ex.Message);
                return EmailSendResult.TemporaryFailure;
            }
        }

        private static bool IsPermanent(SmtpStatusCode code)
        {
            return code == SmtpStatusCode.MailboxUnavailable
                   || code == SmtpStatusCode.MailboxNameNotAllowed
                   || code == SmtpStatusCode.UserNotLocalTryAlternatePath
                   || code == SmtpStatusCode.ExceededStorageAllocation
                   || code == SmtpStatusCode.TransactionFailed;
        }

        private static MailAddress ParseAddress(string value)
        {
            try
            {
                return new MailAddress(value);
            }
            catch (FormatException)
            {
                return new MailAddress("no-reply@findit.local", "FindIt");
            }
        }
    }
}
