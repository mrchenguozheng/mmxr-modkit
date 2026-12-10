;@Ahk2Exe-SetMainIcon MMXR-Launcher.ico
;@Ahk2Exe-SetVersion @MMXR_VERSION@.0
;@Ahk2Exe-SetName MMXR Launcher
;@Ahk2Exe-SetProductName MMXR Launcher
;@Ahk2Exe-SetDescription MMXR 启动器：拉起 METAL MAX Xeno Reborn 并转发鼠标键
;@Ahk2Exe-SetCopyright MMXR

#Requires AutoHotkey v2.0
#SingleInstance Force
#MaxThreadsPerHotkey 5
Persistent

; ──────────────────────────────────────────────────────────────────────────
; MMXR 启动器 @MMXR_VERSION@
; 玩家侧就双击这一个：没在跑就从 Steam 把游戏拉起来，然后一直挂着转发鼠标键。
; 开发机上由 scripts\deploy.ps1 投放 .ahk 到游戏根目录；发布包里是编译后的
; MMXR Launcher.exe（scripts\build-launcher.ps1 或 GitHub Actions 编）。
;
; 两件事：
;   1) 启动器：游戏没跑就拉起来。Steam 客户端在跑就走 steam://（成就 / DLC / 更新照常）；
;      Steam 没开就先直接跑同目录的游戏主程序（不是 Steam 渠道的机器上没有客户端），
;      起不来再回退 steam://
;   2) 输入桥：插件接管相机（自由视角 / 炮镜），这个脚本接管鼠标那几个游戏没绑定的键
;      - 游戏里的输入走 Rewired，keybd_event 那种老注入它不认，AHK 的 Send 认
;      - 中键 → I 指令菜单，左键 → 空格 互动，右键 → H 取消，滚轮上/下 → ↑/↓
;      - W/S 额外按下一份 O/P，开车时不用换手
; 游戏退出时不跟着退：先停转发，问一句「退出脚本 / 重新启动游戏 / 留在托盘」。
; ──────────────────────────────────────────────────────────────────────────

; 游戏进程名（任务管理器里看到的那个）
GAME_EXE := "METAL MAX Xeno Reborn.exe"
; Steam 的进程名：没开的话要等它自己起来再登录，等待窗口得放宽
STEAM_EXE := "steam.exe"
; Steam 的 AppID（Metal Max Xeno Reborn）
APPID    := "1637230"

; 转发开关：游戏退出后置 true，热键照旧存在但什么都不发
Paused := false
; 已经问过「要不要退出」没有：问过就不再问，只等游戏重新起来
Asked := false
; 点了「重新启动游戏」之后：等 Steam 把进程拉起来，最多等 3 分钟
Restarting := false
RestartDeadline := 0

SetKeyDelay(0, 0)
DetectHiddenWindows(false)

; 托盘里留一个「退出」：脚本平时没有窗口，没这个只能去任务管理器杀
; 标题项在最上、退出项在最下，Default 必须和 Add 时的名字逐字一致（v2 会校验，
; 名字对不上直接抛 "Nonexistent menu item"）
A_TrayMenu.Delete()
A_TrayMenu.Add("MMXR 启动器 @MMXR_VERSION@", (*) => "")
A_TrayMenu.Add()
A_TrayMenu.Add("退出 / Exit", (*) => ExitApp())
A_TrayMenu.Default := "退出 / Exit"

; 0) 先把游戏主程序认出来：同目录里名字含 Xeno…Reborn 的那个 exe
;    别的渠道包出来可能改了文件名，进程检测和窗口匹配都跟着用实际名字
localExe := FindGameExe()
if (localExe != "") {
    SplitPath(localExe, &localName, &gameDir)
    GAME_EXE := localName
}

; 1) 没跑就拉起来
;    Steam 在跑 → 走 URI，成就 / DLC / 更新都正常
;    Steam 没开 → 先直接跑同目录的游戏主程序；Steam 版 exe 会自己把客户端带起来，
;                起不来（或等超时）再回退 steam://
;    先看 Steam 在不在：在的话只是把游戏拉起来，60 秒够；
;    没在的话 steam:// 要先启动 Steam、等登录态、可能还要处理更新，给 180 秒
if (!ProcessExist(GAME_EXE)) {
    steamUp := ProcessExist(STEAM_EXE) ? true : false
    useLocal := (!steamUp) && (localExe != "")
    totalStart := A_TickCount

    if (useLocal) {
        try {
            Run('"' localExe '"', gameDir)
        } catch as e {
            MsgBox("没能直接启动游戏主程序。`n`n"
                . "原因：" e.Message "`n"
                . "程序：" localExe "`n`n"
                . "可以先手动双击这个 exe 试试；脚本不再继续。", "MMXR 启动器", "Icon!")
            ExitApp()
        }
    } else {
        try {
            Run("steam://rungameid/" APPID)
        } catch as e {
            MsgBox("没能通过 Steam 拉起游戏。`n`n"
                . "原因：" e.Message "`n`n"
                . "通常是 Steam 没装，或者 steam:// 协议被别的程序抢占了。`n"
                . "脚本不再继续。", "MMXR 启动器", "Icon!")
            ExitApp()
        }
    }

    ; 2) 每 2 秒看一次，等到上限为止
    maxWaitMs := steamUp ? 60000 : 180000
    startTick := A_TickCount
    while (!ProcessExist(GAME_EXE) && (A_TickCount - startTick < maxWaitMs)) {
        Sleep(2000)
    }

    ; 2.5) 本地 exe 没起来：回退 steam://（Steam DRM 版在客户端没跑时就是这样）
    if (useLocal && !ProcessExist(GAME_EXE)) {
        try {
            Run("steam://rungameid/" APPID)
            startTick := A_TickCount
            while (!ProcessExist(GAME_EXE) && (A_TickCount - startTick < 180000)) {
                Sleep(2000)
            }
        }
    }

    ; 3) 等到上限还没起来就收工，说清楚当时 Steam 是什么状态
    if (!ProcessExist(GAME_EXE)) {
        waited := Round((A_TickCount - totalStart) / 1000)
        MsgBox("等了 " waited " 秒，游戏进程始终没出现。`n`n"
            . (steamUp
                ? "Steam 当时是开着的：多半还在更新，或者有覆盖层把启动拦下了。`n"
                : "Steam 没开，直接跑主程序也没起来：可能仍在更新，或这个版本只能从 Steam 启动。`n")
            . "可以再双击一次启动器重试，也可以手动从 Steam 启动。", "MMXR 启动器", "Icon!")
        ExitApp()
    }
}

; 4) 游戏在，就把它运行期间的三颗鼠标键和滚轮接到游戏自己的 action 上
;    只用 ~ 不吞原键，游戏那边该收到的鼠标事件照收
;    两层焦点检查：#HotIf 让热键只在游戏窗口活动时存在；回调里再确认一次，
;    防止热键触发那一瞬间焦点已经切到别的窗口（浏览器、聊天框）还往里塞 i/j/h
#HotIf WinActive("ahk_exe " GAME_EXE)
~*MButton::Forward("i")     ; 中键   → I     指令菜单
~*LButton::Forward("Space") ; 左键   → 空格  互动
~*RButton::Forward("h")     ; 右键   → H     取消
~*WheelUp::Forward("Up")    ; 滚轮上 → ↑
~*WheelDown::Forward("Down") ; 滚轮下 → ↓
~*w::ForwardDown("o")       ; W      → O     战车加速（W 本身照传，步行前进不变）
~*s::ForwardDown("p")       ; S      → P     战车刹车（S 本身照传，步行后退不变）
#HotIf

; 6) 按住 W/S 时多按住一份 O/P
;    Rewired 里 Move Vertical = W/S，Vehicle Accel/Brake = O/P，两套 action 分属
;    步行与驾驶，同时按下不会互相顶掉。O 上另有一条 ActionMenuInformation，
;    只在战斗指令菜单里 GetButtonDown 才响应；P 上的 Walk 在游戏代码里没有监听点。
;    Vehicle Accel 是 GetButton 按住判定，所以必须成对 down/up，连点会一顿一顿。
;    抬起端不挂焦点条件：焦点切走时也要把 O/P 松开，免得卡在按下状态。
~*w Up::ForwardUp("o")
~*s Up::ForwardUp("p")

Forward(key) {
    global GAME_EXE, Paused
    if (Paused)
        return
    if (!WinActive("ahk_exe " GAME_EXE))
        return
    Send("{" key "}")
}

ForwardDown(key) {
    global GAME_EXE, Paused
    if (Paused)
        return
    if (!WinActive("ahk_exe " GAME_EXE))
        return
    Send("{" key " down}")
}

ForwardUp(key) {
    Send("{" key " up}")
}

; 游戏走了那一刻把手里的 O/P 松开，别让它们卡在按下状态
ReleaseHeld() {
    Send("{o up}{p up}")
}

; 5) 每秒看一次游戏进程：没了就停转发、问下一步；回来就自动接上
SetTimer(WatchGame, 1000)

WatchGame() {
    global GAME_EXE, Paused, Asked, Restarting, RestartDeadline
    if (ProcessExist(GAME_EXE)) {
        Restarting := false
        if (Paused)
            ResumeForwarding()
        return
    }

    ; 在等 Steam 把游戏拉起来：不重复弹框，超时就收手
    if (Restarting) {
        if (A_TickCount > RestartDeadline) {
            Restarting := false
            Asked := true
            TrayTip("重启后等了 3 分钟，游戏仍未出现。启动器继续留在托盘。", "MMXR 启动器", 2)
        }
        return
    }

    ; 游戏已经没了；只问一次，之后安静等它回来
    if (Asked)
        return

    Asked := true
    Paused := true
    ReleaseHeld()

    act := AskExitAction()
    if (act = "exit") {
        ExitApp()
    }
    if (act = "restart") {
        RestartGame()
        return
    }

    TrayTip("按键转发已暂停，收进托盘。游戏下次启动时自动恢复。", "MMXR 启动器", 1)
}

; 退出询问：不用系统 MsgBox 的「是 / 否 / 取消」
; 那三个词跟动作对不上（「是」竟然是退出脚本），一行解释读三遍才敢点，
; 焦点还默认落在「是」上，误按 Enter 就把启动器关了。
; 这里画一个小窗口，按钮上直接写动作，焦点给最安全的「留在托盘」，
; Esc 和点右上角关闭同样算留在托盘。
AskExitAction() {
    try {
        return ShowExitDialog(true)
    } catch as e {
        ; 带说明的窗口没画出来，就画个只剩三个动作按钮的；系统 MsgBox 的
        ; 「是 / 否 / 取消」在这里永远不用 —— 那几个词跟动作对不上
        try {
            return ShowExitDialog(false)
        } catch as e2 {
            TrayTip("游戏已退出，按键转发已暂停。启动器留在托盘，游戏下次启动时自动恢复。", "MMXR 启动器", 2)
            return "tray"
        }
    }
}

ShowExitDialog(full) {
    global DlgResult, Dlg
    DlgResult := ""

    Dlg := Gui("+AlwaysOnTop -MinimizeBox -MaximizeBox", "MMXR 启动器")
    Dlg.MarginX := 18
    Dlg.MarginY := 14

    if (full) {
        Dlg.SetFont("s12 bold")
        Dlg.Add("Text", "w560", "游戏已退出，按键转发已暂停")
        Dlg.SetFont("s10")
        Dlg.Add("Text", "w560 y+6", "中键（指令菜单）、左右键（互动 / 取消）、W/S 补键，现在都不再发送。")
        Dlg.Add("Text", "w560 y+10", "接下来做什么？")
    } else {
        Dlg.SetFont("s11 bold")
        Dlg.Add("Text", "w560", "按键转发已暂停，接下来做什么？")
    }

    btnExit := Dlg.Add("Button", "w176 h32 y+8", "退出启动器")
    btnRestart := Dlg.Add("Button", "w176 h32 x+8 yp", "重新启动游戏")
    btnTray := Dlg.Add("Button", "w176 h32 x+8 yp Default", "留在托盘")

    if (full) {
        Dlg.SetFont("s10")
        Dlg.Add("Text", "w560 x18 y+12", "「留在托盘」下次启动自动恢复转发，不再弹这个窗口。")
        Dlg.Add("Text", "w560 x18 y+4", "「退出启动器」想再玩时，重新双击启动器即可。")
        Dlg.Add("Text", "w560 x18 y+4", "「重新启动游戏」最多等 3 分钟，Steam 没开就跑主程序。")
    }

    btnExit.OnEvent("Click", ChooseExit.Bind("exit"))
    btnRestart.OnEvent("Click", ChooseExit.Bind("restart"))
    btnTray.OnEvent("Click", ChooseExit.Bind("tray"))
    Dlg.OnEvent("Escape", ChooseExit.Bind("tray"))
    Dlg.OnEvent("Close", ChooseExit.Bind("tray"))

    Dlg.Show("Center")
    while (DlgResult = "")
        Sleep(20)

    action := DlgResult
    try Dlg.Destroy()
    Dlg := ""
    return action
}

ChooseExit(action, *) {
    global DlgResult
    DlgResult := action
}

; 重新拉起游戏：Steam 在跑就走 URI；Steam 没开就先直接跑同目录的主程序
; 不在这里阻塞等待，交给 WatchGame 每秒轮询
RestartGame() {
    global APPID, Paused, Asked, Restarting, RestartDeadline
    Paused := true

    localExe := FindGameExe()
    if (!ProcessExist(STEAM_EXE) && localExe != "") {
        try {
            SplitPath(localExe, , &gameDir)
            Run('"' localExe '"', gameDir)
            Restarting := true
            RestartDeadline := A_TickCount + 180000
            TrayTip("正在直接启动游戏主程序，最多等 3 分钟…", "MMXR 启动器", 1)
            return
        }
    }

    try {
        Run("steam://rungameid/" APPID)
    } catch as e {
        Asked := true
        MsgBox("重新启动游戏失败：" e.Message "`n`n"
            . "脚本留在托盘里，可以手动从 Steam 启动。", "MMXR 启动器", "Icon!")
        return
    }
    Restarting := true
    RestartDeadline := A_TickCount + 180000
    TrayTip("正在通过 Steam 启动游戏，最多等 3 分钟…", "MMXR 启动器", 1)
}

ResumeForwarding() {
    global Paused, Asked
    Paused := false
    Asked := false
    TrayTip("游戏已启动，按键转发已恢复。", "MMXR 启动器", 1)
}

; 同目录里找游戏主程序：名字里同时有 xeno 和 reborn（大小写不敏感）
; 找不到返回空串，调用方回退到 Steam。排除启动器自己
FindGameExe() {
    loop files, A_ScriptDir "\*.exe" {
        if (A_LoopFileFullPath = A_ScriptFullPath)
            continue
        if (RegExMatch(A_LoopFileName, "i)xeno.*reborn"))
            return A_LoopFileFullPath
    }
    return ""
}

