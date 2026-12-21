param(
    [string]$UE = "$env:ProgramFiles\Epic Games\UE_5.5",
    [string]$Godot = $env:GODOT_BIN,
    [string]$Python = "python",
    [ValidateSet("Doctor","Export","Verify","Play","Capture","Bench","All")]
    [string]$Mode = "Play",
    [switch]$Enhanced
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$out = "$PSScriptRoot/Local"
$project = "$PSScriptRoot/UE0.uproject"
$editor = "$UE/Engine/Binaries/Win64/UnrealEditor.exe"
$build = "$UE/Engine/Build/BatchFiles/Build.bat"
New-Item -ItemType Directory -Force -Path $out | Out-Null
function Invoke-Checked([string]$File, [string[]]$Arguments) {
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$File exited with $LASTEXITCODE" }
}
function Invoke-Viewer([string[]]$Options) {
    $common = @("`"$project`"", '-game','-windowed','-ResX=1920','-ResY=1080','-ForceRes',
        '-NoVSync','-unattended','-NoSplash','-NoSound',
        '-ExecCmds="r.ScreenPercentage 100,r.DynamicRes.OperationMode 0,t.MaxFPS 0"')
    $result = Start-Process -FilePath $editor -ArgumentList ($common + $Options) -Wait -PassThru
    if ($result.ExitCode -ne 0) { throw "Unreal exit $($result.ExitCode)" }
}
function Show-Environment {
    Get-CimInstance Win32_OperatingSystem | Select-Object Caption,Version,FreePhysicalMemory
    Get-CimInstance Win32_Processor | Select-Object Name
    Get-CimInstance Win32_VideoController | Select-Object Name,DriverVersion
    Get-PSDrive -PSProvider FileSystem | Select-Object Name,Free
    git --version
    if (Get-Command dotnet -ErrorAction SilentlyContinue) { dotnet --list-sdks }
    if (Get-Command $Python -ErrorAction SilentlyContinue) { & $Python --version }
    if ($Godot -and (Test-Path $Godot)) { & $Godot --version } else { Write-Warning "Godot path missing" }
    $vswhere = "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer/vswhere.exe"
    if (Test-Path $vswhere) {
        $vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
        if ($vs) { Get-ChildItem "$vs/VC/Tools/MSVC/*/bin/Hostx64/x64/cl.exe" | Select-Object FullName }
    }
    Get-ChildItem "${env:ProgramFiles(x86)}/Windows Kits/10/Include/*/um/Windows.h" -ErrorAction SilentlyContinue | Select-Object FullName
    foreach ($file in @($editor,$build,"$UE/Engine/Binaries/DotNET/UnrealBuildTool/UnrealBuildTool.dll","$UE/Engine/Build/Build.version")) {
        Write-Host "$file available $(Test-Path $file)"
    }
    if (Test-Path "$UE/Engine/Build/Build.version") { Get-Content "$UE/Engine/Build/Build.version" }
}
function Export-Sequence {
    Invoke-Checked dotnet @("build","$PSScriptRoot/Export/Export.csproj","-c","Release")
    foreach ($name in @("replay","repeat")) {
        Invoke-Checked dotnet @("$PSScriptRoot/Export/bin/Release/net10.0/Export.dll","$out/$name.json")
        Invoke-Checked $Python @("$PSScriptRoot/contract.py","$out/$name.json")
    }
    $hash = (Get-FileHash "$out/replay.json").Hash
    if ($hash -ne (Get-FileHash "$out/repeat.json").Hash) { throw 'Replay mismatch' }
    Write-Host "Replay SHA-256 $hash"
    Invoke-Checked $Python @("-m","unittest","discover","-s",$PSScriptRoot)
    Invoke-Checked $Python @("$PSScriptRoot/prepare.py")
}
function Save-Reference {
    if (!$Godot -or !(Test-Path $Godot)) { throw "Supply -Godot with the 4.6.3 .NET console executable" }
    if ((& $Godot --version) -notlike '4.6.3.stable.mono*') { throw 'Expected 4.6.3 .NET' }
    Invoke-Checked dotnet @("build","game/IronDominion.Game.csproj")
    Invoke-Checked $Godot @("--headless","--path","game","--editor","--import")
    $env:IRON_GRAPHICS_CAPTURE = $out
    $env:IRON_GRAPHICS_SHOWCASE = '1'
    # Windows may resolve RoamingAppData via a known folder independent of APPDATA.
    $copy = "$out/godot-reference"
    if (Test-Path $copy) { Remove-Item -Recurse -Force $copy }
    Copy-Item -Recurse -Force "$root/game" $copy
    $profileName = "IronDominion-UE0-$([guid]::NewGuid())"
    $override = @("[application]", "config/use_custom_user_dir=true", "config/custom_user_dir_name=`"$profileName`"")
    Set-Content "$copy/override.cfg" $override -Encoding utf8NoBOM
    $script = Get-Content -Raw tests/godot/graphics_capture.gd
    $guard = "assert(OS.get_user_data_dir().ends_with('$profileName'))"
    $script = $script.Replace('assert(change_scene_to_file', "$guard`n`tassert(change_scene_to_file")
    $instrument = @'
var stamp := FileAccess.open(output.path_join(label + ".tick"), FileAccess.WRITE)
    stamp.store_string(str(current_scene.call("GetValidationTick")))
    stamp.close()
    var file := output.path_join(label + ".png")
'@
    $script = $script.Replace('var file := output.path_join(label + ".png")',$instrument.Replace("    ","`t"))
    Set-Content -Path "$out/reference.gd" -Value $script -Encoding utf8NoBOM
    Invoke-Checked $Godot @("--path",$copy,"--audio-driver","Dummy","--rendering-method","gl_compatibility",
        "--disable-render-loop","--resolution","1920x1080","--fixed-fps","20","--quit-after","1500",
        "--script","$out/reference.gd","--","--passive-opponent","--graphics","medium","--profile","economy")
}
Push-Location $root
Start-Transcript -Path "$out/run.log" -Append | Out-Null
try {
    git rev-parse HEAD
    Show-Environment
    if ($Mode -eq "Doctor") { return }
    Export-Sequence
    if ($Mode -eq "Export") { return }
    if ($Mode -in @("All","Capture")) {
        Remove-Item "$out/*.png","$out/*.tick","$out/images.json" -ErrorAction SilentlyContinue
        Save-Reference
    }
    Invoke-Checked $build @("UE0Editor","Win64","Development","-Project=$project","-WaitMutex")
    Remove-Item "$out/verify.log" -ErrorAction SilentlyContinue
    Invoke-Viewer @("-NullRHI","-VerifyReplay","-abslog=`"$out/verify.log`"")
    if (!(Select-String -Path "$out/verify.log" -SimpleMatch 'UE0_VERIFIED')) { throw 'Replay probe failed' }
    if ($Mode -in @("All","Capture")) {
        foreach ($pass in @("A","B")) {
            foreach ($view in 1..3) {
                $options = @("-CaptureView=$view")
                if ($pass -eq "B") { $options += "-Enhanced" }
                Invoke-Viewer $options
            }
        }
        Invoke-Checked $Python @("$PSScriptRoot/report.py","images")
    }
    if ($Mode -in @("All","Bench")) {
        foreach ($pass in @("A","B")) {
            foreach ($count in 0,200,400) {
                foreach ($run in 1..3) {
                    Remove-Item "$out/frames.csv" -ErrorAction SilentlyContinue
                    $options = @("-Actors=$count")
                    if ($pass -eq "B") { $options += "-Enhanced" }
                    Invoke-Viewer $options
                    Move-Item "$out/frames.csv" "$out/$pass-$count-$run.csv" -Force
                }
            }
        }
        Invoke-Checked $Python @("$PSScriptRoot/report.py","frames")
    }
    if ($Mode -eq "Play") {
        $options = @()
        if ($Enhanced) { $options += "-Enhanced" }
        Invoke-Viewer $options
    }
} finally {
    Stop-Transcript | Out-Null
    Pop-Location
}
