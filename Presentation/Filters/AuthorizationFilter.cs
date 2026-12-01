using System.Security.Claims;
using FindIt.Business.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace FindIt.Presentation.Filters
{
    // AuthorizationFilter (M2 component catalog, cross-cutting, Identity and Authorization module).
    //
    // Every request passes the ASP.NET Core authorization middleware. Program.cs sets a fallback policy
    // (signed-in user required = default deny) and each action declares its role policy (Policies).
    // This class is the single place that sees every refused request: it writes the attempt to the
    // security log (QAS1: user, action, time) and then lets the framework answer 401 or 403.
    public class AuthorizationFilter : IAuthorizationMiddlewareResultHandler
    {
        private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new AuthorizationMiddlewareResultHandler();

        public async Task HandleAsync(
            RequestDelegate next,
            HttpContext context,
            AuthorizationPolicy policy,
            PolicyAuthorizationResult authorizeResult)
        {
            bool signedIn = context.User.Identity?.IsAuthenticated == true;

            // Log every 403 (wrong role) and every state-changing request without a sign-in (401).
            bool shouldLog = authorizeResult.Forbidden
                             || (authorizeResult.Challenged && HttpMethods.IsGet(context.Request.Method) == false);

            if (shouldLog)
            {
                string? userId = signedIn ? context.User.FindFirstValue(ClaimTypes.NameIdentifier) : null;
                string role = signedIn ? (context.User.FindFirstValue(ClaimTypes.Role) ?? "none") : "anonymous";
                string detail = $"{context.Request.Method} {context.Request.Path} refused " +
                                $"({(authorizeResult.Forbidden ? "403" : "401")}, role {role}, ip {context.Connection.RemoteIpAddress}).";

                try
                {
                    IAuditLogService auditLog = context.RequestServices.GetRequiredService<IAuditLogService>();
                    await auditLog.RecordDeniedAsync(userId, detail);
                }
                catch (Exception ex)
                {
                    // Logging must never turn a refusal into an allowed request.
                    context.RequestServices.GetRequiredService<ILogger<AuthorizationFilter>>()
                        .LogError(ex, "Could not write the security log entry: {Detail}", detail);
                }
            }

            await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);
        }
    }
}
