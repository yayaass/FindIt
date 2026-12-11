namespace FindIt.Business.Notifications
{
    public interface IEmailSender
    {
        Task<EmailSendResult> SendAsync(Guid messageId, string to, string subject, string body);
    }
}