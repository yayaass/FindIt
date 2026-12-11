namespace FindIt.Presentation.Filters
{
    // Role policies declared on each controller action (ADR-002).
    public static class Policies
    {
        public const string StudentOnly = "StudentOnly";
        public const string SecurityOnly = "SecurityOnly";
        public const string AdminOnly = "AdminOnly";
    }
}
