using FindIt.Persistence.Entities;

namespace FindIt.Business.Common
{
    // The signed-in user who calls a business operation. The role always comes from the
    // signed-in account, never from the request (ADR-002). Services use it for the second role check.
    public sealed record Actor(string UserId, string Role)
    {
        public bool IsStudent => Role == RoleNames.Student;

        public bool IsSecurity => Role == RoleNames.Security;

        public bool IsAdministrator => Role == RoleNames.Administrator;
    }
}
