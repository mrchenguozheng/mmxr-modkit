// StubGen —— 把游戏安装目录里的私有程序集剥成「只含签名的引用程序集」。
//
// 目的：公开仓库里不能放 Assembly-CSharp.dll 与 Unity 模块的原件（版权归原厂），
// 但插件在编译期必须看到这些类型。本工具把每个方法体替换成 `ldnull; throw`，
// 并删掉对编译毫无用处的私有成员，产出只描述 API 形状的 dll，供 CI 编译使用。
//
// 用法：StubGen <源目录> <输出目录> <名字1;名字2;...>
// 生成结果不含任何 IL 实现，运行时不可用，只能当编译期引用。

using Mono.Cecil;
using Mono.Cecil.Cil;

// verify <目录>：断言目录里每个程序集都不含任何方法体实现。
// CI 的门禁用——桩被打回原程序集、或有人把真实现顺手提交进来，这里立刻失败。
if (args.Length >= 2 && args[0] == "verify") return Verify(args[1]);

if (args.Length < 3)
{
    Console.Error.WriteLine("用法: StubGen <srcDir> <outDir> <name1;name2;...>");
    Console.Error.WriteLine("      StubGen verify <stubDir>");
    return 2;
}

string srcDir = args[0];
string outDir = args[1];
// --conservative：只剥方法体、不裁剪成员。个别程序集在删成员后 Cecil 会写失败，用它兜底。
// （用法说明）
// --conservative      只剥方法体、不裁剪成员
// --strip-attributes  清掉全部特性（个别程序集的自定义特性构造会让 Cecil 写回失败）
bool conservative = args.Contains("--conservative");
bool stripAttributes = args.Contains("--strip-attributes");
var names = string.Join(";", args.Skip(2).Where(a => !a.StartsWith("--")))
    .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Select(n => n.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? n : n + ".dll")
    .ToArray();

Directory.CreateDirectory(outDir);

// 依赖程序集都躺在同一个目录里（Unity 的模块互相引用），resolver 指过去即可
var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(srcDir);

int ok = 0, missing = 0, failed = 0;
long srcTotal = 0, outTotal = 0;

foreach (var name in names)
{
    var src = Path.Combine(srcDir, name);
    if (!File.Exists(src))
    {
        Console.WriteLine($"MISSING  {name}");
        missing++;
        continue;
    }

    try
    {
        var asm = AssemblyDefinition.ReadAssembly(src, new ReaderParameters
        {
            AssemblyResolver = resolver,
            ReadSymbols = false,
            ReadingMode = ReadingMode.Immediate,
        });
        var mod = asm.MainModule;

        // 编译器生成的关键字容器：字段带 RVA 数据，剥掉 IL 后就没人引用了
        foreach (var t in mod.Types.Where(t => t.Name == "<PrivateImplementationDetails>").ToList())
            mod.Types.Remove(t);

        if (stripAttributes)
        {
            mod.CustomAttributes.Clear();
            foreach (var t in mod.GetTypes())
            {
                t.CustomAttributes.Clear();
                foreach (var m in t.Methods) m.CustomAttributes.Clear();
                foreach (var f in t.Fields) f.CustomAttributes.Clear();
                foreach (var p in t.Properties) p.CustomAttributes.Clear();
                foreach (var e in t.Events) e.CustomAttributes.Clear();
                foreach (var g in t.GenericParameters) g.CustomAttributes.Clear();
            }
        }

        foreach (var type in mod.GetTypes().ToList())
        {
            if (type.Name == "<Module>") continue;

            if (conservative)
            {
                foreach (var m in type.Methods) CollapseBody(m);
                continue;
            }

            foreach (var f in type.Fields.ToList())
                if (!KeepField(type, f)) type.Fields.Remove(f);

            // 属性/事件的访问器一律保留：C# 是按「属性」这个元数据项找成员的，
            // 只要有一个访问器被删，Cecil 写回时 MethodSemantics 就落空、整条属性消失，
            // 编译期报「X 不包含某某的定义」（TMP_FontAsset.characterTable 就是这么丢的）。
            // 先把访问器解析出来缓存住：Cecil 的 GetMethod 是懒解析、从 DeclaringType.Methods 里找，
            // 方法从集合移除后再访问会得到 null。
            var accessors = new HashSet<MethodDefinition>();
            foreach (var p in type.Properties)
            {
                if (p.GetMethod != null) accessors.Add(p.GetMethod);
                if (p.SetMethod != null) accessors.Add(p.SetMethod);
            }
            foreach (var e in type.Events)
            {
                if (e.AddMethod != null) accessors.Add(e.AddMethod);
                if (e.RemoveMethod != null) accessors.Add(e.RemoveMethod);
                if (e.InvokeMethod != null) accessors.Add(e.InvokeMethod);
            }

            var dead = new HashSet<MethodDefinition>();
            foreach (var m in type.Methods.ToList())
                if (!KeepMethod(m) && !accessors.Contains(m)) { type.Methods.Remove(m); dead.Add(m); }

            // MethodImpl 表里指向已删方法的映射要一起清掉，否则 Cecil 保存时报错
            foreach (var m in type.Methods)
                for (int i = m.Overrides.Count - 1; i >= 0; i--)
                    if (dead.Contains(m.Overrides[i])) m.Overrides.RemoveAt(i);

            foreach (var m in type.Methods) CollapseBody(m);
        }

        var dest = Path.Combine(outDir, name);
        asm.Write(dest);
        asm.Dispose();

        long a = new FileInfo(src).Length, b = new FileInfo(dest).Length;
        srcTotal += a; outTotal += b;
        Console.WriteLine($"OK       {name,-38} {a,10:N0} -> {b,9:N0}  ({b * 100.0 / a,5:F1}%)");
        ok++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"FAILED   {name}: {ex.GetType().Name}: {ex.Message}");
        failed++;
    }
}

Console.WriteLine($"---");
Console.WriteLine($"成功 {ok} / 缺失 {missing} / 失败 {failed}；{srcTotal:N0} -> {outTotal:N0} 字节（{outTotal * 100.0 / Math.Max(srcTotal, 1):F1}%）");
return failed == 0 && missing == 0 ? 0 : 1;

// 枚举的底层字段（value__ 与各成员）必须原样留着，否则类型本身不合法
static bool KeepField(TypeDefinition owner, FieldDefinition f)
{
    if (owner.IsEnum) return true;
    return f.IsPublic || f.IsFamily || f.IsFamilyOrAssembly;
}

// 保留所有外部可见的成员，以及虚方法（显式接口实现是 private+virtual，删了接口就落空）
static bool KeepMethod(MethodDefinition m)
{
    if (m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly) return true;
    if (m.IsVirtual || m.IsAbstract || m.IsPInvokeImpl) return true;
    return false;
}

static void CollapseBody(MethodDefinition m)
{
    if (!m.HasBody) return; // abstract / extern

    var body = new MethodBody(m) { MaxStackSize = 1, InitLocals = false };
    var il = body.GetILProcessor();
    il.Emit(OpCodes.Ldnull);
    il.Emit(OpCodes.Throw);
    m.Body = body;
}

// 桩的判据只有一条：任何方法体都必须是 `ldnull; throw`（2 字节）。
// 反过来说，code size > 2 就意味着有实现残留，桩不再是桩。
static int Verify(string dir)
{
    if (!Directory.Exists(dir))
    {
        Console.Error.WriteLine($"目录不存在: {dir}");
        return 2;
    }

    var files = Directory.GetFiles(dir, "*.dll", SearchOption.TopDirectoryOnly)
        .OrderBy(f => f, StringComparer.Ordinal).ToArray();
    if (files.Length == 0)
    {
        Console.Error.WriteLine($"目录里没有 dll: {dir}");
        return 2;
    }

    int asms = 0, methods = 0, bad = 0;
    // Deferred：只校验本模块的方法体，不去解析外部程序集。
    // 用 Immediate 会在读到命中 UnityEngine 模块的方法签名时抛 AssemblyResolutionException，
    // 而桩目录里本来就只有被引用的那批程序集，解析必然失败。
    var resolver = new DefaultAssemblyResolver();
    resolver.AddSearchDirectory(dir);
    var readerParams = new ReaderParameters
    {
        AssemblyResolver = resolver,
        ReadSymbols = false,
        ReadingMode = ReadingMode.Deferred,
    };
    foreach (var f in files)
    {
        try
        {
            using var asm = AssemblyDefinition.ReadAssembly(f, readerParams);
            asms++;

            foreach (var t in asm.MainModule.GetTypes())
                foreach (var m in t.Methods)
                {
                    if (!m.HasBody) continue;
                    methods++;
                    if (m.Body.CodeSize > 2)
                    {
                        if (bad < 20) Console.WriteLine($"BAD      {Path.GetFileName(f)} :: {m.FullName}  code={m.Body.CodeSize}");
                        bad++;
                    }
                }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FAILED   {Path.GetFileName(f)}: {ex.GetType().Name}: {ex.Message}");
            bad++;
        }
    }

    Console.WriteLine(bad == 0
        ? $"OK       {asms} 个程序集，{methods:N0} 个方法体，全部为 ldnull;throw"
        : $"FAIL     {asms} 个程序集，{methods:N0} 个方法体，异常 {bad} 处");
    return bad == 0 ? 0 : 1;
}
