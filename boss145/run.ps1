param(
    [ValidateSet('king','eye','brain','worm','bee','skel','wall','queen','destroyer','twins','prime','duke','plant','golem','cultist','moon','solar','vortex','nebula','stardust','empress')][string]$Boss='king',
    [ValidateRange(90,600)][int]$Delay=100,
    [ValidateRange(1,5)][int]$Rows=5,
    [ValidateRange(12,40)][int]$Gap=19,
    [ValidateSet("staff","bow","blade","spikes","fox","scythe","mixed","imp","star","bees","beegun","duo","whip","switch","bat","triple","mage","hybrid","adamantite","drip","typhoon","hallowed","trident","rainbow","spectre","lunar","arc","crit")][string]$Opening="staff",
    [switch]$PreSpike,
    [switch]$Hold,
    [switch]$Surface,
    [switch]$Sword,
    [switch]$Underground,
    [switch]$Sandstorm,
    [switch]$SandBridge,
    [switch]$Dodge,
    [ValidateRange(90,180)][int]$HalfWidth=180,
    [switch]$Coil,
    [switch]$Circuit,
    [ValidateRange(0,7)][int]$Burst=0,
    [switch]$Loadouts,
    [switch]$Budget,
    [ValidateRange(0,500)][int]$Arrows=380,
    [switch]$Saddle,
    [switch]$Shield,
    [switch]$Mid,
    [switch]$Replay,
    [switch]$Flawless,
    [switch]$Cycle,
    [switch]$Sprint,
    [switch]$Boots,
    [switch]$Human,
    [switch]$Assist,
    [switch]$Once,
    [switch]$Close,
    [switch]$Fast,
    [switch]$BuildOnly,
    [switch]$Worthy,
    [ValidateSet('cross','stairs','double','tall','drop','column','build')][string]$KingTrap
)
$ErrorActionPreference='Stop'
if($KingTrap -and ($Boss -ne 'king' -or $PreSpike -or $Opening -ne 'staff')){
    throw 'Use -KingTrap cross, stairs or build with king and its own kit.'
}
if($KingTrap -eq 'build' -and ($Fast -or $Once -or $Flawless)){throw 'Use real time for manual construction.'}
if($Worthy -and (!$KingTrap -or $KingTrap -eq 'build')){throw 'Use -Worthy with a King Slime trap trial.'}
if($Replay){throw 'This standalone build omits recording software.'}
if(!$env:TML_HOME){throw 'Set TML_HOME to the directory that contains tModLoader.dll.'}
$tml=[IO.Path]::GetFullPath($env:TML_HOME)
if(!(Test-Path -LiteralPath "$tml\tModLoader.dll" -PathType Leaf)){throw 'Cannot locate tModLoader.dll in TML_HOME.'}
$out=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\.local'))
$dotnet=(Get-Command dotnet.exe -CommandType Application -ErrorAction Stop|Select-Object -First 1).Source
$root="$out\boss145"
$template="$out\template"
if(!$BuildOnly -and !$Close){
    foreach($file in 'Players\Scout.plr','Worlds\测试.wld'){
        if(!(Test-Path -LiteralPath "$template\$file" -PathType Leaf)){throw "Missing private copy of $file in .local\template"}
    }
}
$games=@()
if(!$BuildOnly){$games=@(Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'"|Where-Object {$_.CommandLine -like '*tModLoader.dll*'})}

$session=$null
foreach($process in $games){
    if($process.CommandLine -match ('-tmlsavedirectory "?' + [regex]::Escape("$root\") + '(\d{8}-\d{6}-(?:king|brain|eye|worm|bee|skel|wall|queen|destroyer|twins|prime|duke|plant|golem|cultist|moon|solar|vortex|nebula|stardust|empress)-\d+)(?:"| |$)')){
        $candidate=Join-Path $root $Matches[1]
        if(Test-Path "$candidate\stay.flag"){$session=$candidate;break}
    }
}
function Send-LabRequest([string]$Message) {
    $tmp="$session\request-$PID.tmp"
    [IO.File]::WriteAllText($tmp,$Message)
    [IO.File]::Move($tmp,"$session\next.txt")
}
if($Close){
    if($session){ Send-LabRequest 'close'; "Closing lab after current fight" }
    else { "No active lab" }
    return
}
if($games.Count -and !$session){throw 'A different tModLoader is already running.'}
if($session){
    if(($Boss -eq 'empress') -ne ($session -match '-empress-')){throw 'Use -Close first to switch between manual and bot play.'}
    if($Boss -eq 'wall' -or $session -match '-wall-'){throw 'Use -Close first. Wall of Flesh takes its own fresh world.'}

    if($Once -or $BuildOnly -or ((Test-Path "$session\fast.flag") -ne [bool]$Fast)){throw 'Use -Close first to change lab mode.'}
    if(Test-Path "$session\next.txt"){throw 'One trial is already queued.'}
    foreach($source in Get-ChildItem "$PSScriptRoot\*.cs"){
        if((Get-FileHash $source.FullName).Hash -ne (Get-FileHash "$session\ModSources\BossLab\$($source.Name)").Hash){
            throw 'Code changed. Use -Close, then start a new lab.'
        }
    }
}
if($Budget -and ($Boss -ne 'worm' -or $Sandstorm -or $Loadouts -or $Saddle -or $PSBoundParameters.ContainsKey('Opening'))){
    throw 'Use -Budget on worm with its own single kit.'
}
if(!$Budget -and $PSBoundParameters.ContainsKey('Arrows')){throw '-Arrows requires -Budget.'}
$pillar=$Boss -in 'solar','vortex','nebula','stardust'
$dayRun=$Boss -eq 'empress' -and $Sprint
$hunt=$dayRun -or $pillar -or $Boss -in 'twins','prime','duke','plant','golem','cultist','moon'
if($Gap -gt 19 -and $Boss -ne 'duke'){throw 'Only Duke Fishron uses gaps above 19 tiles.'}
$hard=$hunt -or $Boss -in 'queen','destroyer'
if($Boss -eq 'empress' -and ($Fast -or ($PSBoundParameters.ContainsKey('Opening') -and (!$Sprint -or $Opening -notin 'typhoon','lunar')) -or ($Sprint -and $Assist))){throw 'Daylight uses real time. Choose -Sprint for the bot (typhoon or lunar), or -Assist for the cart.'}
if($Assist -and $Boss -ne 'empress'){throw '-Assist is for the daylight challenge.'}
if($Opening -eq 'drip' -and ($Boss -ne 'duke' -or $Flawless)){throw 'Use drip with duke, without -Flawless. It relies on contact damage.'}
if($Opening -eq 'typhoon' -and !$pillar -and !$dayRun -and $Boss -notin 'cultist','moon'){throw 'Use typhoon after Golem. For Prime or Plantera choose hallowed.'}
if($Opening -in 'hallowed','trident' -and $Boss -notin 'prime','plant'){throw 'Use hallowed or trident for prime or plant.'}
if($Opening -eq 'rainbow' -and $Boss -ne 'plant'){throw 'Use rainbow for Plantera.'}
if($Opening -eq 'spectre' -and !$pillar -and $Boss -notin 'golem','cultist','moon'){throw 'Spectre equipment requires Plantera.'}
if($Opening -eq 'lunar' -and !$dayRun -and $Boss -ne 'moon'){throw 'Use lunar after the pillars.'}
if($Opening -in 'arc','crit' -and $Boss -notin 'cultist','moon','solar','nebula','vortex','stardust'){throw 'Arc Surge is a post-Golem option.'}
if($Opening -eq 'adamantite' -and $Boss -ne 'twins'){throw 'Use adamantite with twins.'}
if($Opening -eq 'hybrid' -and !$hunt){throw 'Use hybrid with twins, prime, duke or plant.'}
if($Opening -eq 'triple' -and !$hunt -and $Boss -ne 'queen'){throw 'Use triple with queen.'}
if($Burst -and $Circuit){throw 'Choose either -Circuit or -Burst.'}
if($Circuit -or $Burst){$Coil=$true}
if($Coil -and ($Boss -ne 'destroyer' -or ($PSBoundParameters.ContainsKey('Opening') -and $Opening -ne 'mage'))){throw 'Use -Circuit, -Coil or -Burst with destroyer mage.'}
if($Boss -eq 'moon' -and !$Cycle -and !$PSBoundParameters.ContainsKey('Sprint') -and
    (!$PSBoundParameters.ContainsKey('Opening') -or $Opening -eq 'lunar')){$Sprint=$true}
if($Sprint -and !$dayRun -and !$PSBoundParameters.ContainsKey('Boots')){$Boots=$true}
if($Cycle -and $Sprint){throw 'Choose either -Cycle or -Sprint.'}
if($Boots -and (!$Sprint -or $dayRun)){throw 'Use -Boots with moon -Sprint.'}
if($Human -and ($Boss -ne 'moon' -or !$Sprint -or $Fast -or $Once -or $Flawless)){throw 'Use -Human with a real-time moon marathon.'}
if(($Cycle -or ($Sprint -and !$dayRun)) -and ($Boss -ne 'moon' -or ($PSBoundParameters.ContainsKey('Opening') -and $Opening -ne 'lunar'))){throw 'Use -Cycle or -Sprint with moon lunar, or empress -Sprint.'}
if($hard){
    if($Boss -eq 'plant' -and !$PSBoundParameters.ContainsKey('Opening') -and !$PSBoundParameters.ContainsKey('Loadouts')){$Loadouts=$true}
    if(!$PSBoundParameters.ContainsKey('Opening')){$Opening=if($dayRun){'lunar'}elseif($pillar -or $Boss -eq 'cultist'){'arc'}elseif($Boss -in 'twins','duke','prime'){'hybrid'}elseif($Boss -eq 'moon'){'lunar'}elseif($Boss -in 'golem','cultist'){'spectre'}elseif($hunt){'hallowed'}elseif($Boss -eq 'queen'){'bat'}else{'mage'}}
    if($Opening -notin 'whip','switch','bat','triple','mage','hybrid','adamantite','drip','typhoon','hallowed','trident','rainbow','spectre','lunar','arc','crit' -or $PreSpike){throw 'Choose a Hardmode kit without -PreSpike.'}
    if(!$PSBoundParameters.ContainsKey('Rows')){$Rows=if($Boss -in 'twins','duke'){5}elseif($hunt){4}elseif($Boss -eq 'queen'){1}else{3}}
    if(!$PSBoundParameters.ContainsKey('Gap')){$Gap=if($Boss -eq 'duke'){34}elseif($Boss -eq 'queen'){19}else{16}}
}elseif($Opening -in 'whip','switch','bat','mage'){throw 'This opening requires queen or destroyer.'}
if($Boss -eq "wall"){
    if(!$PSBoundParameters.ContainsKey('Opening')){$Opening='bees'}
    if($Opening -notin 'bees','bow','star'){throw 'Use bees, bow or star for the Wall of Flesh.'}
    $Rows=1
    if(!$PSBoundParameters.ContainsKey('Gap')){$Gap=18}
}
if($Boss -eq "skel"){
    if(!$PSBoundParameters.ContainsKey('Opening')){$Opening='bow'}
    if($Opening -notin 'bow','imp','staff','star','bees','beegun','duo' -or $PreSpike){throw 'Use bow, imp, staff, star, bees, beegun or duo for skel.'}
    if(!$PSBoundParameters.ContainsKey('Rows')){$Rows=3}
    if(!$PSBoundParameters.ContainsKey('Gap')){$Gap=17}
}
if($Opening -in 'imp','star','bees','beegun','duo' -and $Boss -notin 'skel','wall'){throw 'This opening requires skel or wall.'}
if($Boss -eq "bee"){
    if($Opening -ne 'staff' -or $PreSpike){throw 'Use the staff kit for bee.'}
    if(!$PSBoundParameters.ContainsKey('Rows')){$Rows=2}
    if(!$PSBoundParameters.ContainsKey('Gap')){$Gap=14}
}
if($Boss -eq "worm"){
    if(!$PSBoundParameters.ContainsKey('Opening')){$Opening='mixed'}
    if($Opening -notin 'bow','scythe','fox','staff','mixed' -or $PreSpike){throw 'Use mixed, bow, scythe, fox or staff for worm.'}
    if(!$PSBoundParameters.ContainsKey('Rows')){$Rows=2}
    if(!$PSBoundParameters.ContainsKey('Gap')){$Gap=15}
}elseif($Opening -in 'scythe','mixed' -or ($Underground -and $Boss -ne 'bee')){throw 'Use worm for scythe, mixed or a choice of depth.'}
if($SandBridge -and $Boss -ne 'wall'){throw 'Use wall for -SandBridge.'}
if($Dodge -and $Boss -notin 'wall','queen'){throw 'Use wall or queen for -Dodge.'}
if($HalfWidth -ne 180 -and ($Boss -ne 'queen' -or !$Dodge)){throw 'Use -HalfWidth with queen -Dodge.'}
if($Sandstorm -and ($Boss -ne 'worm' -or $Opening -ne 'mixed')){throw 'Use worm with mixed for -Sandstorm.'}
if($Loadouts -and !($Boss -eq 'worm' -and $Opening -eq 'mixed') -and !($Boss -eq 'skel' -and $Opening -eq 'duo') -and $Opening -ne 'hallowed'){throw 'Use worm mixed, skel duo or hallowed for -Loadouts.'}
if($Mid -and $Boss -ne 'skel'){throw 'Use skel for -Mid.'}
if($Shield -and $Boss -notin 'bee','skel'){throw 'Use bee or skel for -Shield.'}
if($Saddle -and $Boss -notin 'worm','skel'){throw 'Use worm or skel for -Saddle.'}
if($Sword){$Surface=$true}
if($Hold -and $Surface){throw 'The stationary drill ends before phase two.'}
if($Hold -or $Surface){
    if($Boss -ne 'brain'){throw 'Use brain for -Hold or -Surface.'}
    $Opening='fox'
}
$dir="$out\boss145\$(Get-Date -Format 'yyyyMMdd-HHmmss')-$Boss-$Delay"
$dest="$dir\ModSources\BossLab"
New-Item -ItemType Directory $dest|Out-Null
[IO.File]::WriteAllText("$dir\boss-test.txt","$Boss $Delay $Rows $Gap")
if($KingTrap -eq 'build'){
    [IO.File]::WriteAllText("$dir\king-trap.txt","build")
}elseif($KingTrap){
    $layout=Get-Content -LiteralPath "$PSScriptRoot\king-$KingTrap.txt"
    if($layout.Count -lt 2 -or $layout.Count -gt 41 -or $layout[0] -notin 'bow','mace','sword'){throw 'Invalid King Slime kit or height.'}
    $cols=$layout[1].Length
    foreach($line in $layout[1..($layout.Count-1)]){
        if($cols -lt 2 -or $cols -gt 61 -or $line.Length -ne $cols -or $line -cmatch '[^D.#=_/\\<>PL]'){throw "Invalid row: $line"}
    }
    $marks=([regex]::Matches(($layout -join ''),'P')).Count
    if($marks -ne [int]($KingTrap -in 'drop','column')){throw 'Use one P for the starting platform in drop and column only.'}
    [IO.File]::WriteAllLines("$dir\layout.txt",[string[]]$layout)
    if($Worthy){[IO.File]::WriteAllText("$dir\worthy.flag","")}
    [IO.File]::WriteAllText("$dir\king-trap.txt",$KingTrap.ToLowerInvariant())
}
if($hard -or $Boss -in "brain","worm","skel","wall"){[IO.File]::WriteAllText("$dir\opening.txt",$Opening)}
if($Coil){[IO.File]::WriteAllText("$dir\coil.txt",$(if($Circuit){'8'}else{"$Burst"}))}
if($Budget){[IO.File]::WriteAllText("$dir\arrows.txt","$Arrows")}
if($Mid){New-Item "$dir\mid.flag" -ItemType File|Out-Null}
if($Shield){New-Item "$dir\shield.flag" -ItemType File|Out-Null}
if($Saddle){New-Item "$dir\saddle.flag" -ItemType File|Out-Null}
if($Loadouts){New-Item "$dir\loadouts.flag" -ItemType File|Out-Null}
if($Flawless){New-Item "$dir\flawless.flag" -ItemType File|Out-Null}
if($Cycle){New-Item "$dir\cycle.flag" -ItemType File|Out-Null}
if($Sprint){New-Item "$dir\sprint.flag" -ItemType File|Out-Null}
if($Boots){New-Item "$dir\boots.flag" -ItemType File|Out-Null}
if($Human){New-Item "$dir\human.flag" -ItemType File|Out-Null}
if($Dodge){New-Item "$dir\dodge.flag" -ItemType File|Out-Null}
if($Assist){New-Item "$dir\assist.flag" -ItemType File|Out-Null}
if($HalfWidth -ne 180){[IO.File]::WriteAllText("$dir\width.txt","$HalfWidth")}
if($SandBridge){New-Item "$dir\sand-bridge.flag" -ItemType File|Out-Null}
if($Sandstorm){New-Item "$dir\sandstorm.flag" -ItemType File|Out-Null}
if($Underground){New-Item "$dir\underground.flag" -ItemType File|Out-Null}
if($Sword){New-Item "$dir\sword.flag" -ItemType File|Out-Null}
if($Surface){New-Item "$dir\surface.flag" -ItemType File|Out-Null}
if($Hold){New-Item "$dir\hold.flag" -ItemType File|Out-Null}
if($PreSpike){New-Item "$dir\pre-spike.flag" -ItemType File|Out-Null}
"Trial $dir"
if($session){

    Copy-Item "$PSScriptRoot\*.cs" $dest
    Send-LabRequest (Split-Path $dir -Leaf)
    "Reusing game $($process.ProcessId)"
    return
}
New-Item -ItemType Directory "$dir\Mods","$dir\Players","$dir\Worlds"|Out-Null
if(!$Once -and !$BuildOnly){New-Item "$dir\stay.flag" -ItemType File|Out-Null}
Copy-Item "$PSScriptRoot\*.cs","$PSScriptRoot\icon.png","$PSScriptRoot\icon_small.png" $dest
Set-Content "$dest\build.txt" @("displayName = Boss Lab","author = Local","version = 0.1")
[IO.File]::WriteAllText("$dir\Mods\enabled.json",'["BossLab"]')
if(!$BuildOnly){
    foreach($file in 'Worlds\测试.wld','Worlds\测试.twld','Players\Scout.plr','Players\Scout.tplr'){
        if(Test-Path -LiteralPath "$template\$file"){Copy-Item -LiteralPath "$template\$file" -Destination "$dir\$file"}
    }
}
$cfg=[ordered]@{
    DisplayWidth=1280; DisplayHeight=720; Fullscreen=$false; PlayWhenUnfocused=$true
    VolumeMusic=0; VolumeAmbient=0; VolumeSound=0; MapEnabled=$true; AutoPause=$false
    Zoom=1; UIScale=1.1; Language='zh-Hans'; FrameSkipMode=2; SmartCursorToggle=$true
}

if(($Sprint -and !$Human) -or $Boss -in 'prime','duke','cultist','plant' -or ($Boss -eq 'eye' -and $Flawless) -or ($Circuit -and $Replay)){
    $cfg.DisplayWidth=1920
    $cfg.DisplayHeight=1017
}
[IO.File]::WriteAllText("$dir\config.json",($cfg|ConvertTo-Json -Depth 20))
if($Fast){New-Item "$dir\fast.flag" -ItemType File|Out-Null}
Push-Location $tml
try {
    & $dotnet tModLoader.dll -tmlsavedirectory $dir -build $dest *> "$dir\build.log"
    if($LASTEXITCODE -ne 0){Get-Content "$dir\build.log" -First 12; throw 'Build failed'}
}finally{Pop-Location}
if($BuildOnly){return}

$game=Start-Process -FilePath $dotnet -WorkingDirectory $tml -PassThru -WindowStyle Hidden -ArgumentList @('tModLoader.dll','-tmlsavedirectory',('"{0}"' -f $dir),'-player',('"{0}\Players\Scout.plr"' -f $dir),'-skipselect','Scout:测试') -RedirectStandardOutput "$dir\stdout.log" -RedirectStandardError "$dir\stderr.log"
"Game $($game.Id)"
