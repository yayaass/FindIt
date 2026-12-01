using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace FindIt.Business.Notifications
{
    // The fake sender of task R4. It behaves like a provider that remembers message ids:
    // a message id that was already accepted is never delivered twice (idempotent handler).
    // Emails are written as .html files to App_Data/emails so they can be opened in a browser.
    public class FakeEmailSender : IEmailSender
    {
        private readonly ConcurrentDictionary<Guid, SentEmail> _delivered = new();
        private readonly EmailOutageSwitch _outage;
        private readonly string? _outputFolder;
        private int _attempts;
        private int _repeatedAfterSuccess;

        public FakeEmailSender(IOptions<NotificationOptions> options, EmailOutageSwitch outage, IWebHostEnvironment? environment = null)
        {
            _outage = outage;

            if (environment != null && string.IsNullOrWhiteSpace(options.Value.FakeOutputFolder) == false)
            {
                string folder = options.Value.FakeOutputFolder;
                _outputFolder = Path.IsPathRooted(folder) ? folder : Path.Combine(environment.ContentRootPath, folder);
                Directory.CreateDirectory(_outputFolder);
            }
        }

        // Test hook: the next N calls fail with this result (used by the QAS5 tests).
        public int FailNextCalls { get; set; }

        public EmailSendResult FailureResult { get; set; } = EmailSendResult.TemporaryFailure;

        public IReadOnlyCollection<SentEmail> Delivered => _delivered.Values.ToList();

        public int Attempts => _attempts;

        // How many times a message id that was already delivered was sent again (QAS5: must stay 0).
        public int RepeatedAfterSuccess => _repeatedAfterSuccess;

        public Task<EmailSendResult> SendAsync(Guid messageId, string to, string subject, string body)
        {
            Interlocked.Increment(ref _attempts);

            if (_outage.IsOn)
            {
                return Task.FromResult(EmailSendResult.TemporaryFailure);
            }

            if (FailNextCalls > 0)
            {
                FailNextCalls--;
                return Task.FromResult(FailureResult);
            }

            if (_delivered.ContainsKey(messageId))
            {
                Interlocked.Increment(ref _repeatedAfterSuccess);
                return Task.FromResult(EmailSendResult.Sent);
            }

            SentEmail email = new SentEmail(messageId, to, subject, body, DateTime.UtcNow);
            _delivered[messageId] = email;

            if (_outputFolder != null)
            {
                string file = Path.Combine(_outputFolder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}_{messageId:N}.html");
                File.WriteAllText(file, $"<!-- To: {to} | Subject: {subject} | Message-Id: {messageId} -->\n{body}");
            }

            return Task.FromResult(EmailSendResult.Sent);
        }
    }

    public record SentEmail(Guid MessageId, string To, string Subject, string Body, DateTime SentAt);
}
