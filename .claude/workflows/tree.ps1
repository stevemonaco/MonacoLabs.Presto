<#
.SYNOPSIS
Moves uncommitted work between the main working tree and the worktrees implement-plan runs independent items in.
.DESCRIPTION
State travels as commits no branch points at, written through a temporary index, so branches, the index and the stash of the main tree stay as they are.
  sync              in a worktree: take over the main tree's files, uncommitted changes included
  save              in a worktree: print the commit holding what changed since sync
  merge <commit>... in the main tree: apply those changes to the files, leaving conflict markers where they collide
  remove <commit>=<path>... in the main tree: delete worktrees whose files are all in their commit
#>
param([Parameter(Mandatory)][ValidateSet('sync', 'save', 'merge', 'remove')][string]$Command, [Parameter(ValueFromRemainingArguments)][string[]]$Items = @())

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

function Invoke-Git([string]$Root, [string[]]$Arguments, [int[]]$Allowed = @(0)) {
    $output = git -C $Root -c core.safecrlf=false -c core.longpaths=true @Arguments 2>&1
    if ($LASTEXITCODE -notin $Allowed) { throw "git $($Arguments -join ' ') failed in ${Root}:`n$($output -join "`n")" }
    $output | Where-Object { $_ -isnot [Management.Automation.ErrorRecord] }
}

function Use-TemporaryIndex([string]$Root, [scriptblock]$Action) {
    $index = New-TemporaryFile
    $own = Invoke-Git $Root 'rev-parse', '--path-format=absolute', '--git-path', 'index'
    Copy-Item $own $index -Force
    $env:GIT_INDEX_FILE = $index
    try { & $Action }
    finally {
        Remove-Item Env:GIT_INDEX_FILE
        Remove-Item $index -Force
    }
}

function New-Snapshot([string]$Root) {
    Use-TemporaryIndex $Root {
        Invoke-Git $Root 'add', '-A' | Out-Null
        $tree = Invoke-Git $Root 'write-tree'
        Invoke-Git $Root 'commit-tree', $tree, '-p', 'HEAD', '-m', 'implement-plan snapshot'
    }
}

$here = Invoke-Git $PWD 'rev-parse', '--show-toplevel'
$main = (Invoke-Git $here 'worktree', 'list', '--porcelain')[0] -replace '^worktree '
$isMain = [IO.Path]::GetFullPath($here) -eq [IO.Path]::GetFullPath($main)
if ($isMain -eq ($Command -in 'sync', 'save')) { throw "'$Command' does not run in $(if ($isMain) { 'the main tree' } else { 'a worktree' }): $here" }

switch ($Command) {
    'sync' {
        if (Invoke-Git $here 'status', '--porcelain') { throw "$here already has changes." }
        $base = New-Snapshot $main
        Invoke-Git $here 'checkout', '--quiet', '--detach', $base
        "worktree: $here"
        "main: $main"
    }
    'save' {
        "worktree: $here"
        "commit: $(New-Snapshot $here)"
    }
    'merge' {
        foreach ($commit in $Items) {
            $ours = New-Snapshot $main
            $merged = @(Invoke-Git $main @('merge-tree', '--write-tree', '--name-only', '--no-messages', "--merge-base=$commit^", $ours, $commit) @(0, 1))
            Use-TemporaryIndex $main {
                Invoke-Git $main 'add', '-A' | Out-Null
                Invoke-Git $main 'read-tree', '-m', '-u', $ours, $merged[0] | Out-Null
            }
            "merged: $commit"
            $merged | Select-Object -Skip 1 | Where-Object { $_ } | ForEach-Object { "conflict: $_" }
        }
    }
    'remove' {
        $worktrees = [IO.Path]::GetFullPath("$main/.claude/worktrees") + [IO.Path]::DirectorySeparatorChar
        foreach ($item in $Items) {
            $commit, $path = $item -split '=', 2
            $path = [IO.Path]::GetFullPath($path)
            if (-not $path.StartsWith($worktrees, [StringComparison]::OrdinalIgnoreCase)) { throw "$path is not under $worktrees" }
            if ((Invoke-Git $path 'rev-parse', "$(New-Snapshot $path)^{tree}") -ne (Invoke-Git $main 'rev-parse', "$commit^{tree}")) {
                "kept: $path has changes that are not in $commit"
                continue
            }
            try { Invoke-Git $main 'worktree', 'remove', '--force', $path | Out-Null }
            catch {
                "kept: $path could not be deleted, $($_.Exception.Message)"
                continue
            }
            # The branch the worktree was created on, which sync left behind; -d refuses one with commits of its own.
            $branch = "worktree-$(Split-Path $path -Leaf)"
            if (Invoke-Git $main 'branch', '--list', $branch) { Invoke-Git $main @('branch', '--quiet', '-d', $branch) @(0, 1) }
            "removed: $path"
        }
    }
}
