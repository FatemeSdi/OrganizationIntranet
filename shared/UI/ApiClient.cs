using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using OrganizationIntranet.Contracts;

namespace OrganizationIntranet.UI;

/// <summary>خطای فراخوانی API با کد وضعیت و پیام فارسی قابل نمایش.</summary>
public sealed class ApiException(HttpStatusCode status, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
}

/// <summary>کلاینت HTTP سمت سرور UI به API: توکن کاربر را از کوکی می‌فرستد، برای مسیرهای api/admin کلید مدیریتی را فقط از UI مدیریت و برای دارنده‌ی INTRANET_ADMIN می‌گذارد و پیام خطای API را به ApiException تبدیل می‌کند.</summary>
public sealed class ApiClient(HttpClient client, IHttpContextAccessor accessor, IConfiguration configuration)
{
    public async Task<T> GetAsync<T>(string path, string? token = null) => await SendAsync<T>(HttpMethod.Get, path, null, token);
    public async Task<T> PostAsync<T>(string path, object? value = null) => await SendAsync<T>(HttpMethod.Post, path, value);
    /// <summary>پاسخ دودویی (مثل تصویر شاخص مطلب)؛ UI آن را بدون تغییر به مرورگر می‌دهد.</summary>
    public async Task<ApiFile> GetFileAsync(string path) => await SendAsync<ApiFile>(HttpMethod.Get, path, null);
    public Task<ApiFileStream> GetFileStreamAsync(string path) => SendAsync<ApiFileStream>(HttpMethod.Get, path, null);
    /// <summary>ارسال فرم چندبخشی (فایل + فیلدها) به API؛ همان احراز هویت و قواعد مدیریتی درخواست JSON را دارد.</summary>
    public async Task<T> PostFormAsync<T>(string path, MultipartFormDataContent form) => await SendAsync<T>(HttpMethod.Post, path, null, null, form);
    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? value, string? token = null, HttpContent? form = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (path.StartsWith("api/admin/", StringComparison.OrdinalIgnoreCase) || path.Equals("api/admin", StringComparison.OrdinalIgnoreCase))
        {
            var context = accessor.HttpContext;
            if (configuration["Ui:Name"] != "Admin" || context is null || !context.Request.Path.StartsWithSegments("/Admin") || !OrganizationIntranet.Authorization.PermissionClaimsExtensions.HasPermission(context.User, AdminPermissions.IntranetAdmin))
                throw new ApiException(HttpStatusCode.Forbidden, "مدیریت فقط از پنل مدیریت مجاز است");
            request.Headers.Add("X-Intranet-Admin", configuration["Api:AdminClientKey"]);
        }
        token ??= accessor.HttpContext?.User.FindFirst("api_token")?.Value;
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (form is not null) request.Content = form;
        else if (value is not null) request.Content = JsonContent.Create(value);
        try
        {
            var context = accessor.HttpContext;
            var cancellationToken = context?.RequestAborted ?? default;
            var streaming = typeof(T) == typeof(ApiFileStream);
            if (streaming && context is null) throw new InvalidOperationException("Streaming requires an active HTTP request.");
            var response = await client.SendAsync(request, streaming ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead, cancellationToken);
            using var bufferedResponse = streaming ? null : response;
            if (streaming) context!.Response.RegisterForDispose(response);
            if (!response.IsSuccessStatusCode)
            {
                var message = response.StatusCode == HttpStatusCode.TooManyRequests ? "تعداد درخواست‌ها بیش از حد مجاز است؛ کمی بعد تلاش کنید" : "درخواست ناموفق بود؛ دوباره تلاش کنید";
                try { message = (await response.Content.ReadFromJsonAsync<OperationResult>())?.Message ?? message; } catch (JsonException) { }
                throw new ApiException(response.StatusCode, message);
            }
            if (typeof(T) == typeof(ApiFile))
                return (T)(object)new ApiFile(await response.Content.ReadAsByteArrayAsync(), response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream",
                    response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
            if (streaming)
                return (T)(object)new ApiFileStream(await response.Content.ReadAsStreamAsync(cancellationToken),
                    response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream",
                    response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"'),
                    response.Content.Headers.ContentLength, response.Content.Headers.ContentDisposition?.DispositionType);
            return (await response.Content.ReadFromJsonAsync<T>()) ?? throw new ApiException(HttpStatusCode.BadGateway, "پاسخ سرویس معتبر نیست");
        }
        catch (HttpRequestException) { throw new ApiException(HttpStatusCode.ServiceUnavailable, "ارتباط با سرویس برقرار نشد"); }
        catch (TaskCanceledException) when (!(accessor.HttpContext?.RequestAborted.IsCancellationRequested ?? false)) { throw new ApiException(HttpStatusCode.GatewayTimeout, "زمان پاسخ سرویس به پایان رسید"); }
    }
}

/// <summary>پاسخ دودویی API (فایل یا تصویر) با نوع محتوا و نام فایل.</summary>
public sealed record ApiFile(byte[] Content, string ContentType, string? FileName = null);
public sealed record ApiFileStream(Stream Content, string ContentType, string? FileName, long? ContentLength, string? DispositionType = null);

/// <summary>پاسخ توکن ورود API: توکن دسترسی، مدت اعتبار، توکن تمدید و (در ورود دومرحله‌ای) نشانه‌ی چالش و روش‌ها.</summary>
public record TokenResponse(string AccessToken = "", int ExpiresIn = 0, string RefreshToken = "", string? ChallengeToken = null, string[]? Methods = null);
