using FindIt.Persistence.Entities;
using Microsoft.AspNetCore.Html;

namespace FindIt.Presentation.Shared
{
    // Small display helpers shared by the Razor views (badges, colors, relative times).
    public static class Ui
    {
        private static readonly string[] Tones = { "indigo", "teal", "amber", "rose", "sky", "violet", "lime", "orange" };

        public static string CategoryIcon(string? categoryName)
        {
            string name = (categoryName ?? string.Empty).ToLowerInvariant();

            if (name.Contains("phone")) return "smartphone";
            if (name.Contains("wallet") || name.Contains("purse")) return "wallet";
            if (name.Contains("key")) return "key";
            if (name.Contains("id") || name.Contains("card")) return "id-card";
            if (name.Contains("laptop") || name.Contains("computer")) return "laptop";
            if (name.Contains("bag") || name.Contains("backpack")) return "bag";
            return "package";
        }

        public static string CategoryTone(string? categoryName)
        {
            int hash = 0;
            foreach (char c in categoryName ?? string.Empty)
            {
                hash = unchecked(hash * 31 + c);
            }

            return Tones[Math.Abs(hash % Tones.Length)];
        }

        public static IHtmlContent TypeBadge(ItemType type)
        {
            return type == ItemType.Found
                ? new HtmlString("<span class='fi-badge fi-badge-found'><span class='dot'></span>Found</span>")
                : new HtmlString("<span class='fi-badge fi-badge-lost'><span class='dot'></span>Lost</span>");
        }

        public static IHtmlContent StatusPill(ItemStatus status)
        {
            return status switch
            {
                ItemStatus.Open => new HtmlString("<span class='fi-pill fi-pill-open'>Open</span>"),
                ItemStatus.ClaimApproved => new HtmlString("<span class='fi-pill fi-pill-approved'>Claim approved</span>"),
                _ => new HtmlString("<span class='fi-pill fi-pill-returned'>Returned</span>")
            };
        }

        public static IHtmlContent ClaimPill(ClaimStatus status)
        {
            return status switch
            {
                ClaimStatus.Pending => new HtmlString("<span class='fi-pill fi-pill-pending'>Pending review</span>"),
                ClaimStatus.Approved => new HtmlString("<span class='fi-pill fi-pill-approved'>Approved</span>"),
                _ => new HtmlString("<span class='fi-pill fi-pill-rejected'>Rejected</span>")
            };
        }

        public static IHtmlContent OutboxPill(OutboxStatus status)
        {
            return status switch
            {
                OutboxStatus.Sent => new HtmlString("<span class='fi-pill fi-pill-approved'>Sent</span>"),
                OutboxStatus.Failed => new HtmlString("<span class='fi-pill fi-pill-rejected'>Failed</span>"),
                _ => new HtmlString("<span class='fi-pill fi-pill-pending'>Pending</span>")
            };
        }

        public static string TimeAgo(DateTime utc)
        {
            TimeSpan span = DateTime.UtcNow - DateTime.SpecifyKind(utc, DateTimeKind.Utc);

            if (span.TotalMinutes < 1) return "just now";
            if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes} min ago";
            if (span.TotalHours < 24) return $"{(int)span.TotalHours} h ago";
            if (span.TotalDays < 2) return "yesterday";
            if (span.TotalDays < 30) return $"{(int)span.TotalDays} days ago";
            return utc.ToString("d MMM yyyy");
        }

        public static string Date(DateTime value) => value.ToString("ddd, d MMM yyyy");

        public static string Initials(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "?";
            }

            string[] parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string initials = parts.Length == 1 ? parts[0][..1] : $"{parts[0][0]}{parts[^1][0]}";
            return initials.ToUpperInvariant();
        }

        public static string RoleTone(string role) => role switch
        {
            RoleNames.Security => "teal",
            RoleNames.Administrator => "violet",
            _ => "indigo"
        };
    }
}

namespace FindIt.Presentation.Shared
{
    // Model of the small thumbnail partial (_Thumb): photo if there is one, otherwise a category picture.
    public record Thumb(string? Photo, string Category, int Size = 26);
}
