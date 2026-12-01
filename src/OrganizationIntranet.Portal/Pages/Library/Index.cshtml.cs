using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OrganizationIntranet.Contracts;
using OrganizationIntranet.UI;

namespace OrganizationIntranet.Pages.Library;

/// <summary>
/// قوانین و مقررات، انتشارات و فرم‌های سازمانی برای همه (بدون ورود): تب بخش، دسته، جست‌وجو و دانلود. داده از API (مدیریت در پنل) می‌آید؛
/// فیلتر و صفحه‌بندی با query string انجام می‌شود.
/// </summary>
[AllowAnonymous]
public class IndexModel(ApiClient api) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Group { get; set; }
    [BindProperty(SupportsGet = true)] public int? Category { get; set; }
    [BindProperty(SupportsGet = true)] public string? Q { get; set; }
    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;
    public const int PageSize = 10;
    public int TotalDocuments { get; private set; }
    public int TotalPages => (TotalDocuments + PageSize - 1) / PageSize;
    public IReadOnlyList<LibraryCategoryDto> CategoryOptions { get; private set; } = [];
    public IReadOnlyList<LibraryCategoryDto> ExtraSections { get; private set; } = [];
    public LibraryCategoryDto? CurrentExtraSection { get; private set; }
    private readonly Dictionary<int, HashSet<int>> sectionIds = [];
    private readonly HashSet<int> extraCategoryIds = [];

    /// <summary>همه‌ی سندهای منطبق با جست‌وجو (پیش از فیلتر بخش و دسته)؛ شمار تب‌ها از همین می‌آید.</summary>
    private LibraryCatalogDto catalog = new([], [], 0);
    public bool HasAnyContent { get; private set; }
    public bool ApiUnavailable { get; private set; }
    /// <summary>در نمای اولیه کارت‌های دسته نیز نمایش داده می‌شوند.</summary>
    public bool IsOverview => Group is null && Category is null && Q is null;
    public IReadOnlyList<LibraryCategoryDto> Categories { get; private set; } = [];
    public int CountAll => catalog.Total;
    public int Count(string group) => catalog.Categories.Where(c => c.GroupCode == group && !extraCategoryIds.Contains(c.CategoryId)).Sum(c => c.DocumentCount);
    public int CountSection(int id) => catalog.Categories.Where(c => sectionIds[id].Contains(c.CategoryId)).Sum(c => c.DocumentCount);

    /// <summary>سندهای فیلترشده‌ی بخش و دسته، به ترتیب بخش و دسته.</summary>
    public IReadOnlyList<LibraryDocumentDto> Documents { get; private set; } = [];
    public IEnumerable<IGrouping<string, LibraryDocumentDto>> DocumentsByGroup => Documents.GroupBy(d => d.GroupCode);

    public async Task<IActionResult> OnGetAsync()
    {
        Q = string.IsNullOrWhiteSpace(Q) ? null : Q.Trim()[..Math.Min(Q.Trim().Length, LibraryRules.MaxSearchLength)];
        if (!LibraryGroups.IsValid(Group)) Group = null;
        try
        {
            catalog = await api.GetAsync<LibraryCatalogDto>("api/public/library?documents=true" + (Q is null ? "" : "&q=" + Uri.EscapeDataString(Q)));
            Categories = Q is null ? catalog.Categories : (await api.GetAsync<LibraryCatalogDto>("api/public/library")).Categories;
        }
        catch (ApiException) { ApiUnavailable = true; return Page(); }
        var parentIds = Categories.Select(c => c.CategoryParentId).ToHashSet();
        ExtraSections = Categories.Where(c => c.CategoryParentId is null && parentIds.Contains(c.CategoryId)
            && !LibraryGroups.IsDefaultRoot(c.GroupCode, c.Title)).OrderBy(c => c.DisplayOrder).ThenBy(c => c.CategoryId).ToList();
        foreach (var section in ExtraSections)
        {
            var ids = LibraryView.Subtree(section.CategoryId, Categories);
            sectionIds.Add(section.CategoryId, ids);
            extraCategoryIds.UnionWith(ids);
        }
        if (Category is int id)
        {
            var selected = Categories.FirstOrDefault(c => c.CategoryId == id && (Group is null || c.GroupCode == Group));
            Category = selected?.CategoryId;
            Group ??= selected?.GroupCode;
        }
        if (Category is int selectedId)
            CurrentExtraSection = ExtraSections.FirstOrDefault(c => sectionIds[c.CategoryId].Contains(selectedId));
        var subtree = Category is int rootId ? LibraryView.Subtree(rootId, Categories) : null;
        if (Group is not null)
            CategoryOptions = Categories.Where(c => c.GroupCode == Group
                && (c.CategoryParentId.HasValue || c.DocumentCount > 0)
                && InScope(c.CategoryId)).ToList();
        var matches = catalog.Documents.Where(d => (Group is null || d.GroupCode == Group) && InScope(d.CategoryId)).ToList();
        if (Category.HasValue && matches.Count == 1 && matches[0].CategoryId == Category && LibraryRules.IsElectricalDepartmentPdf(matches[0]))
            return RedirectToPage("Download", "View", new { id = matches[0].DocumentId });
        TotalDocuments = matches.Count;
        HasAnyContent = TotalDocuments > 0;
        PageNumber = Math.Clamp(PageNumber, 1, Math.Max(1, TotalPages));
        Documents = matches.Skip((PageNumber - 1) * PageSize).Take(PageSize).ToList();
        return Page();

        bool InScope(int categoryId) => (subtree is null || subtree.Contains(categoryId))
            && (Group is null || CurrentExtraSection is not null || !extraCategoryIds.Contains(categoryId));
    }
}
