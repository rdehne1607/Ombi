using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Ombi.Helpers;

namespace Ombi
{
    // Route by the accepted socket, even behind a reverse proxy. Never trust Host or X-Forwarded-Port.
    internal static class ListenerAccess
    {
        private static readonly int? AdminPort = ParsePort(Environment.GetEnvironmentVariable("OMBI_ADMIN_PORT"));

        private static int? ParsePort(string value)
        {
            if (value == null) return null;
            if (int.TryParse(value, out var port) && port > 0 && port <= 65535) return port;
            throw new InvalidOperationException("Set OMBI_ADMIN_PORT to a distinct TCP port.");
        }

        internal static string[] Bindings(string urls)
        {
            if (AdminPort == null) return new[] { urls };
            var endpoints = urls.Split(';', StringSplitOptions.RemoveEmptyEntries);
            if (endpoints.Length == 0 || endpoints.Any(url => new Uri(url).Port == AdminPort))
                throw new InvalidOperationException("Public and administration ports must differ.");
            return endpoints.Append($"http://0.0.0.0:{AdminPort}").ToArray();
        }

        internal static bool Private(HttpContext context) =>
            AdminPort == null || context.Connection.LocalPort == AdminPort;

        internal static bool Privileged(ClaimsPrincipal user) =>
            user.IsInRole(OmbiRoles.Admin) || user.IsInRole("ApiUser") ||
            user.HasClaim("role", OmbiRoles.Admin) || user.HasClaim("role", "ApiUser");

        internal static async Task Filter(HttpContext context, RequestDelegate next)
        {
            var request = context.Request;
            var path = request.Path;
            if (path == "/interface/admin")
            {
                context.Response.Headers.CacheControl = "no-store";
                await context.Response.WriteAsJsonAsync(Private(context));
                return;
            }

            if (!Private(context))
            {
                var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
                if (path.StartsWithSegments("/Settings") || path.StartsWithSegments("/Wizard") ||
                    path.StartsWithSegments("/usermanagement") || path.StartsWithSegments("/swagger") ||
                    path.StartsWithSegments("/health") || path.StartsWithSegments("/media-settings") ||
                    path == "/media-settings.js" || request.Headers.ContainsKey("ApiKey") ||
                    request.Query.ContainsKey("apikey") ||
                    (action == null ? path.StartsWithSegments("/api") : !ClientAction(action, request.Method)))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }
            }

            await next(context);
        }

        // Grant user operations on MVC action identity, including aliases, independently of URL casing.
        // Existing authorization and ownership checks still apply.
        private static bool ClientAction(ControllerActionDescriptor action, string method)
        {
            var read = HttpMethods.IsGet(method);
            var name = action.MethodInfo.Name;
            if (action.EndpointMetadata.OfType<Attributes.AdminAttribute>().Any()) return false;
            return action.ControllerName switch
            {
                "LibraryRequests" => (read && name == "Page") || (HttpMethods.IsPost(method) && name == "Submit"),
                "Token" => name is "GetToken" or "GetTokenWithPlexToken" or "CompleteMediaLogin"
                    or "OAuth" or "DoesUserRequireAPassword" or "RefreshToken",
                "Status" => read && name is "GetStatus" or "GetInfo" or "WizardStatus",
                "Settings" => read && name is "GetBaseUrl" or "GetClientId" or "GetDefaultLanguage"
                    or "CustomizationSettings" or "LandingPageSettings" or "AuthenticationsSettings"
                    or "GetThemes" or "IssuesEnabled" or "IssueSettings" or "VoteEnabled"
                    or "EmailNotificationSettingsEnabled" or "LidarrEnabled",
                "Identity" => name is "GetCurrentUser" or "GetUserPreferences" or "SetCurrentUserLanguage"
                    or "GetSupportedStreamingCountries" or "SetCurrentUserCountryStreaming" or "UpdateLocalUser"
                    or "AddUserNotificationPreference" or "UnsubscribeUser" or "SubmitResetPassword" or "ResetPassword",
                "Features" => read && name == "GetFeatures",
                "CustomPage" or "Calendar" or "Images" or "RecentlyAdded" or "LandingPage" => read,
                "Search" or "Vote" => true,
                "Request" or "Requests" or "MusicRequest" => read || name is "RequestMovie" or "RequestAlbum"
                    or "RequestTv" or "RequestCollection" or "Search" or "SearchTv" or "SubscribeToMovie"
                    or "SubscribeToTv" or "UnSubscribeToMovie" or "UnSubscribeToTv",
                "Issues" => read || name is "CreateIssue" or "AddComment",
                "Mobile" => name is "AddNotitficationId" or "RemoveNotifications",
                _ => false
            };
        }
    }
}
