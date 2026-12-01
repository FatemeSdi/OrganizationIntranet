using OrganizationIntranet.Contracts;

namespace OrganizationIntranet.Pages.Library;

/// <summary>
/// ظاهر کتابخانه‌ی اسناد در پورتال (آیکن هر بخش و قالب اعداد)؛ خود فهرست از API می‌آید (مدیریت در Admin/Library).
/// آیکن‌ها مسیرهای SVG ثابتِ کد برنامه‌اند، نه ورودی کاربر.
/// </summary>
public static class LibraryView
{
    private static readonly Dictionary<string, string> Icons = new()
    {
        [LibraryGroups.Rules] = "<path d='M4 4h16v16H4Z'/><path d='M8 8h8M8 12h8M8 16h5'/>",
        [LibraryGroups.Publications] = "<path d='M12 3v12'/><path d='m7 10 5 5 5-5'/><path d='M5 19h14'/>",
        [LibraryGroups.Forms] = "<rect x='4' y='3' width='16' height='18' rx='2'/><path d='M8 8h8M8 12h8M8 16h4'/>",
    };
    public static string Icon(string groupCode) => Icons.GetValueOrDefault(groupCode, Icons[LibraryGroups.Rules]);

    /// <summary>تب «همه» بدون جست‌وجو فقط پیش‌نمایش دسته‌های هر بخش را نشان می‌دهد.</summary>
    public const int PreviewLimit = 6;

    public static IEnumerable<(string GroupCode, string Title, int? RootId, List<LibraryCategoryDto> Items)> Sections(IReadOnlyList<LibraryCategoryDto> categories)
    {
        var children = categories.ToLookup(c => c.CategoryParentId);
        var roots = children[null].OrderBy(c => c.DisplayOrder).ThenBy(c => c.CategoryId).ToList();
        foreach (var root in roots.Where(c => children.Contains(c.CategoryId)))
            yield return (root.GroupCode, root.Title, root.CategoryId, children[root.CategoryId].ToList());
        foreach (var group in LibraryGroups.All)
        {
            var standalone = roots.Where(c => c.GroupCode == group.Code && !children.Contains(c.CategoryId)).ToList();
            if (standalone.Count > 0) yield return (group.Code, group.Title, null, standalone);
        }
    }

    public static HashSet<int> Subtree(int rootId, IReadOnlyList<LibraryCategoryDto> categories)
    {
        var children = categories.ToLookup(c => c.CategoryParentId);
        var ids = new HashSet<int> { rootId };
        var remaining = new Queue<int>(ids);
        while (remaining.TryDequeue(out var id))
            foreach (var child in children[id])
                if (ids.Add(child.CategoryId)) remaining.Enqueue(child.CategoryId);
        return ids;
    }

    public static int DocumentCount(LibraryCategoryDto category, IReadOnlyList<LibraryCategoryDto> categories)
    {
        var ids = Subtree(category.CategoryId, categories);
        return categories.Where(c => ids.Contains(c.CategoryId)).Sum(c => c.DocumentCount);
    }

    public static string CategoryPath(LibraryCategoryDto category, IReadOnlyDictionary<int, LibraryCategoryDto> categories)
    {
        var parts = new Stack<string>();
        var visited = new HashSet<int>();
        while (visited.Add(category.CategoryId))
        {
            parts.Push(category.Title);
            if (category.CategoryParentId is not int id || !categories.TryGetValue(id, out var parent)) break;
            category = parent;
        }
        return string.Join(" / ", parts);
    }

    /// <summary>عدد با ارقام فارسی.</summary>
    public static string Fa(long number) => string.Concat(number.ToString().Select(c => c is >= '0' and <= '9' ? (char)('۰' + (c - '0')) : c));

    /// <summary>حجم فایل خوانا با ارقام فارسی.</summary>
    public static string Size(long bytes) => bytes >= 1048576 ? $"{Fa((long)Math.Round(bytes / 1048576.0 * 10) / 10)} مگابایت".Replace(".", "٫") : $"{Fa(Math.Max(1, bytes / 1024))} کیلوبایت";
}
