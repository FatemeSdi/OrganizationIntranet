using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OrganizationIntranet.UI;

namespace OrganizationIntranet.Pages.Applications;

/// <summary>تصویر کارت سامانه در پورتال: ناشناس فقط تصویر سامانه‌ی عمومی و کاربر واردشده تصویر سامانه‌ای را می‌گیرد که در دسترس اوست؛ تفکیک در API است. با nosniff و کش خصوصی.</summary>
[AllowAnonymous]
public class ImageModel(ApiClient api, IWebHostEnvironment environment) : PageModel
{
    public async Task<IActionResult> OnGetAsync(int id)
    {
        var result = await PublicationImageResult.FromApiAsync(api,
            User.Identity?.IsAuthenticated == true ? $"api/portal/applications/{id}/image" : $"api/public/applications/{id}/image", Response);
        if (result is not FileContentResult { ContentType: "image/jpeg" } jpeg)
            return result;

        // Existing databases may still contain the original bundled JPEGs.
        const string folder = "assets/images/app-logos";
        var assets = environment.WebRootFileProvider;
        foreach (var asset in assets.GetDirectoryContents(folder))
        {
            if (asset.IsDirectory || asset.Length != jpeg.FileContents.Length ||
                !asset.Name.EndsWith("-card.jpg", StringComparison.Ordinal))
                continue;

            using var original = asset.CreateReadStream();
            var bytes = new byte[jpeg.FileContents.Length];
            await original.ReadExactlyAsync(bytes, HttpContext.RequestAborted);
            if (!bytes.AsSpan().SequenceEqual(jpeg.FileContents))
                continue;

            var transparent = assets.GetFileInfo($"{folder}/{Path.ChangeExtension(asset.Name, ".svg")}");
            if (transparent.Exists)
                return File(transparent.CreateReadStream(), "image/svg+xml");
        }

        return result;
    }
}
