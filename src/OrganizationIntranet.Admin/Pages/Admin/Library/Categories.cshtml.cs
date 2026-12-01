using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OrganizationIntranet.Contracts;
using OrganizationIntranet.UI;

namespace OrganizationIntranet.Pages.Admin.Library;

/// <summary>دسته‌بندی‌های کتابخانه داخل سه بخش ثابت: ساخت، تغییر عنوان و ترتیب، فعال/غیرفعال (دسته‌ی غیرفعال سندهایش را از پورتال محو می‌کند) و حذف دسته‌ی بدون سند.</summary>
[Authorize(Policy = AdminPermissions.LibraryEditPolicy), OrganizationIntranet.Admin.Authorization.PostRequiresPermission(AdminPermissions.LibraryEdit)]
public class CategoriesModel(ApiClient api) : PageModel
{
    [BindProperty] public string? GroupCode { get; set; } = LibraryGroups.Rules;
    [BindProperty] public string? Title { get; set; }
    [BindProperty] public int DisplayOrder { get; set; }
    [BindProperty] public int? CategoryParentId { get; set; }
    [BindProperty] public string? NewCategorySection { get; set; }
    [BindProperty] public string? SectionTitle { get; set; }
    [BindProperty(SupportsGet = true)] public int? NewSectionId { get; set; }
    [BindProperty] public bool IsActive { get; set; } = true;
    [BindProperty(SupportsGet = true)] public string? Section { get; set; }
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;
    public List<LibraryCategoryAdminDto> Categories { get; private set; } = [];
    public List<(LibraryCategoryAdminDto Category, int Depth)> Rows { get; private set; } = [];
    public int Total { get; private set; }
    public string? ErrorMessage { get; private set; }
    public IEnumerable<LibraryCategoryAdminDto> RootSections => Categories.Where(c => c.IsActive && c.CategoryParentId is null &&
        !LibraryGroups.IsDefaultRoot(c.GroupCode, c.Title)).OrderBy(c => c.DisplayOrder).ThenBy(c => c.CategoryId);

    public IEnumerable<(LibraryCategoryAdminDto Category, int Depth)> OrderedCategories(string groupCode)
    {
        var children = Categories.Where(c => c.GroupCode == groupCode)
            .OrderBy(c => c.DisplayOrder).ThenBy(c => c.CategoryId).ToLookup(c => c.CategoryParentId);
        return Visit(null, 0);

        IEnumerable<(LibraryCategoryAdminDto Category, int Depth)> Visit(int? parentId, int depth)
        {
            foreach (var category in children[parentId])
            {
                yield return (category, depth);
                foreach (var descendant in Visit(category.CategoryId, depth + 1))
                    yield return descendant;
            }
        }
    }

    private async Task LoadAsync()
    {
        Categories = await api.GetAsync<List<LibraryCategoryAdminDto>>("api/admin/library/categories");
        NewCategorySection ??= RootSections.Any(c => c.CategoryId == NewSectionId) ? $"root:{NewSectionId}" : GroupCode;
        var rootFilter = Section?.StartsWith("root:", StringComparison.Ordinal) == true &&
            int.TryParse(Section.AsSpan(5), out var rootId)
            ? RootSections.FirstOrDefault(c => c.CategoryId == rootId) : null;
        if (rootFilter is null && !LibraryGroups.IsValid(Section)) Section = null;
        Search = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
        if (Search?.Length > LibraryRules.MaxSearchLength) Search = Search[..LibraryRules.MaxSearchLength];
        static string Normalize(string value) => value.Replace('ي', 'ی').Replace('ك', 'ک').Replace('‌', ' ');
        var matches = LibraryGroups.All.Where(group => Section is null || group.Code == (rootFilter?.GroupCode ?? Section))
            .SelectMany(group => OrderedCategories(group.Code))
            .Where(row => rootFilter is null || row.Category.CategoryId == rootFilter.CategoryId || IsInSection(row.Category, rootFilter.CategoryId))
            .Where(row => Search is null || Normalize(row.Category.Title).Contains(Normalize(Search), StringComparison.OrdinalIgnoreCase))
            .ToList();
        Total = matches.Count;
        PageNumber = Math.Clamp(PageNumber, 1, Math.Max(1, (Total + LibraryRules.PageSize - 1) / LibraryRules.PageSize));
        Rows = matches.Skip((PageNumber - 1) * LibraryRules.PageSize).Take(LibraryRules.PageSize).ToList();
    }

    private RedirectToPageResult ReturnToList() => RedirectToPage(new { section = Section, search = Search, pageNumber = PageNumber });
    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostCreateSectionAsync()
    {
        try
        {
            var title = SectionTitle?.Trim();
            if (string.IsNullOrEmpty(title)) { ErrorMessage = "نام بخش را وارد کنید"; await LoadAsync(); return Page(); }
            if (LibraryGroups.All.Any(g => LibraryGroups.IsDefaultRoot(g.Code, title)))
            { ErrorMessage = "بخشی با این نام وجود دارد"; await LoadAsync(); return Page(); }
            await api.PostAsync<OperationResult>("api/admin/library/categories", new LibraryCategoryRequest(LibraryGroups.Rules, title));
            await LoadAsync();
            var section = RootSections.Single(c => c.GroupCode == LibraryGroups.Rules && c.Title == title);
            TempData["SuccessMessage"] = "بخش تازه ثبت شد";
            return RedirectToPage(new { newSectionId = section.CategoryId, section = Section, search = Search, pageNumber = PageNumber });
        }
        catch (ApiException ex) when ((int)ex.Status is 400 or 404)
        { ErrorMessage = ex.Message; await LoadAsync(); return Page(); }
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        try
        {
            if (!ModelState.IsValid) { ErrorMessage = "ترتیب یا دستهٔ والد معتبر نیست"; await LoadAsync(); return Page(); }
            var group = NewCategorySection ?? GroupCode;
            var parentId = CategoryParentId;
            if (group?.StartsWith("root:", StringComparison.Ordinal) == true)
            {
                await LoadAsync();
                var root = int.TryParse(group.AsSpan(5), out var id) ? RootSections.FirstOrDefault(c => c.CategoryId == id) : null;
                if (root is null) { ErrorMessage = "بخش انتخاب‌شده معتبر نیست"; return Page(); }
                group = root.GroupCode;
                if (parentId is int selected && !Categories.Any(c => c.CategoryId == selected && c.GroupCode == group &&
                    (selected == root.CategoryId || IsInSection(c, root.CategoryId))))
                { ErrorMessage = "دستهٔ والد باید در بخش انتخاب‌شده باشد"; return Page(); }
                parentId ??= root.CategoryId;
            }
            var result = await api.PostAsync<OperationResult>("api/admin/library/categories", new LibraryCategoryRequest(group, Title, DisplayOrder, true, parentId));
            TempData["SuccessMessage"] = result.Message;
            return ReturnToList();
        }
        catch (ApiException ex) when ((int)ex.Status is 400 or 404) { ErrorMessage = ex.Message; await LoadAsync(); return Page(); }
    }

    private bool IsInSection(LibraryCategoryAdminDto category, int rootId)
    {
        var visited = new HashSet<int>();
        while (category.CategoryParentId is int parentId && visited.Add(parentId))
        {
            if (parentId == rootId) return true;
            var parent = Categories.FirstOrDefault(c => c.CategoryId == parentId);
            if (parent is null) break;
            category = parent;
        }
        return false;
    }
    /// <summary>ذخیره‌ی عنوان، ترتیب و وضعیت یک دسته (بخش آن عوض نمی‌شود).</summary>
    public async Task<IActionResult> OnPostUpdateAsync(int id)
    {
        try
        {
            if (!ModelState.IsValid) { ErrorMessage = "ترتیب یا دستهٔ والد معتبر نیست"; await LoadAsync(); return Page(); }
            var result = await api.PostAsync<OperationResult>($"api/admin/library/categories/{id}", new LibraryCategoryRequest(GroupCode, Title, DisplayOrder, IsActive, CategoryParentId));
            TempData["SuccessMessage"] = result.Message;
            return ReturnToList();
        }
        catch (ApiException ex) when ((int)ex.Status is 400 or 404) { ErrorMessage = ex.Message; await LoadAsync(); return Page(); }
    }
    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        try
        {
            var result = await api.PostAsync<OperationResult>($"api/admin/library/categories/{id}/delete");
            TempData["SuccessMessage"] = result.Message;
            return ReturnToList();
        }
        catch (ApiException ex) when ((int)ex.Status is 400 or 404) { ErrorMessage = ex.Message; await LoadAsync(); return Page(); }
    }
}
