param(
    [Parameter(Mandatory)][string]$FormsRoot,
    [Parameter(Mandatory)][string]$MediaCsv,
    [Parameter(Mandatory)][string]$SubjectCsv,
    [Parameter(Mandatory)][string]$Manifest
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $FormsRoot).Path
$folders = 'InteranetMediFiles', 'MediFilesssssssss'
$subjects = @{}
$items = [System.Collections.Generic.List[object]]::new()
foreach ($subject in Import-Csv -LiteralPath $SubjectCsv -Encoding UTF8) {
    $subjects.Add($subject.SubjectId, $subject)
}

function Get-Category($subject) {
    $parts = [System.Collections.Generic.List[string]]::new()
    $seen = [System.Collections.Generic.HashSet[string]]::new()
    while ($true) {
        if (-not $seen.Add($subject.SubjectId)) { throw 'Cycle in legacy subjects.' }
        $parts.Insert(0, $subject.SubjectName.Trim())
        if ($subject.SubjectMainId -eq '0') { break }
        $subject = $subjects[$subject.SubjectMainId]
        if ($null -eq $subject) { throw 'Missing parent in legacy subjects.' }
    }
    $group = switch ($subject.SubjectId) {
        '2' { 'forms' }
        { $_ -in '4', '5', '26' } { 'rules' }
        default { 'publications' }
    }
    @{ group = $group; category = ($parts -join ' / ') }
}

$categories = @{}
foreach ($id in $subjects.Keys | Sort-Object { [int]$_ }) {
    $category = Get-Category $subjects[$id]
    $categories[$id] = $category
    $items.Add(@{ group = $category.group; category = $category.category; categoryOnly = $true })
}

$byName = @{}
$files = foreach ($folder in $folders) {
    Get-ChildItem -LiteralPath (Join-Path $root $folder) -File -Force -Recurse | Sort-Object FullName
}
foreach ($file in $files) {
    if (-not $byName.ContainsKey($file.Name)) { $byName[$file.Name] = @{} }
    $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
    $versions = $byName[$file.Name]
    if (-not $versions.ContainsKey($hash)) {
        $versions[$hash] = @{ paths = [System.Collections.Generic.List[string]]::new(); used = $false }
    }
    $versions[$hash].paths.Add([IO.Path]::GetRelativePath($root, $file.FullName))
}

foreach ($row in Import-Csv -LiteralPath $MediaCsv -Encoding UTF8) {
    $category = $categories[$row.SubjectId]
    if ($null -eq $category) { throw "Missing subject for media $($row.MediaId)." }
    $name = $row.MediaFileName.Trim()
    if ($row.MediaId -eq '516' -and -not $byName.ContainsKey($name)) { $name = '516.docx' }
    $title = "$($row.MediaName.Trim()) [رسانه $($row.MediaId)]"
    $description = "تاریخ ثبت قدیم: $($row.CreateDate) | شناسه کاربر قدیم: $($row.UserId) | شناسه موضوع: $($row.SubjectId)`nکلیدواژه‌ها: $($row.MediaKeys)`nتوضیحات: $($row.ExteraExplain)`nنام پیوست در مبدأ: $($row.MediaFileName)"
    if ($name -in '', 'NULL') {
        $items.Add(@{ group = $category.group; category = $category.category; title = "$title (بدون پیوست)"
            description = $description; metadata = ($row | ConvertTo-Json -Depth 3) })
        continue
    }
    if (-not $byName.ContainsKey($name)) { throw "Missing attachment for media $($row.MediaId): $name" }
    $versions = $byName[$name]
    foreach ($hash in $versions.Keys | Sort-Object) {
        $version = $versions[$hash]
        $version.used = $true
        $versionTitle = if ($versions.Count -gt 1) { "$title [$($hash.Substring(0, 12))]" } else { $title }
        $items.Add(@{ file = $version.paths[0]; group = $category.group; category = $category.category
            title = $versionTitle; description = "$description`nمسیرهای مبدأ: $($version.paths -join ' | ')" })
    }
}

foreach ($name in $byName.Keys | Sort-Object) {
    foreach ($hash in $byName[$name].Keys | Sort-Object) {
        $version = $byName[$name][$hash]
        if ($version.used) { continue }
        $items.Add(@{ file = $version.paths[0]; group = 'publications'; category = 'آرشیو اینترانت قبلی / فایل‌های بدون رکورد'
            title = "$name [$($hash.Substring(0, 12))]"; description = "مسیرهای مبدأ: $($version.paths -join ' | ')" })
    }
}

foreach ($item in $items) {
    if (-not $item.file) { continue }
    switch ([IO.Path]::GetFileName($item.file)) {
        '528.doc' {
            $zip = [IO.Compression.ZipFile]::OpenRead((Join-Path $root $item.file))
            try {
                if ($null -eq $zip.GetEntry('word/document.xml')) { throw 'Unexpected format for 528.doc.' }
                $item.downloadName = '528.docx'
            } finally { $zip.Dispose() }
        }
        'Thumbs.db' {
            $item.archiveOriginal = $true
            $item.inactive = $true
        }
    }
}

$items | ConvertTo-Json -Depth 5 -AsArray | Set-Content -LiteralPath $Manifest -Encoding utf8
Write-Output "Source files: $($files.Count); subjects: $($subjects.Count); documents: $($items.Count - $subjects.Count)"
