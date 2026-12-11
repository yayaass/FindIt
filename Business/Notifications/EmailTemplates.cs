using System.Net;
using FindIt.Persistence.Entities;

namespace FindIt.Business.Notifications
{
    // Builds the claim-decision email from public fields only. Emails never carry private details (data view rule).
    public static class EmailTemplates
    {
        public static (string Subject, string Body) ClaimDecided(
            string claimantName,
            ClaimStatus status,
            string categoryName,
            string itemDescription,
            string? reason,
            int claimId)
        {
            bool approved = status == ClaimStatus.Approved;
            string subject = approved
                ? $"FindIt: your claim #{claimId} was approved"
                : $"FindIt: update on your claim #{claimId}";

            string color = approved ? "#059669" : "#dc2626";
            string headline = approved ? "Good news: your claim was approved" : "Your claim was not approved";
            string nextStep = approved
                ? "Please come to the campus security office with your student ID to collect the item."
                : "If you think this is a mistake, you can contact the security office or submit a new claim with more detail.";

            string body = $@"<!DOCTYPE html>
<html><body style=""margin:0;background:#f4f5fb;font-family:Segoe UI,Arial,sans-serif;color:#0f172a"">
<table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""padding:32px 0""><tr><td align=""center"">
<table width=""560"" cellpadding=""0"" cellspacing=""0"" style=""background:#ffffff;border-radius:16px;overflow:hidden;border:1px solid #e5e7f0"">
<tr><td style=""background:linear-gradient(135deg,#4f46e5,#7c3aed);padding:24px 32px;color:#fff;font-size:20px;font-weight:700"">FindIt &middot; Lost &amp; Found</td></tr>
<tr><td style=""padding:32px"">
<p style=""margin:0 0 8px;color:#64748b"">Hello {Encode(claimantName)},</p>
<h2 style=""margin:0 0 16px;color:{color}"">{headline}</h2>
<p style=""margin:0 0 6px""><strong>Item:</strong> {Encode(categoryName)} &ndash; {Encode(itemDescription)}</p>
<p style=""margin:0 0 6px""><strong>Claim:</strong> #{claimId}</p>
<p style=""margin:0 0 18px""><strong>Reason from security:</strong> {Encode(reason ?? "-")}</p>
<p style=""margin:0 0 18px"">{nextStep}</p>
<p style=""margin:0;color:#94a3b8;font-size:12px"">This is an automatic message from FindIt. Please do not reply.</p>
</td></tr></table></td></tr></table></body></html>";

            return (subject, body);
        }

        private static string Encode(string value) => WebUtility.HtmlEncode(value);
    }
}
