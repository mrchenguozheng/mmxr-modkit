#Requires AutoHotkey v2.0
#SingleInstance Force
#MaxThreadsPerHotkey 5
Persistent

; ──────────────────────────────────────────────────────────────────────────
; MMXR 配套件 @MMXR_VERSION@
; 由 scripts\deploy.ps1 投放到游戏根目录，版本号与 BepInEx\plugins 里那批 dll 一致。
; 它不参与 BepInEx 加载，是插件之外的最后一层输入桥：
;   - 插件接管相机（自由视角 / 炮镜），这个脚本接管鼠标那几个游戏没绑定的键
;   - 游戏里的输入走 Rewired，keybd_event 那种老注入它不认，AHK 的 Send 认
;   - 中键 → I 指令菜单，左键 → 空格 互动，右键 → H 取消，滚轮上/下 → ↑/↓
; ──────────────────────────────────────────────────────────────────────────

; 游戏进程名（任务管理器里看到的那个）
GAME_EXE := "METAL MAX Xeno Reborn.exe"
; Steam 的进程名：没开的话要等它自己起来再登录，等待窗口得放宽
STEAM_EXE := "steam.exe"
; Steam 的 AppID（Metal Max Xeno Reborn）
APPID    := "1637230"

SetKeyDelay(0, 0)
DetectHiddenWindows(false)

; 托盘里留一个「退出」：脚本平时没有窗口，没这个只能去任务管理器杀
A_TrayMenu.Delete()
A_TrayMenu.Add("退出", (*) => ExitApp())
A_TrayMenu.Add()
A_TrayMenu.Add("MMXR 鼠标转发 @MMXR_VERSION@", (*) => "")
A_TrayMenu.Default := "退出"

; 1) 没跑就从 Steam 拉起来
;    先看 Steam 在不在：在的话只是把游戏拉起来，60 秒够；
;    没在的话 steam:// 要先启动 Steam、等登录态、可能还要处理更新，给 180 秒
if (!ProcessExist(GAME_EXE)) {
    steamUp := ProcessExist(STEAM_EXE) ? true : false
    maxWaitMs := steamUp ? 60000 : 180000

    try {
        Run("steam://rungameid/" APPID)
    } catch as e {
        MsgBox("拉起 Steam 失败：" e.Message "`n`n"
            . "可能是 Steam 没装、或 steam:// 协议处理被别的软件抢了。`n"
            . "脚本退出。", "MMXR 鼠标转发", "Icon!")
        ExitApp()
    }

    ; 2) 每 2 秒看一次，等到上限为止
    startTick := A_TickCount
    while (!ProcessExist(GAME_EXE) && (A_TickCount - startTick < maxWaitMs)) {
        Sleep(2000)
    }

    ; 3) 等到上限还没起来就收工，说清楚当时 Steam 是什么状态
    if (!ProcessExist(GAME_EXE)) {
        waited := Round((A_TickCount - startTick) / 1000)
        MsgBox("等了 " waited " 秒也没等到 " GAME_EXE "`n`n"
            . (steamUp
                ? "Steam 当时已经在跑，多半是游戏更新中、或启动项被别的覆盖层挡了。`n"
                : "Steam 当时没开，可能还停在登录页、或者在处理更新。`n")
            . "脚本退出。", "MMXR 鼠标转发", "Icon!")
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
    global GAME_EXE
    if (!WinActive("ahk_exe " GAME_EXE))
        return
    Send("{" key "}")
}

ForwardDown(key) {
    global GAME_EXE
    if (!WinActive("ahk_exe " GAME_EXE))
        return
    Send("{" key " down}")
}

ForwardUp(key) {
    Send("{" key " up}")
}

; 5) 游戏没了，脚本跟着走
SetTimer(WatchGame, 1000)

WatchGame() {
    global GAME_EXE
    if (!ProcessExist(GAME_EXE))
        ExitApp()
}
