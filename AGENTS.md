# 给安装 TerraWisp 的 AI

当前发布的模块是 BossLab。游戏内模组名保留 `BossLab`，DSH 插件名为 `dsh-terra-boss`，专用配置名为 `terra-boss`。

**安装的是固定场地版。** 只在单人测试副本按预设生成场地和配装。向用户汇报时标明这一点。普通存档自动选址、采集和施工有待开发。遇到这类请求，说明现有范围，不要擅自改用测试场开战或修改玩家的世界。

从本仓库根目录执行命令。按用户目标完成下表中适用的步骤。缺少 DSH 也可以编译，缺少游戏也可以验证模型。安装本身无需开战。

| 用户目标 | 要做的步骤 |
| --- | --- |
| 看历史战报 | 1 |
| 让 DeepSeek 试着指挥 | 1、2、3，步骤 3 会消耗模型额度 |
| 检查本机能否编译 | 4 |
| 让 DeepSeek 真打一场 | 先完成 1 至 4，再按用户的开战指令执行 5 |

保持项目在稳定的本地路径。只操作独立配置和测试副本。不要修改默认聊天配置、打印凭据、复制账号目录，或把本模块装入日常世界。命令按 PowerShell 7 编写。

## 1 · 离线自检

使用 Node.js 22 或 24。离线部分只用内置模块，无需 `npm install`。下列命令分别启动新进程，退出码都应为 0。

```powershell
node --version
node boss145/command.test.js
node replay.js
node replay.js destroyer_circuit
node replay.js destroyer_mage
```

核对 18 个样本。机关局应为 49 帧、0.82 秒、0 受击、剩余 480。法师局应为 3573 帧、59.55 秒、11 受击、剩余 0。两个都是历史记录。命令通过只证明本地逻辑正常。

## 2 · 给 DSH 创建专用配置

找出当前已登录的 DeepSeek Harness（DSH）的 CLI 和数据目录。本机验收时 `dsh-base`、`dsh-headless`、`dsh-tools` 都是 `0.3.0-rc.2`，模型为 `deepseek-v4-pro`。插件依赖由宿主提供。若 `dsh` 不在 PATH，可将下方的 `dsh` 换为 `& $dshCli`，变量指向现有的启动程序或 `dsh.cmd`。用同一套 CLI、同一数据目录完成后续步骤。

仅在当前终端设好 `$env:DSH_HOME`，指向有效的 DSH 数据目录。找不到已登录环境时，报告缺失项并继续能做的离线检查。不要创建空账号目录来冒充登录。

```powershell
$ErrorActionPreference = 'Stop'
if (!$env:DSH_HOME -or !(Test-Path -LiteralPath $env:DSH_HOME -PathType Container)) {
    throw '需要已有的 DSH 数据目录'
}
$repo = (Get-Location).Path
if (!(Test-Path -LiteralPath './boss145/agent.js')) { throw '请进入 BossLab 根目录' }
$folder = Join-Path $env:DSH_HOME 'profiles/terra-boss'
$link = Join-Path $folder 'node_modules/dsh-terra-boss'
if (Test-Path -LiteralPath $folder) {
    if ((Get-Item -LiteralPath $link -Force).LinkTarget -ne $repo) {
        throw '同名配置指向别处，请保留原配置'
    }
    foreach ($file in 'package.json','cordis.patch.yml') {
        if ((Get-FileHash -LiteralPath "$folder/$file").Hash -ne (Get-FileHash -LiteralPath "profile/$file").Hash) {
            throw '已有配置内容不同，请保留并核对'
        }
    }
    if ((Get-Content -LiteralPath "$folder/cordis.yml" | Where-Object { $_ -notmatch '^\s*(#|$)' }) -join '' -ne '[]') {
        throw '已有配置含自定义内容，请先核对'
    }
} else {
    New-Item -ItemType Directory -Path "$folder/node_modules" -Force | Out-Null
    Copy-Item -LiteralPath 'profile/package.json','profile/cordis.yml','profile/cordis.patch.yml' -Destination $folder
    New-Item -ItemType Junction -Path $link -Target $repo | Out-Null
}
```

这个目录联接指向本仓库。若移动仓库，请先检查旧联接。遇到同名冲突，保留现有目录，换一个未使用的配置名，并同步修改后续命令中的 `--profile` 参数。

## 3 · 验证真实模型能调工具

仅在用户允许模型请求时运行。单独开一个 PowerShell 进程执行这段，退出后模式自动失效。每次启动都要明确设置模式。留空或拼错会使战斗插件不加载，宿主可能仍有通用工具。

```powershell
$env:TERRA_BOSS_MODE = 'replay'
try {
    '挑战大师毁灭者，常规法师，不用机关，输赢都报。' | dsh --profile terra-boss --json
    if ($LASTEXITCODE -ne 0) { throw 'DSH 进程失败' }
} finally {
    Remove-Item Env:TERRA_BOSS_MODE -ErrorAction SilentlyContinue
}
```

逐条检查 JSON 事件。以下三项都满足，才能报告模型回放通过。

1. 只有一次 `tool_call`，工具名 `boss_fight`，输入恰为 `{"plan":"destroyer_mage"}`。唯一参数是枚举值 `plan`。
2. `tool_result` 标注历史回放，数据与步骤 1 的法师败局一致。
3. `final` 说明是回放，正确汇报败局、59.55 秒、受击 11 次、剩余 0。没有调用记录时，即便文字答对也算未通过。

如果用户只要求检查安装，做完可用的步骤 4 即可收工。其他测试用例见 [TESTS.md](TESTS.md)。

## 4 · 只编译，不启动游戏

实测环境为 Windows、PowerShell 7、.NET 10、Terraria 1.4.5.8 和相应的 tModLoader 开发构建 `146cd003eb432670903e30e53ecc6bcbc9afc874`。让 `$env:TML_HOME` 指向包含 `tModLoader.dll` 的目录。核对版本，别替换玩家已有的游戏安装。

```powershell
Get-Command pwsh.exe,dotnet.exe -ErrorAction Stop
if (!$env:TML_HOME -or !(Test-Path -LiteralPath "$env:TML_HOME/tModLoader.dll" -PathType Leaf)) {
    throw '缺少匹配的 tModLoader 开发构建'
}
pwsh -NoProfile -File ./boss145/run.ps1 eye 237 -BuildOnly
if ($LASTEXITCODE -ne 0) { throw '编译失败，检查本场 build.log' }
```

按这次 `Trial` 输出的目录检查 `build.log` 零错误和 `Mods/BossLab.tmod` 生成情况。编译无需角色或世界。若旧版接口报错，先核对开发构建。

## 5 · 用户明确要求实战时

- 需要 Steam 在线可用、没有其他 tModLoader 实例占用。首次启动可能要手动点过欢迎页或模组提示。
- 仅使用专门新建的本地角色 `Scout` 和普通种子、大师、小世界（4200 × 1200）`测试`。先退出游戏，将文件**复制**到 `.local/template/Players/Scout.plr` 和 `.local/template/Worlds/测试.wld`。同名 `.tplr`、`.twld` 若存在也一起复制。游戏内名称必须匹配。不要拿常用档改名，缺模板就报告缺模板。
- 每场在 `.local/boss145/` 下新建副本。程序会改地形、配装并召唤 Boss。实战会打开游戏，结算后自动退出。

下面以用户点名机关毁灭者为例。换目标时只改自然语言指令。用新进程执行一次。

```powershell
$env:TERRA_BOSS_MODE = '1'
try {
    '用机关速杀打一场大师毁灭者，报时间、受击和剩余生命。' | dsh --profile terra-boss --json
    if ($LASTEXITCODE -ne 0) { throw '检查本场游戏与日志，不要重开' }
} finally {
    Remove-Item Env:TERRA_BOSS_MODE -ErrorAction SilentlyContinue
}
```

用 `tool_result` 中的场次名找到对应的 `fights.log`。按顺序核对 `TEST / RUN / START / END`、目标、进程和 `master=True`。按实际结算汇报，49 帧只是历史样本。缺少本场结算就报告未确认，不自动重试。只有胜利、存活、受击为零才能报无伤。

若用户明确要求绕过模型直接打机关毁灭者，改用 `pwsh -NoProfile -File ./boss145/run.ps1 destroyer 329 -Circuit -Once`。这也会开战，和上面的方式二选一。

## 交付

先说明这是固定场地版。分行列出离线、DSH 配置、模型回放、编译、实机五项，各写通过、失败或未运行，并附一条依据或具体缺项。只给脱敏结果，保留用户本地存档和日志。
