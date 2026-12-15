# Run in PowerShell 7 on Windows x64. All generated QA homes are isolated from the normal one.
[CmdletBinding()]
param(
    [string]$ToolsPath=(Join-Path $env:LOCALAPPDATA 'QiyuTools'),
    [string]$OutputPath=(Join-Path $PSScriptRoot ('Outputs\win64-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))),
    [switch]$SkipTrials,
    [switch]$SkipRenderingTests
)
$ErrorActionPreference='Stop'
$env:DOTNET_ROOT=Join-Path $ToolsPath 'dotnet'
$env:PATH="$env:DOTNET_ROOT;$env:PATH"
$env:NUGET_PACKAGES=Join-Path $ToolsPath 'nuget'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$engine=Join-Path $ToolsPath 'Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe'
$project=Join-Path $PSScriptRoot 'Desktop'
# Read the release number as text so 0.10 stays distinct from 0.1.
$release=([xml](Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'Version.props'))).Project.PropertyGroup.Version
if($release -notmatch '^0\.[1-9][0-9]*$'){throw 'Expected a release like 0.7 or 0.10 in Version.props'}
function Set-QiyuVersionField([string]$File,[string]$Key,[string]$Value) {
    $path=Join-Path $project $File
    $content=[IO.File]::ReadAllText($path)
    $pattern='(?m)^'+[regex]::Escape($Key)+'="[^"]*"'
    if([regex]::Matches($content,$pattern).Count -ne 1){throw "Missing or duplicate $Key in $File"}
    $updated=[regex]::Replace($content,$pattern,($Key+'="'+$Value+'"'))
    if($content -cne $updated){[IO.File]::WriteAllText($path,$updated)}
}
Set-QiyuVersionField 'project.godot' 'config/version' $release
Set-QiyuVersionField 'export_presets.cfg' 'application/file_version' "$release.0.0"
Set-QiyuVersionField 'export_presets.cfg' 'application/product_version' "$release.0.0"
if(-not (Test-Path -LiteralPath $engine)){throw "Missing $engine"}
$folder=(New-Item -ItemType Directory -Force -Path $OutputPath).FullName
$dest=Join-Path $folder 'Qiyu.exe'
if(Test-Path -LiteralPath $dest){throw "Choose a new output folder. File exists at $dest"}
$log=(New-Item -ItemType Directory -Force -Path ($folder+'-checks')).FullName
function Invoke-QiyuBuildTask([string]$Program,[string]$Arguments,[string]$Title,[string]$Working) {
    $out=Join-Path $log "$Title.log"
    $err=Join-Path $log "$Title.err"
    $p=Start-Process -FilePath $Program -ArgumentList $Arguments -WindowStyle Hidden -PassThru -WorkingDirectory $Working -RedirectStandardOutput $out -RedirectStandardError $err
    if(-not $p.WaitForExit(600000)){throw "Timed out at $Title. Check $log"}
    if($p.ExitCode -ne 0 -or (Select-String -Path $err,$out -Pattern '^ERROR:|SCRIPT ERROR:')){throw "$Title failed. Check $log"}
}
Push-Location -LiteralPath $PSScriptRoot
try {
    if(-not $SkipTrials){
        $batch=Join-Path $log 'Trials'
        New-Item -ItemType Directory -Path $batch -Force|Out-Null
        foreach($mode in 'base','pair','life','wild','home','field'){
            $argv=@('run','--project','Trials','-c','Release','--')
            if($mode -ne 'base'){$argv+="--$mode"}
            $argv+=$batch
            & dotnet @argv *> (Join-Path $log "trial-$mode.log")
            if($LASTEXITCODE){throw "$mode trials failed. Check $log"}
        }
        foreach($csv in Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Trials') -Filter '*.csv') {
            $new=Join-Path $batch $csv.Name
            if((Get-FileHash -LiteralPath $csv.FullName).Hash -ne (Get-FileHash -LiteralPath $new).Hash){
                throw "Trial results changed. Compare $new with $($csv.FullName)"
            }
        }
    }
    & dotnet build (Join-Path $project 'Qiyu.csproj') -c Debug -v:q
    if($LASTEXITCODE){throw 'C# compilation failed'}
    # The full editor imports glTF and its derived textures before export.
    Invoke-QiyuBuildTask $engine "--editor --path ""$project"" --quit-after 160 --audio-driver Dummy" 'import' $project
    Invoke-QiyuBuildTask $engine "--path ""$project"" --audio-driver Dummy --export-release Windows ""$dest""" 'export' $project
    if((Get-Item -LiteralPath $dest).VersionInfo.ProductVersion -ne "$release.0.0"){throw "Export version mismatch for v$release"}
    foreach($file in 'Notices','NOTICE.md','操作说明.md','CHANGELOG.md','栖羽.ico'){
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $folder -Recurse -Force
    }
    if(-not $SkipRenderingTests){
        $qa=Join-Path $log 'desktop'
        New-Item -ItemType Directory -Force -Path $qa |Out-Null
        foreach($stage in 'result','reloaded'){
            Invoke-QiyuBuildTask $dest "--resolution 1280x800 --audio-driver Dummy --log-file ""$log\app-$stage.log"" --quit-after 1450 -- --qa=""$qa""" $stage $folder
            $report=Join-Path $qa "$stage.log"
            if(!(Test-Path -LiteralPath $report) -or (Select-String -LiteralPath $report -SimpleMatch 'FAIL') -or (Select-String -LiteralPath "$log\app-$stage.log" -Pattern '^ERROR:|SCRIPT ERROR:')){throw "Check $report"}
        }
    }
    Write-Output $dest
} finally {Pop-Location}

