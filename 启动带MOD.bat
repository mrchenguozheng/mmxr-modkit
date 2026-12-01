@echo off
rem 带 MOD 启动 Metal Max Xeno Reborn
rem 从 Steam 库直接点"开始游戏"时 doorstop 不生效，用这个入口启动可正常注入。

set SteamAppId=1637230
set SteamGameId=1637230
cd /d "C:\My\steamapps\common\Metal Max Xeno Reborn"
start "" "METAL MAX Xeno Reborn.exe"
