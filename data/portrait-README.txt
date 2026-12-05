MMXR.Portrait 立绘插件
=====================

【功能 1：新档直接就是織田non 版】
原版新档出厂值是"原版那套"（SaveData.NewGame 里 _config_visualFlag = false）。
插件只在新档生成的那一刻把它改成 true，也就是織田non 版 —— 之后这个存档自己带着 true，
游戏内视觉模式设置项照旧存在、也能改，插件不会再回写。
老存档一概不碰：存档里是 false 就显示原版那套，是 true 就显示織田non。
想关掉这项：BepInEx\config\mmxr.portrait.cfg 里 ForceOdanon = false。

【功能 2：套件替换】
本目录放一个 skin.ini，写一行：
    skin = 子文件夹名
插件就去读本目录\子文件夹名\ 里的图，文件名（去扩展名）= 立绘资源名，一张对一张替换
"当前正在显示的那套"里的图。名字对不上、尺寸不合规、文件夹不存在、文件夹是空的 ——
都回退成原版，不会空白。

改 skin.ini 或往文件夹里加图，要重启游戏才生效（只在启动时扫一次目录）。
支持 png / jpg / jpeg（Unity 的 LoadImage 只认这几种，bmp、tga、webp 不认）。

目录长这样：
    BepInEx\portraits\
        skin.ini
        sprite-spec.tsv      <- 尺寸规格表，守卫和工具共用这一份，别删
        README.txt
        odanon_hd\           <- 一套
            S_PC000_00_odanon.png
            BustUp_PC000_00_odanon.png
            taris_status_odanon.png …

【尺寸（固定）】
显示尺寸永远等于原图占位（ppu 按宽度折算），所以更大的图只提升清晰度，不会撑破 UI。
规则：宽必须是原图宽的 1~8 整数倍，高 = 原图高 × 同一倍率。常用 2x。

  对话大立绘（832x2048）
      S_PC000_00  S_PC001_00  S_PC002_00  S_PC003_00  S_PC004_00
      S_PC005_00  S_PC006_00  S_PC009_00  S_PC010_00  S_PC011_00
      織田non 版就是这些名字后面加 _odanon
  菜单大立绘 BustUp（500x568）
      BustUp_PC000_00 … BustUp_PC007_00（各有 _odanon）、BustUp_Dog000_00
  菜单小头像（247x121）
      taris_status yockey_status toni_status diran_status
      maria_status misaki_status itika_status poem_status（各有 _odanon）
  狗（没有織田non 版）
      S_Dog000_00（560x772）、BustUp_Dog000_00（500x568）
      dog_status（155x146）、dog_status_skill（247x121）

注意：名字要跟"当前显示的那套"完全一致。
  显示織田non 那套时，游戏要的是 S_PC000_00_odanon，你的文件就得叫 S_PC000_00_odanon.png；
  显示原版那套时写 S_PC000_00.png。不做任何名字猜配。
  运行时 Sprite 名会被 Unity 加上 "(Clone)" 后缀（日志里看得见），插件匹配时会先剥掉再对一次，文件名照上面写就行。

【做套件 / 校验】
  工程里 tools\portrait-skin.ps1 ：
    List                         看规格表（含 1x/2x/3x 尺寸）
    New <套件名>                  建目录 + manifest.txt 清单
    New <套件名> -Scale 1 -Filter 'taris*'   顺带生成占位图
    Check <套件名>                校验尺寸/名字/格式，不合规退出码 1
    Export 'S_PC000*' <目录>      从游戏包里导出原图当底版
    Deploy                       把规格表铺到本目录
  详细规格与守卫规则见工程 docs\portrait-skin.md 。

查错：日志（BepInEx\LogOutput.log）关键字
  立绘 套件=xxx 图=N 规格表=M     套件读到了几张可用的图
  立绘 尺寸不合规 已忽略 …        看名字、实际尺寸、要求，改图即可
  立绘 未登记名字 N 张            名字不在规格表，放行但不校验
  立绘 缺规格表 sprite-spec.tsv   没铺规格表，尺寸不校验
  立绘 覆盖 名字 ← 文件           这张真的换了
  立绘 读图失败                   图片本身有问题
