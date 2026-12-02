# 角色立绘替换：模型锚点与提示词

这份文档只解决一件事：新画的立绘必须和游戏里的 3D 模型是同一个角色，画风可以换，特征不能换。

## 数据来源

- 模型：`Metal Max Xeno Reborn_Data\StreamingAssets\aa\Windows\StandaloneWindows64\defaultlocalgroup_assets_character_human_pcXXX_*.bundle`，每个角色 3~13 个 `SkinnedMeshRenderer`。用 UnityPy 直接导出 OBJ，不经过游戏内截图。
- 官方立绘：同目录 `defaultlocalgroup_assets_portrait.bundle`，一个角色两套贴图：
  - `S_PC0xx_00.png`：Reborn 版，緒賀岳志画风。
  - `S_PC0xx_00_odanon.png`：Xeno 原版，織田non 画风。后缀就是画师名，这也证实了角色设计是織田non，3D 模型是开发组按设定做的。
- 离线渲染：Blender 5.3，正交相机，正面/左侧/背面/右侧/脸部特写五张，贴图用包内 albedo，按子网格分材质。
- 复现脚本：`tools\charref\export_models.py`（模型+贴图）、`tools\charref\export_portraits.py`（官方立绘）、`tools\charref\render_views.py`（Blender 五视图）。
- 一个包里可能挂多个模型根节点（Toni 就有 `PC002_00` 和 `PC002_01`）。导出时只取 `PCxxx_00`，否则两套模型会叠在同一个渲染里。
- 注意：模型贴图带烘焙脏污层，颜色比插画旧；**结构、配件、分层看模型，干净配色看立绘。**

参考图都在 `docs\characters\refs\`：

- `contact_front.jpg`：10 人正面全身。
- `contact_face.jpg`：10 人脸部特写。
- `portraits_reborn.jpg` / `portraits_odanon.jpg`：两版官方立绘并排。
- `pc000_front.jpg` … `pc011_front.jpg`：单角色正面；同名 `_face.jpg` 是脸部。
- `toni_party_front.jpg` / `toni_npc_front.jpg`：Toni 队伍版与 NPC 版对照，证明“两套衣服”是两套独立模型。
- `pom_details.jpg`：Po-M 顶视图、头部、躯干、腰胯、腿部五连特写。

## 三版对照的关键结论

| 角色 | 3D 模型 | 織田non 版 | 緒賀岳志 版 | 新图取谁 |
|---|---|---|---|---|
| Talis | 红发刺头、左手机械、红衣黑披风 | 同 | 同，写实化 | 三者一致，按模型 |
| Yokky | **绿发**、护目镜、蓝工装 | **绿发**、蓝背心、大背包 | **金发+蓝贝雷帽** | 取模型的绿发，不取 Reborn 的金发 |
| Toni | 棕发齐刘海、白衬衫+橙色前胸片+深棕束腰+橙格裙；另有 NPC 版 `PC002_01` | 白衬衫+橙色胸片+深色束腰 | 同，蓝眼 | 队伍版 `PC002_00`，不取 NPC 外套版 |
| Dylan | 金发、裸上身+黑胸带、黄黑裤 | 裸上身+铁链 | 裸上身+胸带 | 按模型 |
| Maria | 紫高马尾、蓝丝带、紫披肩、黑胸衣 | 同，更夸张 | 同，写实化 | 按模型 |
| Misaki | 深蓝长发、眼镜、青绿和风上衣 | 同 | 同 | 按模型 |
| Ittica | 洋红双马尾、橙内层、双角、白粉裙 | 同，带尾巴 | 同 | 按模型 |
| Po-M | 银色长直发+橙内层、蓝眼、白绿紧身维护壳 | 同 | 同，发色偏浅 | 按模型 |
| Jingoro | 白色爆炸头、护目镜、白胡子 | 浅色短发+护目镜 | 白色爆炸头 | 取模型的爆炸头 |
| D'Annunzio | 光头深肤、金耳环、项链、橄榄背心 | 同 | 同 | 按模型 |

只有 Yokky 的发色和 Jingoro 的发型是两版立绘真正冲突的地方，模型分别站在了不同一边。新立绘必须以模型为准，否则换上去会和 3D 模型对不上。

## 模型里的“两套衣服”是什么

这不是两个可切换的皮肤，而是两类不同的东西，导出时必须分清楚。

**Toni：真的有两套完整模型。**

- `PC002_00/pc002_00`：队伍版。白泡泡袖衬衫、橙胸衣、橙格裙、过膝袜。`charaModel.json` 里 `PC002` 对应 `PC002_00`。
- `PC002_01/pc002_01`：NPC 版。破旧橄榄色脏污罩衫/破布裙，没有格裙和胸衣，身上有大量污渍。`charaModel.json` 里单列为 `NC002`，`character.json` 里同样叫“トニ / 托妮”，但全部战斗数值为 0，是剧情里的临时 NPC 形态。
- 两套根节点在 bundle 里都是 active，所以直接全量导入会把罩衫、衬衫、胸衣、格裙全叠在一起，看起来像“叠了两套衣服”。实际这两套不是同一套衣服的两个版本，NPC 版根本没有内层服装。

**Yokky：只有一套，另一个是配件网格。**

- 只有 `PC001_00` 一个根节点。
- `cothes00` 是身体+背心+牛仔裤，内部按子网格分皮肤和衣服两种材质。
- `cothes00_k` 是腰带、绿镜片仪表和背后的工具，属于配件，不是第二套衣服。

其余 8 人都只有一个 `PCxxx_00` 根节点，不存在双模型。

## 通用提示词骨架

先拼风格段，再拼角色段，最后拼构图段。风格段只改渲染，不改任何特征词。

**风格 A：二游赛璐璐（小尺寸最清楚）**

```text
clean modern anime game illustration, crisp line art, soft cel shading, two-tone shadows, restrained highlights, slightly desaturated post-apocalyptic palette, subtle fabric wear
```

**风格 B：废土厚涂（气氛最好）**

```text
gritty painterly illustration, visible brushwork, realistic proportions, dusty earth palette, strong rim light, worn leather and scratched metal, muted contrast
```

**构图段（所有角色通用）**

```text
full-body character portrait, head to toe, standing, centered, facing the viewer, arms relaxed at the sides, neutral calm expression, plain dark grey background, head at the upper third, no weapon or prop covering the body
```

**通用负向**

```text
lowres, bad anatomy, deformed hands, extra fingers, extra limbs, text, watermark, signature, logo, blurry, oversaturated, plastic skin
```

## 角色卡

每张卡里的特征都是“不可变项”。要换画风只改风格段，不要改这些词。

### 1. Talis（pc000）

特征锁：深红刺状短发、两侧铲青、琥珀色眼、左眼下细疤、绿色小耳钉、黑色高领披风、红色无袖背心+黑色 X 型胸带、左肘以下外露机械义手、深色战术裤+橙色护膝。

```text
Talis, male, mid-20s, athletic build; crimson spiky hair with shaved undercut sides and a long swept-back top; sharp amber eyes; thin scar under his left eye; small green stud earrings; black high-collar cape over the shoulders; sleeveless red vest with black X-shaped chest harness; left arm replaced by an exposed gunmetal mechanical prosthetic from the elbow down, pistons and cables visible; dark tactical pants with orange armored knee pads.
```

负向追加：`female, blonde hair, blue eyes, helmet, two mechanical arms, white outfit`

### 2. Yokky（pc001）

特征锁：薄荷绿乱短发、青绿眼、晒黑的皮肤、额头上推起的黄铜护目镜、蓝色无袖工装背心+背带、宽松蓝工装裤、圆形绿镜片工具腰带、背后的机械爪。

```text
Yokky, male, late teens, lean; messy mint-green short hair; teal eyes; sun-tanned skin with faint freckles; brass goggles pushed up on his forehead; sleeveless blue utility vest over a dark navy undershirt; oversized baggy blue cargo pants; heavy leather tool belt with round green-lensed gauges; large mechanical salvage claw strapped to his back; small tattoo on the side of his neck; fingerless gloves.
```

负向追加：`blonde hair, blue beret, female, clean new clothes`

备注：Reborn 立绘把头发改成了金色并加了贝雷帽，模型和織田non 版都是绿发，新图不要跟 Reborn 那一版。腰带和背后的机械爪是独立配件网格，画胸像时可以不画，但不能把它当成第二套衣服。

### 3. Toni（pc002）

特征锁：栗棕齐刘海长波波头、蓝色眼（Reborn 版；織田non 版为绿色）、白泡泡袖衬衫+深色领结、橙色前胸片、深棕绑带束腰、棕色皮质腰挂、橙格百褶短裙、完整深色过膝袜+橙色方块装饰+橙色侧缝、袜口深色绑带/护膝（绿色小灯）、棕色绑带高跟鞋、皮护腕。

```text
Toni, female, early 20s; chestnut-brown blunt bob with straight bangs; calm blue eyes; fair skin with light dirt smudges; white puff-sleeve blouse with a dark ribbon bow at the collar and a large orange front panel over the chest; dark brown leather laced underbust corset at the waist; brown leather utility harness and belt; orange tartan pleated mini skirt; intact dark thigh-high stockings with orange rectangular panels on the outer thighs and a thin orange seam down the side; dark thigh strap / knee brace with small green indicator lights at the top of each stocking; brown ankle-strap heels; leather wrist cuffs.
```

负向追加：`olive shirt, green jacket, blonde hair, twin tails, brown eyes, torn stockings, ripped tights, holes in stockings, full armor, helmet`

备注：袜子是完整的，橙色部分是装饰块和侧缝，不是破洞。侧视图和背视图能确认这一点；早期提示词里写了 torn，才被画成破洞。

备注：队伍版 `PC002_00` 就是白衬衫+橙胸衣+橙格裙，和两版立绘的服装结构一致，不存在“橄榄色上衣”。之前看到的橄榄色外套来自 `PC002_01`（NC002 剧情 NPC），不要混进队伍立绘。

### 4. Dylan（pc003）

特征锁：沙金刺状短发、金色眼、短山羊胡、晒黑肌肉体型、裸上身+黑色战术胸带、骨牙项链、黄黑条纹工装裤、骷髅护膝、腰侧铁链。

```text
Dylan, male, 30s, muscular; short sandy-blond spiky hair; sharp gold eyes; short goatee; scarred bare torso with black tactical chest harness and a necklace of small skulls; yellow-and-black striped cargo pants; skull-shaped knee guard; fingerless gloves; heavy chain hanging from his belt.
```

负向追加：`shirt, full armor, helmet, clean skin, blue eyes`

### 5. Maria（pc004）

特征锁：深紫高马尾+蓝丝带、角状发饰、紫眼、苍白皮肤、紫色短披肩+粉色花瓣纹、黑色束身胸衣+银扣、紫色蕾丝纹紧身裤、装甲过膝靴、单前臂机械护手。

```text
Maria, female, mid-20s; deep violet hair in a high ponytail with a blue ribbon and horn-like hair ornaments; violet eyes; pale skin; purple cropped jacket with pink petal motifs over a black corset with a silver clasp; purple lace-patterned leggings; armored thigh-high boots; one forearm encased in a dark mechanical gauntlet.
```

负向追加：`black hair, red eyes, school uniform, nun habit`

### 6. Misaki（pc005）

特征锁：深蓝长发+浅蓝挑染、侧编发、细框眼镜、灰蓝眼、白衬衫外青绿和风马甲、深色腰带、开衩长裙、装甲长靴。

```text
Misaki, female, late 20s; long navy-blue hair with a pale blue streak and a side braid; thin rectangular glasses; cool grey-blue eyes; white collared shirt under a teal-green kimono-style vest; dark obi sash; long patterned skirt with a high slit; armored knee-high boots; fingerless gloves.
```

负向追加：`short hair, pink kimono, miko outfit, blue eyes`

### 7. Ittica（pc006）

特征锁：洋红双马尾+橙色内层、两根弯角、红眼、苍白皮肤、白粉哥特裙+大蝴蝶结、粉白条纹过膝袜、厚底鞋、细长恶魔尾。

```text
Ittica, female, late teens; magenta twin-tails with orange inner streaks reaching her waist; two curved dark horns; red eyes; pale skin; white gothic dress with pink trim and a large ribbon bow at the waist; pink-and-white striped thigh-high stockings; platform shoes; a slender demon tail.
```

负向追加：`blonde hair, short hair, no horns, school uniform`

### 8. Po-M（pc009）

特征锁：银色长直发+齐刘海（发长过胸）、橙色内层（后颈最明显）、蓝眼、白绿薄壳维护层（薄荷前片+白侧片+炭灰细缝，贴体包覆机械躯体）、灰色高领环+两个圆钉、两枚白色椭圆胸垫、中央拉链缝、大腿外侧同心圆关节环、圆膝壳、胫前缝、靴口炭灰铆钉带、白色长靴+深色鞋头、银色大耳罩+细麦克风、太阳穴接口。

```text
Po-M, female, early 20s, artificial humanoid android; long straight silver hair with blunt bangs reaching mid-back, warm orange underlayer strongest at the nape and inner strands; calm teal-blue eyes; pale synthetic skin with a slight gray tint; large silver over-ear headset with rounded ear cups, dark inner rings and a thin boom microphone crossing under the chin; high gray collar ring with two round studs. Her body is covered by a thin, body-hugging white-and-mint maintenance shell over a mechanical frame: mint-green front torso panel, white side and limb panels, fine charcoal seam grooves, a thin central zipper seam from collar to crotch, two small white oval chest pads; the shell is smooth and thin, with fine grooves rather than raised armor plates. High-cut hip line; two concentric circular joint rings on the outer side of each thigh; rounded white knee caps with a subtle seam; a thin front seam down each shin; a narrow dark riveted band at the top of each white knee-high boot; boots with dark toe caps; small mechanical ports at her temples.
```

负向追加：`short bob, brown hair, tan skin, green skin, long hair in brown, casual clothes, glasses, thick armor plates, raised plate edges, shoulder pads, armor greaves, ordinary cloth`

备注：Po-M 是人造人形机器人。外面那层白绿壳不是普通紧身衣，而是贴体的维护壳/仿生外皮：躯干是薄荷前片+白侧片，四肢是白色薄壳，接缝和关节环是炭灰色细线。允许有面板接缝和关节环，但不能画成重型板甲；一加厚就会变成机器人装甲，失掉“紧身维护壳”的味道。

### 9. Jingoro（pc010）

特征锁：白色爆炸头、额头推起的黄铜护目镜、白胡子、深晒痕皮肤、棕色皮风衣+羊毛领、工具腰带、皮手套、旧靴。

```text
Jingoro, male, 60s; voluminous white afro; round brass goggles pushed up on his forehead; short white beard; deeply weathered tan skin; brown leather duster with a sheepskin collar; heavy utility belt with pouches; fingerless gloves; worn boots.
```

负向追加：`young man, black hair, helmet, clean suit, shaved head`

备注：織田non 版是浅色短发，Reborn 版和模型都是白色爆炸头，取爆炸头。

### 10. D'Annunzio（pc011）

特征锁：光头、深肤色、浓眉、金圈耳环、皮绳圆坠项链、橄榄绿罗纹背心、深色工装裤+护膝、粗壮手臂。

```text
D'Annunzio, male, 50s, dark-skinned and heavily muscular; bald head; thick eyebrows; gold hoop earring; leather cord necklace with a round pendant; olive-green ribbed tank top; dark cargo pants with knee pads; thick wrists and scarred arms.
```

负向追加：`hair, pale skin, slim build, armor, helmet`

## 试画记录

Toni 和 Po-M 已各出一版，用来验证提示词能不能锁住模型特征：

- `docs\characters\preview\toni_v3.png`：二游赛璐璐，蓝眼、橙色前胸片、深棕绑带束腰、完整过膝袜+橙色装饰块+袜口绑带。前两版把袜子画成破洞，已修正。
- `docs\characters\preview\pom_v5.png`：长银发+橙色内层、大耳机+麦克风、白绿薄壳，细缝+大腿关节环+靴口铆钉带。v4 把维护壳画成厚装甲，已否决。
- `docs\characters\preview\toni_compare.png` / `pom_compare.png`：左模型、中官方立绘、右新图，三栏同高对照。

## 验收

1. 缩到 200 px 高，仍能认出：剪影、发色+头部标志物（护目镜/角/贝雷帽/丝带）、一件标志配件（机械义手/胸带/大蝴蝶结/耳机）。
2. 把新图和 `pcXXX_front.jpg` 并排，脸型、发际线、眼距、下颌线不能明显变形。
3. 把新图和 `portraits_reborn.jpg` 并排，服装色块分布必须一致；允许画风不同，不允许换衣服。
4. 把新图和 `portraits_odanon.jpg` 并排，只能出现画风差异；若出现发色、发型、配件差异，说明模型锚点被提示词带偏了。
