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
- `pom_screenshots.jpg`：Po-M 20 张原始截图拼图，1–20 格对应部位见第 8 节表格。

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
| Po-M | 前银后橙两段发、蓝眼、白绿紧身薄护甲、椭圆膝盖 | 同 | 同，发色偏浅、膝甲盾形 | 按模型/織田non，膝盖取椭圆 |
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

**20 张截图的部位索引**

对应 `docs\characters\refs\pom_screenshots.jpg` 的 1–20 格（源文件 `out\charref\attachments_sheet.jpg`）。

| 编号 | 截图内容 | 能确认的点 |
|---|---|---|
| 1 | 全身正面 | 整体比例、前银后橙发色、正面色块 |
| 2 | 头发侧视（一侧） | 银前短发、橙后长发、鬓发 |
| 3 | 头发顶视（单独 hair） | 发旋在头顶中央、银冠/橙后分区 |
| 4 | 头发侧视（另一侧） | 前银后橙、橙色侧发框脸 |
| 5 | face00 正面 | 脸型、眼型、眉鼻唇；眼睛黑是 Alpha 未接 |
| 6 | face00 侧面 | 鼻梁、下颌、耳廓 |
| 7 | face00 另一侧面 | 与另一侧对称，确认脸型 |
| 8 | 手臂外侧/背面 | 黑手套、白前臂/上臂壳、黑肘关节 |
| 9 | 手臂另一角度 | 腕/肘接缝、黑手套 |
| 10 | 上臂外侧 | 深灰菱形臂章+浅色椭圆中心 |
| 11 | 手臂内侧/底面 | 黑六角肘关节、上下臂壳分件 |
| 12 | 背部躯干 | 炭灰背板、白肩甲、后颈圆口、黑腰带、薄荷臀板 |
| 13 | 背部腰胯/腿 | 薄荷臀板灰三角、大腿双环、膝后黑垫、靴跟 |
| 14 | 全身侧视（一侧） | 胸腰臀比例、发长、背板厚度 |
| 15 | 全身正面 T-pose | 整体比例、服装正面 |
| 16 | 全身侧视（另一侧） | 侧面接缝、左右对称 |
| 17 | 鞋底 | 墨绿鞋底、灰色圆环/椭圆纹、鞋跟 |
| 18 | 后发 | 后视全橙、发长到腰、发尾分层 |
| 19 | 顶视全身 | 发旋、深灰头带、肩甲、臂章、胸垫 |
| 20 | 全身正面近景 | 脸部、眼睛黑、整体色块 |

特征锁：人类少女感优先+少量人造人特征；头发沿发旋—两肩连线前后分色：前半银、后半橙，分界线经过发旋且正面可见（不是整头顶全银）；白巩膜青瞳、柔和中性脸；耳挂式银耳机无头带+细麦克风；灰白高领环双钉；薄荷前片+炭灰侧背+白肩/胯/四肢紧身薄护甲；双白胸垫；肘部凹圈黑色肌肉状连接件（非 BJD 球）；膝前突出椭圆球面护盖、不露关节（非盾形）；大腿圆形维修口盖（非画环）；炭灰手套；上臂菱形板；膝后机械铰链；白短靴（靴形/长度按 v10）靴身与膝/小腿/大腿白甲同色（冷白，非乳白），炭灰铆钉踝带+炭灰后跟+深灰绿底浅灰圆垫；无尾巴。

```text
Po-M, female, early 20s, a human-looking young woman with only a few subtle android modifications; her silhouette and body read as an ordinary human girl in a tight, form-fitting armored suit, not an android pretending to be human and not a mechanical armored robot; slender, long-legged proportions with a full bust and narrow waist; pale synthetic skin with a slight porcelain-gray tint; narrow, soft teal-blue eyes with white sclera, cyan iris and a dark upper lash line, calm, gentle, slightly soft neutral expression with relaxed brows and a relaxed mouth, not glaring and not stern; two-block two-tone hair, divided by a clean line running through the crown whorl and across to both shoulders: the entire front half is silver, a chin-length blunt bob with straight bangs and silver sideburns that stop at the jaw, plus two longer silver boundary locks at the silver-orange divide, thicker than the orange back locks and falling to the collarbone; the entire back half is warm orange, falling as a straight curtain to the waist; orange locks from the back half frame the face and fall forward over the shoulders; the crown whorl sits at the very top of the crown, slightly forward of the highest point, exactly on the color boundary, and is clearly visible from the front and the top: the silver front section ends at the whorl, and the orange rear section begins immediately behind the whorl, leaving a visible orange crown patch behind the bangs and a clean arc-shaped silver-to-orange boundary at the crown; the top of the head is not all silver; clean split, not a gradient or ombre. Large matte-silver ear-mounted headset cups attached directly over the ears, dark gray inner rings, no headband and no overhead support; a thin pale-gray boom microphone crossing under the chin; small mechanical ports at the temples. Off-white high collar ring with two small round studs; a thin central zipper seam running from the collar to the crotch, with two short white tabs below the collar. Thin, body-hugging hard-shell armor, smooth and molded like a second skin rather than fabric: mint-green front torso panel, dark charcoal side and back under-suit, white shoulder yoke, white hip and limb shell panels; fine flush charcoal seam grooves, not raised plates or thick armor. Two small white oval chest pads with thin charcoal outlines; high-cut hip line; the white hip shell is flush to the body, with no protruding side plates or skirt-like armor. The back has a large charcoal panel, white shoulder yoke with triangular seam details, a small circular port at the nape, and a black lower-back band; no tail and no rear panel protruding at the hips. White upper-arm and forearm shells; a dark gray diamond-shaped panel with a pale oval center on each upper arm; at the elbow, a recessed black flexible connector ring that mimics the shape of the elbow muscle sits between the upper-arm and forearm shells, with no ball joint; dark oval elbow pads around the connector on the back; charcoal segmented gloves with white wrist cuffs. Two circular maintenance access covers on the outer side of each thigh, flush metal caps with concentric engraved rings, not painted rings or tattoos; a thin vertical seam down the front of each thigh; the front knee is covered by a large, smooth, protruding egg-shaped oval dome, with a short vertical center seam; the joint is not exposed; it is protective armor, not a metal hinge, not a shield-shaped plate and not a ball-jointed doll knee; a dark mechanical hinge gap is visible only at the side and back of the knee; a thin Y-shaped seam down each shin; white short armored boots matching the thigh armor exactly, keeping the v10 boot silhouette: a dark charcoal cuff band with rivets sitting at the lower calf just above the ankle; an off-white shaft and rounded toe in the same cool white as the thigh shell, not cream or ivory; a charcoal heel counter at the back; a deep desaturated green-gray outsole with pale-gray circular tread pads at the ball and heel and diagonal slash lines; not pure cream, not all-black, not knee-high. The overall read is a girl with a few android features, not a non-human robot; only the recessed elbow connectors, metal knee plates and thigh maintenance covers reveal that she is artificial.
```

负向追加：`tail, green tail, animal tail, tail-like armor, rear panel, protruding rear panel, mint seat panel visible from the front, hip skirt, protruding hip armor, side skirt plates, headband, overhead headphone band, headphone support arch, ball-jointed doll, BJD ball joints, doll knees, exposed knee joint, exposed knee hinge, robot knee, shield-shaped knee plate, angular knee plate, painted thigh rings, thigh tattoos, gradient hair, ombre hair, orange underlayer, long silver side locks, silver hair past the jaw, silver face-framing long strands, silver back hair, all-silver hair, single-length silver hair, chin-length hair, brown hair, tan skin, green skin, black sclera, solid black eyes, empty black eye sockets, angry expression, glaring, sharp frown, stern face, cold glare, sharp eyes, casual clothes, glasses, plain white bodysuit, fabric bodysuit, cloth catsuit, wrinkled fabric, soft cloth folds, loose clothing, white back panel, bare hands, skin-colored hands, thick armor plates, raised plate edges, shoulder pads, armor greaves, short ankle boots, ankle-height boots, black boots, all-black boots, black ankle cuff, plain white boots without panel lines, boots ending at the ankle, exposed cables, mecha limbs, robot chassis, fully mechanical arms, fully mechanical legs, segmented armor limbs, ordinary cloth`

备注：Po-M 的读法是“有少量人造人特征的少女”，不是“人造人装成人类”，也不是“机械装甲人”。她的身体、比例和轮廓先读作普通人类少女，只有肘、膝、大腿维修口这几处露出非人结构。头发按“发旋—两肩连线”前后切成两半：前半全银（齐刘海、银鬓、银冠），后半全橙（长直到腰，橙色侧发从后半垂到肩前），不是银发+橙内层，也不是渐变。肘部不是 BJD 球关节，而是上臂壳和前臂壳之间凹下去一圈的黑色柔性连接件，形状模仿肘部肌肉/肌腱。膝部正面不裸露关节，是一块突出的椭圆球面护盖，带短竖缝；模型和織田non 版都是这个椭圆球面，Reborn 版画成盾形膝甲，是版本差异，不取盾形。大腿外侧的圆环是齐平的金属维修接口盖，盖面有同心圆刻线，不是画在腿上的装饰环或纹身。耳机是耳挂式，直接吸附在耳朵两侧，没有头顶头带或支架。发旋处的分界必须可见：前半银只到发旋，后半橙从发旋后方开始，顶视和正面能看到橙色后冠以及银/橙分界线，不能整头顶全银；发旋本身要在头顶最高点稍前，不能偏低到银橙分界下方。靴子是按 v10 的短靴轮廓：顶口炭灰铆钉带在小腿下段，白靴筒包到脚，白筒外侧近踝处有浅灰大圆弧线纹，脚踝只有一条窄炭灰带，鞋头白、后跟炭灰、墨绿鞋底带浅灰圆垫和斜刻线；不是长筒靴、不是全黑靴、不是无花纹白靴。膝盖、小腿、靴筒的白必须是和大腿白甲完全相同的冷白，不能比大腿更乳白、更黄或更暗；v19 按大腿色值把这四处统一。背部虽然有薄荷绿臀板，但正面立绘不能把它画出来，不能出现绿色尾巴或从胯后伸出的装甲片；整体无尾巴。

备注：Blender 里眼睛发黑不是模型特征，是 `face00` 第二个材质槽的 Alpha 没接；实际是白巩膜+青虹膜+深色上眼线。画图不要照抄黑眼，也不要画成纯黑眼窝。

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
- `docs\characters\preview\pom_v6.png`：按“BJD 球形关节+紧身薄护甲”提示词试画；肘膝球关节、薄荷前片、炭灰侧背、白四肢壳、橙后发。v6 脸偏凶、后发偏长，下一版收表情和发长。
- `docs\characters\preview\pom_v8.png`：按“人类少女+少量人造人特征”重画；无尾巴、无头顶耳机带、大腿维修口盖、肘部凹圈连接件。v8 膝前画成裸露的金属铰链，不对；v9 改为突出的椭圆球面护盖，并按“发旋—两肩连线”前后分色重写头发。
- `docs\characters\preview\pom_v9.png`：椭圆膝盖正确，发色前后分区也出来了；但前银部分多出两缕到胸口的银色长侧发，模型是齐下颌短鲍伯。v10 收紧“银前发只到下颌、不留银色长侧发”。
- `docs\characters\preview\pom_v10.png`：银前短鲍伯只到下颌，后橙长发到腰；膝前是突出椭圆球面护盖，关节不裸露；靴形与踝带作为后续基础。
- `docs\characters\preview\pom_v20.png`：v18/v19 上色时把绿色裆部误刷成灰块，废弃；v21 又在裆部下方大腿内侧压出黑块，也废弃。v20 只对低饱和亮部上色并避开裆部，膝、小腿、靴筒与大腿同为冷白；用户认为整体已完美。
- `docs\characters\preview\pom_v24.png`：以 v20 为底，只把发旋抬高到头顶最高点稍前，橙色后冠略收；v24 的耳上过渡和分界线仍不对，未采用。
- `docs\characters\preview\pom_v45.png`：v25 模板的最终收尾。发旋在头顶最高点稍前；橙色后冠从发旋向右侧展开，左下颌保留橙色细条；银/橙分界处两串更长的银白侧发比橙发更厚、垂到锁骨；头顶左侧不露橙边。身体、腿白、靴形和裆部阴影沿用 v20。
- `docs\characters\preview\toni_compare.png` / `pom_compare.png`：左模型、中官方立绘、右新图，三栏同高对照。
- 2026-12-02：按 20 张截图重校 Po-M 提示词，补前银后橙分区、白巩膜青瞳、耳挂耳机、上臂菱形臂章、黑色肘部连接件、炭灰手套、炭灰背板、薄荷臀板、膝后机械铰链、墨绿鞋底等；护甲改为“紧身薄护甲”而不是布料紧身衣；未重出试画。
- 2026-12-02：v6 被驳回：绿色尾巴、BJD 球形关节、头顶耳机带都不对。改为“人类少女+少量人造人特征”：肘部是凹圈黑色肌肉状连接件，膝前是金属膝板，大腿圆环是维修口盖，耳机耳挂无头带，无尾巴。

## 验收

1. 缩到 200 px 高，仍能认出：剪影、发色+头部标志物（护目镜/角/贝雷帽/丝带）、一件标志配件（机械义手/胸带/大蝴蝶结/耳机）。
2. 把新图和 `pcXXX_front.jpg` 并排，脸型、发际线、眼距、下颌线不能明显变形。
3. 把新图和 `portraits_reborn.jpg` 并排，服装色块分布必须一致；允许画风不同，不允许换衣服。
4. 把新图和 `portraits_odanon.jpg` 并排，只能出现画风差异；若出现发色、发型、配件差异，说明模型锚点被提示词带偏了。
