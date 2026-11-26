# Publishes the application to its public repository.
#
# The public repository is exactly the content of this folder (app/) of the full repository,
# with the history of the commits that changed it. Anything kept outside this folder stays
# private: it is not part of what is pushed.
#
#   tools\publish.ps1 -DryRun                 show what would be published
#   tools\publish.ps1                         publish the current state
#   tools\publish.ps1 -Tag v1.0.0             publish and tag a release (starts the release build)
#
# The public repository address is read from the git setting "publish.url" of this clone
# (git config publish.url https://github.com/<account>/<repo>.git) or passed with -Url.
# It is deliberately not a git remote, so an ordinary "git push" can never send the whole
# repository there.

param(
    [string]$Url,
    [string]$Tag,
    [switch]$DryRun
)

# git reports progress on its error stream; that must not be treated as a failure. Every step
# below checks its own result instead.
$ErrorActionPreference = "Continue"
$root = (git rev-parse --show-toplevel).Trim()
$prefix = "app"
Set-Location $root

function Stop-Publish([string]$why) {
    Write-Host "Not published: $why" -ForegroundColor Red
    exit 1
}

# Only committed work is published, so uncommitted changes in this folder would be left behind.
if (git status --porcelain -- $prefix) { Stop-Publish "there are uncommitted changes under $prefix/." }

if (-not $Url) { $Url = git config publish.url }
if (-not $Url -and -not $DryRun) { Stop-Publish "no public repository address. Set it with: git config publish.url <address>" }

if ($Tag) {
    [xml]$project = Get-Content (Join-Path $root "$prefix/src/Wbh.App/Wbh.App.csproj")
    $version = ($project.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
    if ($Tag -ne "v$version") { Stop-Publish "tag $Tag does not match the project version $version." }
    if (-not (Select-String -Path (Join-Path $root "$prefix/CHANGELOG.md") -Pattern "^## \[$([regex]::Escape($version))\]" -Quiet)) {
        Stop-Publish "CHANGELOG.md has no entry for $version."
    }
}

# The public history: only commits that touched this folder, with paths starting at it.
$split = "$(git subtree split -q --prefix=$prefix 2>$null | Select-Object -Last 1)".Trim()
if ($split -notmatch "^[0-9a-f]{40}$") { Stop-Publish "could not build the public history." }

# Private material must never be in what is published. Two things are checked: the name of
# the private planning folder, and the address of the private server this clone pushes to.
$privateFolder = "open" + "spec"
$privateHosts = @(git remote | ForEach-Object { git remote get-url $_ } | ForEach-Object {
        if ($_ -match "@([^:/]+)") { $Matches[1] } elseif ($_ -match "://([^:/]+)") { $Matches[1] }
    } | Where-Object { $_ -and $_ -notmatch "github\.com$" } | Select-Object -Unique)

$paths = git ls-tree -r --name-only $split
$badPaths = @($paths | Where-Object { $_ -match $privateFolder })
if ($badPaths) { Stop-Publish "private folder in the published tree: $($badPaths -join ', ')" }

foreach ($needle in @($privateFolder) + $privateHosts) {
    $hits = @(git grep -l -i -F -e $needle $split)
    if ($hits) { Stop-Publish "'$needle' is mentioned in: $(($hits | ForEach-Object { $_ -replace '^[0-9a-f]+:', '' }) -join ', ')" }

    $messages = @(git log --format="%h %s%n%b" $split | Select-String -SimpleMatch $needle)
    if ($messages) { Stop-Publish "'$needle' is mentioned in a commit message: $($messages[0].Line)" }
}

$count = (git rev-list --count $split).Trim()
Write-Host "Public history: $count commit(s), head $($split.Substring(0, 7)), $(@($paths).Count) files."
git log --format="  %h %an <%ae>  %s" -5 $split

if ($DryRun) {
    Write-Host "Dry run: nothing was pushed."
    exit 0
}

git push $Url "${split}:refs/heads/main"
if ($LASTEXITCODE -ne 0) { Stop-Publish "the push failed." }

if ($Tag) {
    git push $Url "${split}:refs/tags/$Tag"
    if ($LASTEXITCODE -ne 0) { Stop-Publish "the branch was pushed but the tag was not." }
    Write-Host "Published and tagged $Tag. The release build starts on the public repository."
}
else {
    Write-Host "Published."
}
