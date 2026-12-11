# refs/managed —— 游戏程序集的签名桩

这里的 dll **不是**游戏本体的原始程序集。它们是从本地 `METAL MAX Xeno Reborn_Data\Managed`
里的一份副本剥出来的「引用程序集」：

- 所有方法体被替换成 `ldnull; throw`，不含任何 IL 实现，运行时调用必然抛异常；
- 私有字段与私有方法已删除，只留类型、成员签名、继承与接口关系；
- 生成工具是 `tools\StubGen`（Mono.Cecil 0.11.6），一键重建走 `tools\gen-stubs.ps1`。

**存在的理由**：插件的 csproj 全部引用 `Assembly-CSharp.dll` 与各 Unity 模块，缺了它们编译不过；
而原厂 dll 的版权不在本项目手里，不能进公开仓库。签名桩只描述 API 形状，
让 CI 能在没有游戏本体的机器上把 27 个工程全部编译一遍。

**校验**：`refs/MANIFEST.txt` 记录了每个源文件与对应桩的 SHA256 和大小，可据此确认桩对应哪一份
游戏安装。桩只在游戏本体更新或新增 Unity 模块引用时才需要重建。

**不在仓库里**：`refs\managed\` 已被 `.gitignore` 排除。桩虽然是「无实现」的，但文件形态仍是
Windows PE，躺在源码树里会让仓库和源码包被打上「含可执行文件」的标签，公开分发时解释成本很高。

现在的流转：

| 步骤 | 命令 | 产物 |
|---|---|---|
| 生成（需游戏本体） | `tools\gen-stubs.ps1` | `refs\managed` + `refs\MANIFEST.txt` |
| 打包 | 上一步自动调用 `scripts\pack-stubs.ps1` | `dist\refs-stubs.zip` + `refs\stubs.zip.sha256` |
| 分发 | 传到 release tag `refs-v1` 的 `refs-stubs.zip` | — |
| 取用（新克隆 / CI） | `scripts\fetch-stubs.ps1` | `refs\managed` |

`fetch-stubs.ps1` 落盘后会自动跑 `scripts\check-stubs.ps1`，做两道核对：先验 `stubs.zip.sha256`
与 `MANIFEST.txt` 的哈希，再用 `StubGen verify` 把每个方法体读一遍，断言全是 `ldnull; throw`。
CI 里同样的检查是一次硬门禁——桩被打回原程序集、或有人把真实现提交进来，构建立刻失败。

**不要**把这些 dll 放进发布包，也不要部署到游戏目录——它们是编译期占位，运行时会直接崩。
