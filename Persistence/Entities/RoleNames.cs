namespace FindIt.Persistence.Entities
{
    // The three roles of FindIt (ADR-002). Kept in the lowest layer so every layer can use the same names.
    public static class RoleNames
    {
        public const string Student = "Student";
        public const string Security = "Security";
        public const string Administrator = "Administrator";

        public static readonly string[] All = { Student, Security, Administrator };
    }
}
