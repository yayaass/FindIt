namespace FindIt.Business.Notifications
{
    // Settings of the outbox worker and the email sender (section "Email" in appsettings.json).
    // Retry values are chosen so that QAS5 is met: the longest wait between two attempts is
    // 5 minutes, so an email is sent at most 5 minutes after the service recovers (target: 1 hour).
    public class NotificationOptions
    {
        public const string SectionName = "Email";

        // "Fake" (writes emails to a folder) or "Smtp" (real SMTP server, for example smtp4dev in docker compose)
        public string Mode { get; set; } = "Fake";

        public string From { get; set; } = "FindIt <no-reply@findit.local>";

        // The tests switch the background loop off and run the worker step by step.
        public bool WorkerEnabled { get; set; } = true;

        public int PollIntervalSeconds { get; set; } = 5;

        public int BatchSize { get; set; } = 20;

        public int FirstRetryDelaySeconds { get; set; } = 15;

        public int MaxRetryDelaySeconds { get; set; } = 300;

        // 20 attempts with the delays above cover about 1.4 hours before an event is marked Failed.
        public int MaxAttempts { get; set; } = 20;

        // Allows the administrator to switch on a simulated email outage (demo of QAS5).
        public bool AllowOutageSimulation { get; set; } = true;

        public string FakeOutputFolder { get; set; } = "App_Data/emails";

        public SmtpSettings Smtp { get; set; } = new SmtpSettings();
    }

    public class SmtpSettings
    {
        public string Host { get; set; } = "localhost";

        public int Port { get; set; } = 25;

        public bool EnableSsl { get; set; }

        public string? UserName { get; set; }

        public string? Password { get; set; }

        public int TimeoutSeconds { get; set; } = 10;
    }
}
