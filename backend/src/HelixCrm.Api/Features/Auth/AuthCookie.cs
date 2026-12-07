using HelixCrm.Api.Common;

namespace HelixCrm.Api.Features.Auth;

/// <summary>The one place the session cookie is written, shared by password sign-in and host single sign-in.</summary>
public static class AuthCookie
{
    public static void Append(HttpContext context, IConfiguration configuration, string token, DateTime expires)
    {
        // "None" is only for a CRM framed from a different site than its own address (needs HTTPS); Lax otherwise.
        var sameSite = configuration["Cookie:SameSite"]?.Trim().ToLowerInvariant() switch
        {
            "none" => SameSiteMode.None,
            "strict" => SameSiteMode.Strict,
            _ => SameSiteMode.Lax
        };
        var secure = context.Request.IsHttps || configuration.GetValue("Cookie:Secure", false) || sameSite == SameSiteMode.None;

        context.Response.Cookies.Append(AuthConstants.CookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite,
            Path = "/",
            Expires = expires
        });
    }
}
