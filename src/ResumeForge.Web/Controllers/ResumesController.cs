using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ResumeForge.Application.Resumes;
using ResumeForge.Domain.Common;
using ResumeForge.Web.Security;

namespace ResumeForge.Web.Controllers;

/// <summary>
/// Serves resumes as PDF. A normal MVC controller (not a Blazor component) because a file
/// download is a plain HTTP GET that the browser — or an &lt;iframe&gt; preview — requests directly.
/// </summary>
[Authorize]
[Route("resumes")]
[EnableRateLimiting(RateLimits.Pdf)]
public sealed class ResumesController(IResumeService resumes, IResumePdfRenderer renderer) : Controller
{
    /// <summary>GET /resumes/{id}/pdf — shown inline; add <c>?download=true</c> to save as a file.</summary>
    [HttpGet("{id:int}/pdf")]
    public async Task<IActionResult> Pdf(int id, bool download, CancellationToken ct)
    {
        ResumeDocument document;
        try
        {
            document = await resumes.GetDocumentAsync(id, ct);
        }
        catch (NotFoundException)
        {
            return NotFound(); // also what another user's resume ID gets
        }

        var bytes = renderer.Render(document);

        // Personal data: never let a shared or proxy cache keep a copy.
        Response.Headers.CacheControl = "no-store";

        return download
            ? File(bytes, "application/pdf", FileName(document))
            : File(bytes, "application/pdf");
    }

    /// <summary>"Ada Lovelace - Acme Backend Developer.pdf", limited to safe characters.</summary>
    internal static string FileName(ResumeDocument document)
    {
        var raw = $"{document.Content.FullName} - {document.Title}";
        var safe = new StringBuilder(raw.Length);
        foreach (var c in raw)
        {
            safe.Append(char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' ? c : ' ');
        }

        var name = string.Join(' ', safe.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return (name.Length == 0 ? "Resume" : name[..Math.Min(name.Length, 120)]) + ".pdf";
    }
}
