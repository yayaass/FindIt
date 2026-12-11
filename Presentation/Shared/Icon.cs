using Microsoft.AspNetCore.Html;

namespace FindIt.Presentation.Shared
{
    // Inline SVG icons (stroke style), so the pages need no icon font or internet connection.
    public static class Icon
    {
        private static readonly Dictionary<string, string> Paths = new(StringComparer.OrdinalIgnoreCase)
        {
            ["search"] = "<circle cx='11' cy='11' r='7.5'/><path d='m21 21-4.6-4.6'/>",
            ["plus"] = "<path d='M12 5v14M5 12h14'/>",
            ["home"] = "<path d='m3 10.5 9-7 9 7V20a1.5 1.5 0 0 1-1.5 1.5H15v-7H9v7H4.5A1.5 1.5 0 0 1 3 20z'/>",
            ["map-pin"] = "<path d='M12 21.5s7-6.1 7-11.8a7 7 0 1 0-14 0c0 5.7 7 11.8 7 11.8z'/><circle cx='12' cy='9.7' r='2.5'/>",
            ["calendar"] = "<rect x='3.5' y='4.5' width='17' height='16.5' rx='2.5'/><path d='M16 2.5v4M8 2.5v4M3.5 10h17'/>",
            ["tag"] = "<path d='M20.6 13.4 13.4 20.6a2 2 0 0 1-2.8 0L3 13V3h10l7.6 7.6a2 2 0 0 1 0 2.8z'/><circle cx='7.5' cy='7.5' r='1.4'/>",
            ["shield"] = "<path d='M12 21.5s8-3.8 8-9.9V5.2L12 2.5 4 5.2v6.4c0 6.1 8 9.9 8 9.9z'/>",
            ["shield-check"] = "<path d='M12 21.5s8-3.8 8-9.9V5.2L12 2.5 4 5.2v6.4c0 6.1 8 9.9 8 9.9z'/><path d='m8.8 12 2.2 2.2 4.3-4.4'/>",
            ["user"] = "<circle cx='12' cy='8' r='4'/><path d='M4 21a8 8 0 0 1 16 0'/>",
            ["users"] = "<circle cx='9' cy='8' r='3.6'/><path d='M2.5 20.5a6.5 6.5 0 0 1 13 0'/><path d='M16 4.6a3.6 3.6 0 0 1 0 6.8M21.5 20.5a6.5 6.5 0 0 0-3.5-5.8'/>",
            ["logout"] = "<path d='M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4'/><path d='m16 17 5-5-5-5M21 12H9'/>",
            ["inbox"] = "<path d='M22 12h-6l-2 3h-4l-2-3H2'/><path d='M5.5 5.1 2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.5-6.9A2 2 0 0 0 16.8 4H7.2a2 2 0 0 0-1.7 1.1z'/>",
            ["package"] = "<path d='M21 8 12 3 3 8v8l9 5 9-5z'/><path d='m3 8 9 5 9-5M12 13v8'/>",
            ["mail"] = "<rect x='2.5' y='4.5' width='19' height='15' rx='2.5'/><path d='m21.5 7-9.5 6.5L2.5 7'/>",
            ["image"] = "<rect x='3' y='3' width='18' height='18' rx='3'/><circle cx='9' cy='9' r='2'/><path d='m21 15-5-5L5 21'/>",
            ["sliders"] = "<path d='M4 21v-7M4 10V3M12 21v-9M12 8V3M20 21v-5M20 12V3M1.5 14h5M9.5 8h5M17.5 16h5'/>",
            ["alert"] = "<path d='M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z'/><path d='M12 9v4M12 17h.01'/>",
            ["clock"] = "<circle cx='12' cy='12' r='9.5'/><path d='M12 6.5V12l3.5 2'/>",
            ["eye-off"] = "<path d='M17.9 17.9A10.1 10.1 0 0 1 12 20C5 20 1 12 1 12a18.5 18.5 0 0 1 5.1-5.9M9.9 4.2A9.1 9.1 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.2 3.2M1 1l22 22'/><path d='M14.1 14.1a3 3 0 1 1-4.2-4.2'/>",
            ["eye"] = "<path d='M1 12s4-8 11-8 11 8 11 8-4 8-11 8S1 12 1 12z'/><circle cx='12' cy='12' r='3'/>",
            ["lock"] = "<rect x='3.5' y='11' width='17' height='10.5' rx='2.5'/><path d='M7.5 11V7.5a4.5 4.5 0 0 1 9 0V11'/>",
            ["check"] = "<path d='M20 6 9 17l-5-5'/>",
            ["x"] = "<path d='M18 6 6 18M6 6l12 12'/>",
            ["check-circle"] = "<circle cx='12' cy='12' r='9.5'/><path d='m8.5 12 2.4 2.4 4.6-4.8'/>",
            ["x-circle"] = "<circle cx='12' cy='12' r='9.5'/><path d='m15 9-6 6M9 9l6 6'/>",
            ["arrow-right"] = "<path d='M5 12h14M13 5l7 7-7 7'/>",
            ["arrow-left"] = "<path d='M19 12H5M11 19l-7-7 7-7'/>",
            ["clipboard"] = "<rect x='8' y='2.5' width='8' height='4' rx='1'/><path d='M16 4.5h2a2 2 0 0 1 2 2V20a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6.5a2 2 0 0 1 2-2h2'/><path d='M8.5 12h7M8.5 16h5'/>",
            ["activity"] = "<path d='M22 12h-4l-3 9L9 3l-3 9H2'/>",
            ["grid"] = "<rect x='3' y='3' width='7.5' height='7.5' rx='1.5'/><rect x='13.5' y='3' width='7.5' height='7.5' rx='1.5'/><rect x='3' y='13.5' width='7.5' height='7.5' rx='1.5'/><rect x='13.5' y='13.5' width='7.5' height='7.5' rx='1.5'/>",
            ["smartphone"] = "<rect x='6' y='2' width='12' height='20' rx='2.5'/><path d='M11 18h2'/>",
            ["wallet"] = "<path d='M19 7V5.5A1.5 1.5 0 0 0 17.5 4H5a2 2 0 0 0 0 4h15a1 1 0 0 1 1 1v10a1 1 0 0 1-1 1H5a2 2 0 0 1-2-2V6'/><path d='M16.5 14h.01'/>",
            ["key"] = "<circle cx='7.5' cy='15.5' r='4.5'/><path d='m10.8 12.2 9.7-9.7M16 7l3 3M18.5 4.5l2 2'/>",
            ["id-card"] = "<rect x='2.5' y='5' width='19' height='14' rx='2.5'/><circle cx='8.5' cy='11' r='2'/><path d='M14 10h4.5M14 14h4.5M5.5 16.5a3 3 0 0 1 6 0'/>",
            ["laptop"] = "<rect x='4' y='4.5' width='16' height='11' rx='1.5'/><path d='M2 19.5h20'/>",
            ["bag"] = "<path d='M5 10a7 7 0 0 1 14 0v10a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2z'/><path d='M9 5.5V4a3 3 0 0 1 6 0v1.5M8.5 14h7'/>",
            ["star"] = "<path d='M12 3l2.6 5.5 6 .7-4.5 4.1 1.3 5.9L12 16.3 6.6 19.2l1.3-5.9L3.4 9.2l6-.7z'/>",
            ["upload"] = "<path d='M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4'/><path d='m17 8-5-5-5 5M12 3v12'/>",
            ["refresh"] = "<path d='M21 12a9 9 0 1 1-2.6-6.4L21 8'/><path d='M21 3v5h-5'/>",
            ["zap"] = "<path d='M13 2 3 14h9l-1 8 10-12h-9z'/>",
            ["menu"] = "<path d='M3 6h18M3 12h18M3 18h18'/>",
            ["edit"] = "<path d='M12 20h9'/><path d='M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z'/>",
            ["ban"] = "<circle cx='12' cy='12' r='9.5'/><path d='m5.3 5.3 13.4 13.4'/>",
            ["filter"] = "<path d='M22 3H2l8 9.5V19l4 2v-8.5z'/>",
            ["database"] = "<ellipse cx='12' cy='5' rx='8.5' ry='3'/><path d='M3.5 5v14c0 1.7 3.8 3 8.5 3s8.5-1.3 8.5-3V5'/><path d='M3.5 12c0 1.7 3.8 3 8.5 3s8.5-1.3 8.5-3'/>",
            ["send"] = "<path d='m22 2-7 20-4-9-9-4z'/><path d='M22 2 11 13'/>",
            ["sparkles"] = "<path d='M12 3v4M12 17v4M3 12h4M17 12h4M5.6 5.6l2.8 2.8M15.6 15.6l2.8 2.8M5.6 18.4l2.8-2.8M15.6 8.4l2.8-2.8'/>",
            ["file"] = "<path d='M14 2.5H6.5a2 2 0 0 0-2 2v15a2 2 0 0 0 2 2h11a2 2 0 0 0 2-2V8z'/><path d='M14 2.5V8h5.5'/>",
            ["hand"] = "<path d='M18 11V6a2 2 0 0 0-4 0v5M14 10V4a2 2 0 0 0-4 0v6M10 10.5V6a2 2 0 0 0-4 0v8'/><path d='M18 8a2 2 0 1 1 4 0v6a8 8 0 0 1-8 8h-2c-2.8 0-4.5-.9-6-2.4l-3.6-3.6a2 2 0 0 1 2.8-2.8L7 15'/>"
        };

        public static IHtmlContent Get(string name, int size = 18, string? cssClass = null)
        {
            string paths = Paths.TryGetValue(name, out string? p) ? p : Paths["package"];
            string cls = cssClass == null ? "fi-icon" : $"fi-icon {cssClass}";

            return new HtmlString(
                $"<svg class='{cls}' width='{size}' height='{size}' viewBox='0 0 24 24' fill='none' stroke='currentColor' " +
                $"stroke-width='1.8' stroke-linecap='round' stroke-linejoin='round' aria-hidden='true'>{paths}</svg>");
        }
    }
}
