# 遥控接口（已停用，2026-12-01）

`RemoteDrive.cs` 原先是 `PartyVehicle` 里的一个模块：本机 TCP 47777，外部程序发 `manual` / `goto` / `stop` / `follow` / `sense` 直接开车。用户要求"把遥控的功能独立出去，暂时不开发也不使用"，所以：

- 代码挪到这个目录，**不在 `PartyVehicle.csproj` 编译范围内**（项目只编译 `src\PartyVehicle\` 下的文件），DLL 里已经没有这部分代码，端口不再监听。
- `PartyVehicle.cs` 里所有引用（Awake 里 `RemoteDrive.Start`、OnDestroy 里 `Stop`、Update 里 `Tick`、跟随钩子里的 `Note` / `NoteSize` / `PlayerTransform` / `Get` / `Drive`）已全部删除。
- 跟随逻辑（含编队槽位、防翻防跳、停车）保持原样，与遥控无耦合。

## 要恢复的话

1. 把 `RemoteDrive.cs` 移回 `src\PartyVehicle\`。
2. 在 `PartyVehiclePlugin.Awake` 末尾恢复端口启动：

```csharp
try
{
    int port = RemoteDrive.DefaultPort;
    if (Config != null)
    {
        port = Config.Bind("Remote", "Port", RemoteDrive.DefaultPort, "遥控接口端口（127.0.0.1）。0 = 关闭。").Value;
    }
    if (port > 0) RemoteDrive.Start(port);
}
catch (Exception e) { Log.LogWarning("遥控接口未启动: " + e.Message); }
```

3. `OnDestroy` 里恢复 `RemoteDrive.Stop();`，`Update` 开头恢复 `RemoteDrive.Tick();`。
4. 跟随钩子里、`SlotPoint` 算完 `dist` 之后恢复这段：

```csharp
RemoteDrive.Note(ent.EntityId, t);
RemoteDrive.NoteSize(ent.EntityId, _sizeOf.ContainsKey(key) ? _sizeOf[key] : 0f);
RemoteDrive.PlayerTransform = player.transform;
RemoteDrive.Command rc = RemoteDrive.Get(ent.EntityId);
if (rc != null && RemoteDrive.Drive(rc, t, rigidbody, behavior, mask, dt))
{
    return false;
}
```

5. `PatchUpdateFollowState.SetBehavior` 是遥控和跟随共用的，已留在 `PartyVehicle.cs`，不用动。
6. `Sense` 依赖 `EnemyAiController`、`BattleManager` 等，恢复前先确认这些 API 没变。

协议说明见 `protocol.md`（原 `docs\remote-drive.md`，那份仍保留在 docs 下）。
