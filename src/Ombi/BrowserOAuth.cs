using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace MediaOAuth
{
    public static class BrowserOAuth
    {
        private static string Read(string key) => Environment.GetEnvironmentVariable("MEDIA_OAUTH_" + key) ?? string.Empty;

        public static void Register(IServiceCollection services)
        {
            if (Read("LOGIN_ID").Length == 0)
            {
                return;
            }

            var subject = Read("SUBJECT");
            var resource = Read("RESOURCE");
            if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(Read("LOGIN_SECRET")) ||
                !Uri.TryCreate(resource, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
                resource.EndsWith("/", StringComparison.Ordinal) || uri.Query.Length > 0 || uri.Fragment.Length > 0 || uri.UserInfo.Length > 0)
            {
                throw new InvalidOperationException("Incomplete OAuth browser configuration");
            }

            services.AddAuthentication()
                .AddCookie("MediaTicket", cookie =>
                {
                    cookie.ExpireTimeSpan = TimeSpan.FromMinutes(2);
                    cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                    cookie.SlidingExpiration = false;
                })
                .AddOpenIdConnect("MediaLogin", options =>
                {
                    options.Authority = Read("ISSUER");
                    options.ClientId = Read("LOGIN_ID");
                    options.ClientSecret = Read("LOGIN_SECRET");
                    options.SignInScheme = "MediaTicket";
                    options.ResponseType = "code";
                    options.UsePkce = true;
                    options.MapInboundClaims = false;
                    options.CallbackPath = "/oauth/callback";
                    options.Events.OnRedirectToIdentityProvider = context =>
                    {
                        context.ProtocolMessage.RedirectUri = resource + "/oauth/callback";
                        return Task.CompletedTask;
                    };
                    options.Events.OnTokenValidated = context =>
                    {
                        if (context.Principal?.FindFirst("sub")?.Value != subject || context.SecurityToken.Issuer != Read("ISSUER"))
                        {
                            context.Fail("Account not authorized");
                        }
                        else
                        {
                            var claims = new[] { new Claim("user", subject), new Claim("identifier", subject), new Claim("AuthType", "Forms") };
                            context.Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Cookies", "user", "identifier"));
                        }

                        return Task.CompletedTask;
                    };
                    options.Events.OnRemoteFailure = context =>
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = 403;
                        return Task.CompletedTask;
                    };
                });
        }

        public static void Use(IApplicationBuilder app)
        {
            if (Read("LOGIN_ID").Length != 0)
            {
                app.Map("/oauth/login", branch => branch.Run(context =>
                    context.ChallengeAsync("MediaLogin", new AuthenticationProperties { RedirectUri = Read("RESOURCE") + "/oauth/finish" })));
            }
        }
    }
}
