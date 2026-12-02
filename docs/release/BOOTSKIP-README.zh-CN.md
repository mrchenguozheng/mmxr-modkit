# MMXR BootSkip — 跳过开机 Logo

给 **METAL MAX Xeno Reborn**（Steam 版）用的单个 BepInEx 插件：跳过启动时的
厂商 Logo 演出（KADOKAWA / 24frame），进标题约 11 秒（原版约 16 秒），少掉的约 5 秒就是那段 Logo 演出。

一个 dll。不依赖共享库、没有配置文件、没有快捷键、不改存档。

## 前置

- Windows 64 位、Steam 版游戏
- BepInEx 5.4.x（x64 / Mono）已装进游戏根目录

## 安装

把压缩包解压到游戏根目录，文件落在这里：

```
...\Metal Max Xeno Reborn\BepInEx\plugins\BootSkip.dll
```

启动游戏即可，没有任何需要配置的东西。

## 卸载

删掉 `BepInEx\plugins\BootSkip.dll`，Logo 演出就回来了。

## 原理

启动流程只等一个静态字段 `CompanyLogo._end`，而它只在 `Exec` 协程末尾才置位。
插件补 `CompanyLogo.Start`：立刻把该字段置 true、关掉 Logo 宿主对象、不启动协程，
整段 `MenuIn → kadokawa → 24frame → MenuOut` 就不存在了。零轮询、零逐帧反射。

## 与完整 MMXR 包的关系

这个插件也在完整 **MMXR** 包里。**不要两个都装**：两处都是同一个
`BootSkip.dll`、同一个插件 GUID。已经在用 MMXR 的话，这个功能你已经有了，
再装这个包只是把同一个文件（同一份构建）覆盖一遍。

## 排查

如果 Logo 还在播，先确认 `BepInEx\plugins\BootSkip.dll` 在位，再看日志里有没有这两行：

```
Loading [MMXR 开机跳过 ...]
开机 Logo 已跳过：不启动 Exec，_end 直接置 true
```

## 许可

代码 MIT。玩家自制，不含任何游戏资源，与 KADOKAWA Games / PQube 无关。
