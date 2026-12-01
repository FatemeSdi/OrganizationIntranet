using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OrganizationIntranet.UI;

namespace OrganizationIntranet.Pages.Library;

/// <summary>دریافت سند منتشرشده از API، به‌صورت دانلود یا نمایش مستقیم فایل اداره برق.</summary>
[AllowAnonymous]
public class DownloadModel(ApiClient api) : PageModel
{
    public Task<IActionResult> OnGetAsync(long id) => GetFileAsync(id, inline: false);
    public Task<IActionResult> OnGetViewAsync(long id) => GetFileAsync(id, inline: true);

    private async Task<IActionResult> GetFileAsync(long id, bool inline)
    {
        try
        {
            var file = await api.GetFileStreamAsync($"api/public/library/documents/{id}/file" + (inline ? "?inline=true" : ""));
            Response.ContentLength = file.ContentLength;
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            if (inline && file.ContentType == "application/pdf" && file.DispositionType == "inline")
            {
                Response.Headers.ContentDisposition = "inline; filename=p100.pdf";
                Response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
                return File(file.Content, file.ContentType);
            }
            return File(file.Content, file.ContentType, file.FileName ?? "document");
        }
        catch (ApiException ex) when ((int)ex.Status == 404) { return NotFound(); }
    }
}
