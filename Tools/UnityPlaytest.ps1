[CmdletBinding()]
param(
    [string]$EditorPath = $env:UNITY_EDITOR_PATH,
    [switch]$CheckOnly,
    [switch]$TestsOnly,
    [switch]$Reveal
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$assemblies = @{ EditMode = 'DreamDream.Domino.Tests'; PlayMode = 'DreamDream.PlayMode.Tests' }
$requiredCases = @{
    EditMode = @{
        'Script.Map.Domino.Tests.DominoChainSolverTests' = @(
            '重量条件_刚好1点5倍时可推_超过则不可推', '金色骨牌作为被推方时无视重量规则',
            '触碰条件_超出牌高够不着', '触碰条件_侧向偏太多不算命中',
            '断链插牌后立刻判定为连通', '删除中继牌后不再误判连通', '长链条能一路可达'
        )
        'Script.Map.Domino.Tests.DominoRoutePlannerTests' = @(
            '常规长度的路线可行', '路线越长解出的g越小牌越多', '路线太短时判定为不可行',
            '末牌重量必须能推倒最终牌', '每一步的重量增长都不超过上限', '相邻间距始终小于前一张牌高',
            '首槽位落在起点末槽位不超过终点', '无效路线返回不可行而不是崩溃'
        )
        'Script.Map.Domino.Tests.DominoSpecTests' = @(
            '档位表上的高度宽度厚度被精确复刻', '尺寸随重量单调递增', '玩家数缩放按策划案夹在1到3之间',
            '平衡值上限与回复速率符合公式', '紫色回响可以越级推动更重的牌'
        )
    }
    PlayMode = @{
        'Tests.PlayMode.LevelSmokeTests' = @(
            '蟑螂海关卡能从开局跑到结算', '多米诺关卡能铺牌并在链条连通后判定天使胜利', '多米诺关卡时间耗尽时判定恶魔胜利'
        )
        'Tests.PlayMode.OnlineRoomTests' = @(
            'OriginalTilesResolveClaimsAndTimeLimit', 'OriginalMapsSpawnEveryTeamOrder',
            'SceneRoomRounds(2)', 'SceneRoomRounds(3)', 'SceneRoomRounds(4)',
            'DisconnectAndRejoinSparseRoom', 'ImmediateRematchPreservesSceneResult', 'EditorPracticeRoundTripsThroughLobby',
            'LocalWindowsJoinAndChooseIndependently', 'SeatSelectionsSurviveRematch'
        )
        'Tests.PlayMode.OnlineSmokeTests' = @(
            'MenuBindingPreservesAuthoredLayout', 'EditableLobbyButtonsRoundTrip',
            'OriginalMenusPreserveChoicesAndReplay', 'SoloSidesUseOriginalPlayersAndAI',
            'PersonalMenuCommitsAndClosesWithRoom', 'PlayerAssemblyAndDreamerPatterns', 'DreamerTelegraphsReachGuests',
            'PatternLayerAnchorsAndDefaults', 'WarningBurstsUseBattleClock', 'TimelinePlaybackAndSeeking',
            'TimelineLoopAndPendingWarnings', 'TimelinePrecisionAndMovingOrigin',
            'WarningRangeGeometryAndAnchors', 'WarningRangeDamageAndViews', 'WarningRangeTimelineAndNetwork',
            'CameraTilesBounds', 'CameraRoomBounds', 'CameraDominoBounds', 'CameraSummitBounds',
            'CameraFollowsLocalPlayer', 'CameraLocalHitAndAim',
            'BoundarySourcesAndTransforms', 'BoundaryLiveRefresh',
            'MenuHostThreeOriginalMapsAndReturn', 'FourSeatsGuestUsesOriginalViewsAndWaitsForHost',
            'EditorPracticeUsesOriginalPlayersAndTiles', 'DisconnectWhileLoadingRestoresClockAndRoom'
        )
    }
}

function Find-ProjectEditor {
    $versionText = [IO.File]::ReadAllText((Join-Path $root 'ProjectSettings\ProjectVersion.txt'))
    if ($versionText -notmatch '(?m)^m_EditorVersionWithRevision:\s*(\S+)\s+\(([0-9a-f]+)\)') {
        throw '无法从 ProjectVersion.txt 识别原工程的 Unity 版本和修订号。'
    }
    $version = $Matches[1]
    $revision = $Matches[2]
    Write-Host "项目版本：Unity $version ($revision)"
    if ($EditorPath) {
        $paths = @($EditorPath)
    } else {
        $relative = "Unity\Hub\Editor\$version\Editor\Unity.exe"
        $paths = @((Join-Path $env:ProgramFiles $relative), (Join-Path ([IO.Path]::GetPathRoot($root)) "Program Files\$relative"))
    }
    foreach ($path in ($paths | Select-Object -Unique)) {
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { continue }
        $exe = (Get-Item -LiteralPath $path).FullName
        $data = Join-Path (Split-Path -Parent $exe) 'Data'
        if ([IO.Path]::GetFileName($exe) -ne 'Unity.exe' -or ![IO.File]::Exists("$data\Managed\UnityEditor.dll")) {
            throw "请选择 Unity 编辑器的 Unity.exe，而非 Hub 或游戏程序：$exe"
        }
        $actual = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion
        if ($actual -notin @($version, "${version}_$revision", "$version ($revision)")) {
            throw "指定的编辑器版本为 $actual，与工程要求的 $version ($revision) 不符。未启动或升级工程。"
        }
        if (!$TestsOnly -and ![IO.File]::Exists("$data\PlaybackEngines\WindowsStandaloneSupport\Variations\win64_player_nondevelopment_mono\UnityPlayer.dll")) {
            throw '缺少 Windows x64 Mono 构建组件，请在对应 Unity 版本中补齐。'
        }
        return $exe
    }
    throw "没有找到 Unity $version。请先准备可正常启动的对应版本，再把它的 Unity.exe 拖到项目根目录的 BuildOnline3D.cmd 上。"
}

function Assert-TestReport([string]$mode, [xml]$report) {
    $run = $report.SelectSingleNode('/test-run')
    if (!$requiredCases.ContainsKey($mode) -or $null -eq $run) { throw "$mode 测试报告格式错误。" }
    $cases = $run.SelectNodes('.//test-case')
    if (!$cases.Count) { throw "$mode 未执行任何测试。" }
    $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($case in $cases) {
        $name = $case.GetAttribute('fullname')
        if ($case.GetAttribute('result') -cne 'Passed') { throw "$mode 失败或跳过：$name" }
        if (!$name -or !$seen.Add($name)) { throw "$mode 用例标识缺失或重复：$name" }
    }
    if ($run.GetAttribute('result') -cne 'Passed' -or [int]$run.GetAttribute('total') -ne $seen.Count -or
        [int]$run.GetAttribute('passed') -ne $seen.Count) { throw "$mode 未全部通过，或报告统计不一致。" }
    foreach ($group in $requiredCases[$mode].GetEnumerator()) {
        foreach ($method in $group.Value) {
            $expected = "$($group.Key).$method"
            if (!$seen.Contains($expected)) { throw "$mode 漏跑：$expected" }
        }
    }
    return $seen.Count
}

function Invoke-UnityStep([string]$step, [string[]]$options) {
    $log = Join-Path $logDir "$step.log"
    Write-Host "[$step] 日志：$log"
    $parts = @('-batchmode', '-projectPath', $root, '-logFile', $log) + $options
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = $editor
    $info.WorkingDirectory = $root
    $info.UseShellExecute = $false
    $info.Arguments = ($parts | ForEach-Object { '"' + $_ + '"' }) -join ' '
    $process = [Diagnostics.Process]::Start($info)
    try {
        $process.WaitForExit()
        $code = $process.ExitCode
    } finally { $process.Dispose() }
    if ($code -eq 198) { throw "Unity 未通过版本授权检查。请先确认该版本能正常打开工程。日志：$log" }
    if ($code -ne 0) { throw "$step 未通过，Unity 退出码 $code。日志：$log" }
}

function Assert-PlayerPackage([string]$directory) {
    foreach ($item in @('DreamOnline3D.exe', 'DreamOnline3D_Data\globalgamemanagers', 'UnityPlayer.dll', 'PlayTwo.cmd')) {
        $path = Join-Path $directory $item
        if (![IO.File]::Exists($path) -or (Get-Item -LiteralPath $path).Length -eq 0) { throw "本次构建不完整：$path" }
    }
}

if ($MyInvocation.InvocationName -eq '.') { return }
try {
    $editor = Find-ProjectEditor
    Write-Host "编辑器：$editor"
    $lockFile = Join-Path $root 'Temp\UnityLockfile'
    if ([IO.File]::Exists($lockFile)) {
        try { [IO.File]::Open($lockFile, 'Open', 'Read', 'None').Dispose() }
        catch [IO.IOException] { throw '原工程正在使用中，请关闭该工程的 Unity 窗口后再运行。' }
    }
    if ($CheckOnly) { Write-Host '本机文件检查通过，未启动编辑器或验证授权。'; exit 0 }

    $id = [DateTime]::Now.ToString('yyyyMMdd-HHmmss-fff', [Globalization.CultureInfo]::InvariantCulture)
    $logDir = Join-Path $root "Logs\DreamOnline3D\$id"
    $output = Join-Path $root "Builds\DreamOnline3D\$id"
    if ((Test-Path -LiteralPath $logDir) -or (Test-Path -LiteralPath $output)) { throw '本次输出目录已存在，未覆盖任何文件。' }
    [void][IO.Directory]::CreateDirectory($logDir)
    foreach ($mode in @('EditMode', 'PlayMode')) {
        $resultPath = Join-Path $logDir "$mode.xml"
        Invoke-UnityStep $mode @('-runTests', '-testPlatform', $mode, '-assemblyNames', $assemblies[$mode], '-testResults', $resultPath)
        if (![IO.File]::Exists($resultPath)) { throw "$mode 没有生成本次报告：$resultPath" }
        $xml = [Xml.XmlDocument]::new()
        $xml.XmlResolver = $null
        $xml.Load($resultPath)
        $count = Assert-TestReport $mode $xml
        Write-Host "[$mode] $count 项测试全部通过。"
    }
    if ($TestsOnly) { exit 0 }
    Invoke-UnityStep 'Build' @('-buildTarget', 'Win64', '-executeMethod', 'DreamNet.EditorTools.DreamOnlinePlaytest.Build', '-dreamBuildId', $id, '-quit')
    Assert-PlayerPackage $output
    $launcher = Join-Path $output 'PlayTwo.cmd'
    Write-Host "已完成构建。双击启动两个原游戏窗口：$launcher"
    if ($Reveal) { [void][Diagnostics.Process]::Start("$env:SystemRoot\explorer.exe", ('/select,"' + $launcher + '"')) }
} catch {
    [Console]::Error.WriteLine("[DreamNet] $($_.Exception.Message)")
    exit 1
}
