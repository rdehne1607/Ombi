using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ombi.Controllers;

[ApiController]
[Route("api/v1/library-requests")]
[Authorize]
public sealed class LibraryRequestsController : ControllerBase
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(10) };

    public record Selection(string Kind, string Title, string Id, int SeriesId, string Language);

    [HttpPost("{operation}")]
    public async Task<IActionResult> Submit(string operation, [FromBody] Selection selection)
    {
        var url = Environment.GetEnvironmentVariable("MEDIA_REQUEST_URL");
        if (string.IsNullOrEmpty(url)) return NotFound();
        if (operation is not ("search" or "request")) return BadRequest();
        var role = selection.Kind switch
        {
            "book" or "music" => "RequestMusic",
            "anime-film" or "movie-subtitle" => "RequestMovie",
            "anime-series" or "episode-subtitle" => "RequestTv",
            _ => null
        };
        if (role == null) return BadRequest();
        if (!User.IsInRole(role) && !User.IsInRole("Admin")) return Forbid();
        using var message = new HttpRequestMessage(HttpMethod.Post, url + "/" + operation);
        message.Content = JsonContent.Create(selection);
        message.Headers.Add("X-Ombi-User", Uri.EscapeDataString(User.Identity?.Name ?? "unknown"));
        using var response = await Client.SendAsync(message, HttpContext.RequestAborted);
        return new ContentResult
        {
            StatusCode = (int)response.StatusCode,
            ContentType = "application/json",
            Content = await response.Content.ReadAsStringAsync()
        };
    }

    [AllowAnonymous]
    [HttpGet("/library-requests")]
    public IActionResult Page()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MEDIA_REQUEST_URL"))) return NotFound();
        var nonce = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
        Response.Headers.CacheControl = "no-store";
        Response.Headers.ContentSecurityPolicy =
            $"default-src 'none'; connect-src 'self'; script-src 'nonce-{nonce}'; style-src 'nonce-{nonce}'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";
        var html = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "library-requests.html"));
        return Content(html.Replace("<style>", $"<style nonce='{nonce}'>").Replace("<script>", $"<script nonce='{nonce}'>"), "text/html");
    }
}
