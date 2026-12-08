using System;
using System.Collections.Generic;

namespace MMXR.Combat
{
    internal enum BulletKind
    {
        /// <summary>照常全队互保。</summary>
        Normal,
        /// <summary>根本不标可迎击。</summary>
        Deny,
        /// <summary>只有被瞄准的那台车自己拦，队友不补位。（当前无条目使用，大弾已改为全队互保）</summary>
        SelfOnly
    }

    /// <summary>
    /// 敌弹分类表：effect_id -> 拦截口径。生成自 masterdata/enemyAct.json（462 条唯一效果编号，
    /// 生成器 out/_scratch/gen_bullet_class.py，校验器 out/_scratch/verify_bullet_table.py）。
    ///
    /// 每条都归在一条明确判据下，逐条列出并附招式名：
    ///   SmallBullet 弾型「小弾」或大弾桶内机铳 31 条 —— 没有可打的截面
    ///   Beam        属性 BEAM，或大弾桶内名字明写光束 43 条 —— 光束没有实体弹体
    ///   NoBody      弾型「非実体弾」，或大弾桶内喷吐类 105 条 —— 无实体投掷物
    ///   NonAttack   变身 / 无人机 / 迎击动作 / 体当たり 11 条 —— 不产生飞行弹体
    ///   Variant     同招变体共用一个 effect_id 2 条 —— 弹型字段随变体分裂
    ///   Ambiguous   弾型自相打架且不属已知变体 0 条 —— 保守排除
    ///   LargeShell  弾型「大弾」、《原版标了可迎击》的实体炮弹 3 条 —— 照常全队互保
    ///   LargeShellExtra  弾型「大弾」且是实体炮弹、《原版没标可迎击》137 条 —— 拒拦
    ///
    /// 拦截范围按原版口径：只有 enemyAct 里 _interceptable=1 的招式可被迎击，其余实体炮弹不拦。
    /// 反向（=0）此前不作排除依据（那会等于照抄白名单），但 2026-12-09 用户决定整体退回原版范围。
    ///
    /// 判据优先级（证据强度从高到低）：L0 弹体行为类 > L1 弾型字段 > L2 属性字段
    ///   > L3 名字级 / 人工名单 > L4 冲突兜底。执行顺序与证据强度不同：L3 必须前置才能覆盖字段误标。
    /// 完整说明见 docs/intercept-bullet-criteria.md。
    ///
    /// 判据来源：敌弹 gameObject.name 冒号前那一段就是 effect_id。
    /// </summary>
    internal static class BulletClassTable
    {
        internal enum Reason
        {
            SmallBullet,
            Beam,
            NoBody,
            NonAttack,
            Variant,
            Ambiguous,
            LargeShell,
            LargeShellExtra
        }

        private static readonly Dictionary<string, Reason> Map =
            new Dictionary<string, Reason>(StringComparer.Ordinal)
        {
            // ── 小弾：没有可打的截面 ─────────────────────────────────────────
            { "EZ049_00_GUN", Reason.SmallBullet }, // カニガンバルカン
            { "EZ057_00_GUN", Reason.SmallBullet }, // ガンタワーバルカン
            { "EZ057_00_GUN_GUN2", Reason.SmallBullet }, // ガンタワーバルカン・機銃2
            { "EZ131_00_GUN", Reason.SmallBullet }, // なんたいキャノンバルカン
            { "EZ143_00_GUN", Reason.SmallBullet }, // ていさつＵＦＯバルカン
            { "EZ155_00_GUN", Reason.SmallBullet }, // パトロールバチバルカン
            { "EZ166_00_FUSILLADE", Reason.SmallBullet }, // デストレーラー乱射
            { "EZ166_00_FUSILLADE_GUN", Reason.SmallBullet }, // デストレーラー乱射・マシンガン
            { "EZ166_00_GUN", Reason.SmallBullet }, // デストレーラーバルカン
            { "EZ315_00_GUN", Reason.SmallBullet }, // アホドナルドバルカン機銃
            { "EZ315_00_GUN_GUN2", Reason.SmallBullet }, // アホドナルドバルカン機銃・機銃2
            { "EZ522_00_FUSILLADE_GUN", Reason.SmallBullet }, // デスデリバラー全門発射・バルカン
            { "EZ522_00_GUN", Reason.SmallBullet }, // デスデリバラーバルカン
            { "EZ523_00_GUN", Reason.SmallBullet }, // ガンタウロスバルカン
            { "EZ532_00_GUN", Reason.SmallBullet }, // クラスタクィーンバルカン
            { "EZ539_00_GUN", Reason.SmallBullet }, // ゲヘナウォーカー機銃
            { "EZ807_00_GUN", Reason.SmallBullet }, // ダイダロスバルカン
            { "EZ807_00_GUN_INTERCEPT", Reason.SmallBullet }, // ダイダロス機銃迎撃
            { "EZ809_00_GUN", Reason.SmallBullet }, // ホバリング・ノラバルカン
            { "EZ812_00_FUSILLADE_GUN1", Reason.SmallBullet }, // ロンメルゴーストキャノンラッシュ・機銃1
            { "EZ812_00_FUSILLADE_GUN2", Reason.SmallBullet }, // ロンメルゴーストキャノンラッシュ・機銃2
            { "EZ812_00_GUN", Reason.SmallBullet }, // ロンメルゴーストバルカン
            { "EZ812_00_GUN_GUN2", Reason.SmallBullet }, // ロンメルゴーストバルカン・バルカン2
            { "EZ812_00_GUN_GUN3", Reason.SmallBullet }, // ロンメルゴーストバルカン・バルカン3
            { "EZ812_00_SIDEGUN", Reason.SmallBullet }, // ロンメルゴースト機銃
            { "EZ813_00_GUN", Reason.SmallBullet }, // ヨージンボーグバルカン
            { "EZ841_00_GUN", Reason.SmallBullet }, // パトロールタンクバルカン
            { "機銃、常に足元に砂煙をまとってる", Reason.SmallBullet }, // バルカン(ダイダロス)
            { "機銃中", Reason.SmallBullet }, // 機銃中
            { "機銃大", Reason.SmallBullet }, // 機銃大
            { "機銃小", Reason.SmallBullet }, // 機銃小

            // ── BEAM：光束没有实体弹体 ───────────────────────────────────────
            { "EZ007_00_BEAM", Reason.Beam }, // 仏滅戦車合掌ビーム
            { "EZ143_00_BEAM", Reason.Beam }, // ていさつＵＦＯ全方向ビーム
            { "EZ155_00_LASER", Reason.Beam }, // パトロールバチレーザー
            { "EZ289_00_BEAM", Reason.Beam }, // レーザービートルビーム
            { "EZ335_00_LASER", Reason.Beam }, // 火星クラゲ3連レーザー
            { "EZ523_00_BEAM", Reason.Beam }, // ガンタウロスビーム
            { "EZ525_00_BEAM", Reason.Beam }, // 巡航サイゴンビーム
            { "EZ526_00_BEAM", Reason.Beam }, // ザムザ背中ビーム
            { "EZ526_00_CURVEDBEAM", Reason.Beam }, // ザムザ湾曲ビーム
            { "EZ532_00_BEAM", Reason.Beam }, // クラスタクィーンビーム
            { "EZ532_00_DIVEBEAM", Reason.Beam }, // クラスタクィーンビーム地中版
            { "EZ535_00_BEAM", Reason.Beam }, // 甲羅ドーラビーム
            { "EZ535_00_HADOU", Reason.Beam }, // 甲羅ドーラ波動砲
            { "EZ541_00_BEAM", Reason.Beam }, // グリフトロビーム
            { "EZ541_00_HADOU", Reason.Beam }, // グリフトロ波動砲
            { "EZ541_00_HYPERBEAM", Reason.Beam }, // グリフトロ破壊光線
            { "EZ542_00_BEAM", Reason.Beam }, // マングロネル花からビーム
            { "EZ551_00_BEAM", Reason.Beam }, // 流星カミカゼわっかビーム
            { "EZ702_00_FORM2_BEAM", Reason.Beam }, // カタストロプス（第２形態）フレキシブル四速ビーム砲
            { "EZ702_00_FORM3_PARTICLEGUN", Reason.Beam }, // カタストロプス（第３形態）超荷電粒子砲
            { "EZ702_00_FORM4_FUSILLADE_BEAM", Reason.Beam }, // カタストロプス（第４形態）全門発射・フレキシブル四速ビーム砲
            { "EZ702_00_FORM4_LASER", Reason.Beam }, // カタストロプス（第４形態）レーザー砲アーム
            { "EZ702_00_FORM4_LASER_L", Reason.Beam }, // カタストロプス（第４形態）レーザー砲アーム・左
            { "EZ702_00_FORM4_PARTICLEGUN", Reason.Beam }, // カタストロプス（第４形態）超荷電粒子砲
            { "EZ704_00_LASER", Reason.Beam }, // 補給基地ボス（本体）レーザー
            { "EZ705_00_BEAM", Reason.Beam }, // Z5砲台ボスLビーム
            { "EZ707_00_BEAM", Reason.Beam }, // ザッパースタチューレーザーカッター
            { "EZ709_00_BEAM", Reason.Beam }, // ジャック・ザッパービーム
            { "EZ710_00_BEAM", Reason.Beam }, // ザッパー・イェーガーダブルビーム
            { "EZ710_00_PLAZMA", Reason.Beam }, // ザッパー・イェーガープラズマ砲
            { "EZ710_00_RAILGUN", Reason.Beam }, // ザッパー・イェーガーレールガン
            { "EZ813_00_BEAM", Reason.Beam }, // ヨージンボーグビーム
            { "EZ813_00_FOOPBEAM", Reason.Beam }, // ヨージンボーグわっかビーム
            { "わっかビーム", Reason.Beam }, // わっかビーム
            { "ビーム中", Reason.Beam }, // ビーム中
            { "ビーム中、常時目が光る", Reason.Beam }, // ビーム中(甲羅ドーラ)
            { "ビーム大", Reason.Beam }, // ビーム大
            { "ビーム小", Reason.Beam }, // ビーム小
            { "全方向ビーム", Reason.Beam }, // 全方向ビーム
            { "多方向ビーム", Reason.Beam }, // 多方向ビーム（デスデリバラー）
            { "巨神兵ビーム", Reason.Beam }, // レーザーアーム
            { "波動砲", Reason.Beam }, // 波動砲
            { "波動砲、常時目が光る", Reason.Beam }, // 波動砲(甲羅ドーラ)

            // ── 非実体弾：墨汁 / 泡 / 花粉 / 溶解液 / ゲロ / 烟雾 / 喷吐 ──────────
            { "EZ007_00_FIRE", Reason.NoBody }, // 仏滅戦車火炎放射
            { "EZ007_00_OKYO", Reason.NoBody }, // 仏滅戦車御経攻撃
            { "EZ007_00_THUNDER", Reason.NoBody }, // 仏滅戦車電撃
            { "EZ013_00_CALL", Reason.NoBody }, // 巨大アリ触覚仲間呼び
            { "EZ013_00_FIRE", Reason.NoBody }, // 巨大アリ噴射
            { "EZ038_00_CALL", Reason.NoBody }, // うろつきポリタン仲間呼ぶ
            { "EZ038_00_FIRE", Reason.NoBody }, // うろつきポリタン噴射
            { "EZ038_00_RECOVERY", Reason.NoBody }, // うろつきポリタン回復
            { "EZ038_00_SUICIDE", Reason.NoBody }, // ?うろつきポリタン誘爆
            { "EZ044_00_FIRE", Reason.NoBody }, // エンジンカイマン噴射
            { "EZ044_00_FIRE_SMOKE", Reason.NoBody }, // エンジンカイマン噴射・排煙
            { "EZ046_00_THUNDER", Reason.NoBody }, // メカエイ電撃
            { "EZ049_00_BUBBLE", Reason.NoBody }, // カニガン泡吹き攻撃
            { "EZ055_00_SUICIDE", Reason.NoBody }, // カミカゼボム突撃自爆
            { "EZ057_00_FIRE", Reason.NoBody }, // ガンタワー火炎放射
            { "EZ067_00_CALL", Reason.NoBody }, // キャノンホッパー仲間呼び
            { "EZ079_00_CLING", Reason.NoBody }, // 殺人アメーバ吸いつく
            { "EZ079_00_PARALYSIS", Reason.NoBody }, // 殺人アメーバ溶解液
            { "EZ096_00_BARK", Reason.NoBody }, // 重機レックス吠える
            { "EZ100_00_PARTSREPAIR", Reason.NoBody }, // メカニコプターパーツ修理
            { "EZ100_00_RELOAD", Reason.NoBody }, // メカニコプター弾込め
            { "EZ100_00_REPAIR", Reason.NoBody }, // メカニコプター修理
            { "EZ100_00_THUNDER", Reason.NoBody }, // メカニコプター電撃
            { "EZ106A_00_FIRE", Reason.NoBody }, // スクラヴードゥー頭火の玉を出す
            { "EZ106B_00_FIRE", Reason.NoBody }, // スクラヴードゥー右腕火の玉を出す
            { "EZ106C_00_FIRE", Reason.NoBody }, // スクラヴードゥー左腕火の玉を出す
            { "EZ106_00_FIRE", Reason.NoBody }, // スクラヴードゥー火の玉を出す
            { "EZ155_00_CALL", Reason.NoBody }, // パトロールバチ8の字仲間呼び
            { "EZ160_00_CALL", Reason.NoBody }, // パラボラット仲間呼び
            { "EZ160_00_SOUNDWAVE", Reason.NoBody }, // パラボラット音波
            { "EZ166_00_FUSILLADE_SMOKE", Reason.NoBody }, // デストレーラー乱射・スモーク
            { "EZ166_00_MISSILE_SMOKE", Reason.NoBody }, // デストレーラー多弾ミサイル・スモーク
            { "EZ176_00_ICE", Reason.NoBody }, // ヘドラス噴射
            { "EZ180_00_FIRE", Reason.NoBody }, // ボムポポ噴射
            { "EZ180_00_SUICIDE", Reason.NoBody }, // ボムポポ誘爆
            { "EZ187_00_BITE", Reason.NoBody }, // ムカデロン吸血
            { "EZ195_00_CALL", Reason.NoBody }, // ごみあさり仲間呼び
            { "EZ195_00_FIRE", Reason.NoBody }, // ごみあさり炎吐き
            { "EZ200_00_FIRE", Reason.NoBody }, // ユムボマ火炎放射
            { "EZ200_00_LIGHT", Reason.NoBody }, // ユムボマサーチライト
            { "EZ243_00_FIRE", Reason.NoBody }, // ＡＴスナイパー噴射
            { "EZ257_00_FIRE", Reason.NoBody }, // 巡航サイゴン噴射
            { "EZ289_00_THUNDER", Reason.NoBody }, // レーザービートル電撃
            { "EZ295_00_FIRE", Reason.NoBody }, // 礫王ワニゲバ炎吐き
            { "EZ295_00_LIGHT", Reason.NoBody }, // 礫王ワニゲバ目からサーチライト
            { "EZ303_00_FIRE", Reason.NoBody }, // グィンチャック噴射
            { "EZ303_00_SOUNDWAVE", Reason.NoBody }, // グィンチャック音波
            { "EZ308_00_BODY_FIRE", Reason.NoBody }, // ショベルギドラ噴射
            { "EZ308_00_CHEAD_FIRE", Reason.NoBody }, // ショベルギドラ中頭炎吐き
            { "EZ308_00_LHEAD_FIRE", Reason.NoBody }, // ショベルギドラ左頭ガソリン吐く
            { "EZ308_00_RHEAD_FIRE", Reason.NoBody }, // ショベルギドラ右頭猛毒ガス吐く
            { "EZ315_00_TEISATSUKI", Reason.NoBody }, // アホドナルド無人偵察機発進
            { "EZ329_00_KIZUKANAI", Reason.NoBody }, // 軍艦サウルス気づかない
            { "EZ335_00_FIRE", Reason.NoBody }, // 火星クラゲ火炎放射
            { "EZ522_00_BEAM", Reason.NoBody }, // デスデリバラービームキャノン
            { "EZ523_00_EYE_BEAM", Reason.NoBody }, // ガンタウロス目玉レーザー
            { "EZ526_00_FIRE", Reason.NoBody }, // ザムザ口から噴射
            { "EZ526_00_ICE", Reason.NoBody }, // ザムザ冷凍ガス
            { "EZ526_00_PLAZMA", Reason.NoBody }, // ザムザプラズマ球
            { "EZ526_00_VIBRATION", Reason.NoBody }, // ザムザ超振動波
            { "EZ532_00_CALL", Reason.NoBody }, // クラスタクィーン仲間呼び
            { "EZ535_00_SHOCKWAVE", Reason.NoBody }, // 甲羅ドーラ衝撃波
            { "EZ536_00_FIRE", Reason.NoBody }, // エル・フエゴ火球
            { "EZ541_00_THUNDER", Reason.NoBody }, // グリフトロ電撃
            { "EZ541_00_THUNDER_BODY", Reason.NoBody }, // グリフトロ電撃・身体帯電
            { "EZ542_00_GERO", Reason.NoBody }, // マングロネルゲロ
            { "EZ544_00_THUNDER", Reason.NoBody }, // ダイナモンガー電撃
            { "EZ551_00_SUISIDE", Reason.NoBody }, // 流星カミカゼ大自爆
            { "EZ551_00_TYPHOON", Reason.NoBody }, // 流星カミカゼタイフーン
            { "EZ551_00_VOLCANO", Reason.NoBody }, // 流星カミカゼボルケーノ
            { "EZ708_00_BEAM", Reason.NoBody }, // マン・ザッパービーム
            { "EZ708_00_FIRE", Reason.NoBody }, // マン・ザッパー噴射
            { "EZ709_00_FIRE", Reason.NoBody }, // ジャック・ザッパー噴射
            { "EZ710_00_FIRE", Reason.NoBody }, // ザッパー・イェーガー噴射
            { "EZ807_00__BEACON", Reason.NoBody }, // ダイダロスビーコン鳴らす
            { "EZ813_00_SHOWER", Reason.NoBody }, // グィンチャックシャワー
            { "EZ820_00_KAFUN", Reason.NoBody }, // Dr.ラフレシア花粉触手
            { "EZ821_00_INK", Reason.NoBody }, // ブラスバンシーイカスミ
            { "EZ821_00_PANIC_SOUNDWAVE", Reason.NoBody }, // ブラスバンシー混乱音波
            { "EZ821_00_SOUNDWAVE", Reason.NoBody }, // ブラスバンシー音波
            { "EZ829_00_DIVEFIRE", Reason.NoBody }, // ダイコンデロガもぐるガス吐く
            { "EZ829_00_FIRE", Reason.NoBody }, // ダイコンデロガ噴射
            { "EZ829_00_RECOVERY", Reason.NoBody }, // ダイコンデロガ尻尾挿して栄養補給
            { "ガス中", Reason.NoBody }, // ガス噴射中
            { "ガス大", Reason.NoBody }, // ガス噴射大
            { "ガス大(カラバリ)", Reason.NoBody }, // 鼻噴射
            { "ガス小", Reason.NoBody }, // ガス噴射小
            { "ガス小(カラバリ)", Reason.NoBody }, // 口から噴射
            { "冷気中", Reason.NoBody }, // 冷凍噴射中
            { "冷気大", Reason.NoBody }, // 冷凍噴射大
            { "冷気小", Reason.NoBody }, // 冷凍噴射小
            { "溶解液中", Reason.NoBody }, // 溶解液噴射中
            { "溶解液大", Reason.NoBody }, // 溶解液噴射大
            { "溶解液小", Reason.NoBody }, // 溶解液噴射小
            { "火炎中", Reason.NoBody }, // 火炎噴射中
            { "火炎剣", Reason.NoBody }, // 火炎剣
            { "火炎大", Reason.NoBody }, // 火炎噴射大
            { "火炎小", Reason.NoBody }, // 火炎噴射小
            { "電撃中", Reason.NoBody }, // 電撃中
            { "電撃中、帯電", Reason.NoBody }, // 電撃中(帯電)
            { "電撃大", Reason.NoBody }, // 電撃大
            { "電撃小", Reason.NoBody }, // 電撃小
            { "音波中", Reason.NoBody }, // 音波中
            { "音波大", Reason.NoBody }, // 音波大
            { "音波小", Reason.NoBody }, // 音波小

            // ── 非攻击：变身、无人机、迎击动作、体当たり ──────────────────────────
            { "EZ100_00_INTERCEPT", Reason.NonAttack }, // メカニコプター迎撃
            { "EZ106A_00_TRANSFORM", Reason.NonAttack }, // スクラヴードゥー頭トランスフォーム
            { "EZ106B_00_TRANSFORM", Reason.NonAttack }, // スクラヴードゥー右腕トランスフォーム
            { "EZ106C_00_TRANSFORM", Reason.NonAttack }, // スクラヴードゥー左腕トランスフォーム
            { "EZ106_00_TRANSFORM", Reason.NonAttack }, // スクラヴードゥートランスフォーム
            { "EZ544_00_INTERCEPT", Reason.NonAttack }, // ダイナモンガー迎撃
            { "EZ702_00_FORM2_DRONE", Reason.NonAttack }, // カタストロプス（第２形態）ドローン射出
            { "EZ702_00_FORM2_TRANSFORM", Reason.NonAttack }, // カタストロプス第２形態から第３形態へ変形
            { "EZ702_00_FORM3_TRANSFORM", Reason.NonAttack }, // カタストロプス第３形態から第４形態へ変形
            { "EZ809_00_INTERCEPT", Reason.NonAttack }, // ホバリング・ノラ毛穴から迎撃
            { "なし", Reason.NonAttack }, // 仲間呼び(パラボラット)

            // ── 同招变体：基础招式与附带效果变体共用一枚弹体 ────────────────────
            { "EZ131_00_INK", Reason.Variant }, // なんたいキャノンタコスミ
            { "EZ532_00_BARK", Reason.Variant }, // クラスタクィーン吠える

            // ── 大弾：原版就认可能迎击的实体炮弹，照常全队互保 ───────────────────
            { "EZ295_00_NAPALM", Reason.LargeShell }, // 礫王ワニゲバしっぽナパーム弾
            { "EZ523_00_CANNON", Reason.LargeShell }, // ガンタウロス砲撃
            { "EZ813_00_GRENADE", Reason.LargeShell }, // ヨージンボーググレネード

            // ── 大弾：实体炮弹但原版没标可迎击，按原版范围退回不拦 ───────────────
            { "ENEMY_FX_BEAM", Reason.LargeShellExtra }, // 大砲小
            { "EZ007_00_CANNON2", Reason.LargeShellExtra }, // 仏滅戦車戦車主砲２連
            { "EZ007_00_CANNON3", Reason.LargeShellExtra }, // 仏滅戦車大砲三連
            { "EZ007_00_GRENADE", Reason.LargeShellExtra }, // 仏滅戦車グレネード
            { "EZ051_00_CANNON", Reason.LargeShellExtra }, // カバガン砲撃
            { "EZ057_00_CANNON", Reason.LargeShellExtra }, // ガンタワー砲撃
            { "EZ057_00_MISSILE", Reason.LargeShellExtra }, // ガンタワーミサイル発射
            { "EZ067_00_CANNON", Reason.LargeShellExtra }, // キャノンホッパー砲撃
            { "EZ106A_00_SCRAP", Reason.LargeShellExtra }, // スクラヴードゥー頭ゴミ吐き
            { "EZ106B_00_SCRAP", Reason.LargeShellExtra }, // スクラヴードゥー右腕ゴミ吐き
            { "EZ106C_00_SCRAP", Reason.LargeShellExtra }, // スクラヴードゥー左腕ゴミ吐き
            { "EZ106_00_SCRAP", Reason.LargeShellExtra }, // スクラヴードゥーガラクタを飛ばす
            { "EZ117_00_CANNON", Reason.LargeShellExtra }, // スローウォーカー砲撃
            { "EZ131_00_CANNON", Reason.LargeShellExtra }, // なんたいキャノン砲撃
            { "EZ143_00_MISSILE", Reason.LargeShellExtra }, // ていさつＵＦＯミサイル
            { "EZ155_00_DESCENT", Reason.LargeShellExtra }, // パトロールバチ新規攻撃用急降下
            { "EZ166_00_FUSILLADE_MISSILE", Reason.LargeShellExtra }, // デストレーラー乱射・ミサイル
            { "EZ180_00_BOMB", Reason.LargeShellExtra }, // ボムポポたんぽぽ爆弾
            { "EZ187_00_CANNON", Reason.LargeShellExtra }, // ムカデロン大砲発射
            { "EZ191_00_CANNON", Reason.LargeShellExtra }, // はちのすキャノン大砲手前上
            { "EZ191_00_CANNONRUSH", Reason.LargeShellExtra }, // はちのすキャノン大砲連射
            { "EZ191_00_CANNON_2", Reason.LargeShellExtra }, // はちのすキャノン大砲手前下
            { "EZ191_00_CANNON_3", Reason.LargeShellExtra }, // はちのすキャノン大砲奥上
            { "EZ191_00_CANNON_4", Reason.LargeShellExtra }, // はちのすキャノン大砲奥下
            { "EZ192_00_ESCAPE", Reason.LargeShellExtra }, // エッジパック逃げる
            { "EZ243_00_CANNON", Reason.LargeShellExtra }, // ＡＴスナイパー砲撃
            { "EZ243_00_MISSILE", Reason.LargeShellExtra }, // ＡＴスナイパーミサイル
            { "EZ295_00_ESCAPE", Reason.LargeShellExtra }, // 礫王ワニゲバ逃げる
            { "EZ315_00_ASROCK", Reason.LargeShellExtra }, // アホドナルドハープーン
            { "EZ315_00_CANNON", Reason.LargeShellExtra }, // アホドナルド側面大砲
            { "EZ315_00_GYORAI", Reason.LargeShellExtra }, // アホドナルド魚雷
            { "EZ329_00_BIGCANNON２", Reason.LargeShellExtra }, // 軍艦サウルス2連砲
            { "EZ329_00_FUSILLADE", Reason.LargeShellExtra }, // 軍艦サウルス全体砲弾攻撃
            { "EZ329_00_FUSILLADE_CANNON", Reason.LargeShellExtra }, // 軍艦サウルス全体砲弾攻撃・キャノン
            { "EZ329_00_FUSILLADE_CANNON2", Reason.LargeShellExtra }, // 軍艦サウルス全体砲弾攻撃・キャノン2
            { "EZ335_00_CANNON", Reason.LargeShellExtra }, // 火星クラゲ大砲
            { "EZ507_00_CANNON", Reason.LargeShellExtra }, // 無人戦車大砲1
            { "EZ507_00_CANNON3", Reason.LargeShellExtra }, // 無人戦車3連砲
            { "EZ507_00_CANNON3_3", Reason.LargeShellExtra }, // 無人戦車3連砲・大砲3
            { "EZ507_00_CANNON_2", Reason.LargeShellExtra }, // 無人戦車大砲2
            { "EZ507_00_CANNON_3", Reason.LargeShellExtra }, // 無人戦車大砲3
            { "EZ522_00_FUSILLADE", Reason.LargeShellExtra }, // デスデリバラー全門発射
            { "EZ525_00_CANNON", Reason.LargeShellExtra }, // 巡航サイゴン砲撃
            { "EZ526_00_CANNON", Reason.LargeShellExtra }, // ザムザ対戦車砲
            { "EZ530_00_BIGCANNON", Reason.LargeShellExtra }, // おチビちゃん巨大砲
            { "EZ530_00_CANNON2", Reason.LargeShellExtra }, // おチビちゃん2連砲
            { "EZ530_00_CANNON3_1", Reason.LargeShellExtra }, // おチビちゃん3連砲1
            { "EZ530_00_CANNON3_2", Reason.LargeShellExtra }, // おチビちゃん3連砲2
            { "EZ530_00_CANNON4", Reason.LargeShellExtra }, // おチビちゃん4連砲
            { "EZ535_00_CANNON", Reason.LargeShellExtra }, // 甲羅ドーラ長距離砲
            { "EZ535_00_CANNON2", Reason.LargeShellExtra }, // 甲羅ドーラ2連砲
            { "EZ535_00_CANNON2_IMPACT", Reason.LargeShellExtra }, // 甲羅ドーラ2連砲・衝撃
            { "EZ535_00_L_CANNON", Reason.LargeShellExtra }, // 甲羅ドーラ左砲
            { "EZ535_00_R_CANNON", Reason.LargeShellExtra }, // 甲羅ドーラ右砲
            { "EZ539_00_CANNON", Reason.LargeShellExtra }, // ゲヘナウォーカー大砲
            { "EZ539_00_FUSILLADE", Reason.LargeShellExtra }, // ゲヘナウォーカー全門発射
            { "EZ542_00_BLADE", Reason.LargeShellExtra }, // マングロネル刃散布
            { "EZ542_00_GRENADE", Reason.LargeShellExtra }, // マングロネル実の榴弾
            { "EZ542_00_THROW", Reason.LargeShellExtra }, // マングロネル投擲
            { "EZ551_00_METEOBOMB", Reason.LargeShellExtra }, // 流星カミカゼメテオボム
            { "EZ551_00_TYPHOON_BULLET", Reason.LargeShellExtra }, // 流星カミカゼタイフーン・弾
            { "EZ702_00_FORM2_CANNON", Reason.LargeShellExtra }, // カタストロプス（第２形態）小型砲台発射
            { "EZ702_00_FORM2_CANNON2", Reason.LargeShellExtra }, // カタストロプス（第２形態）小型砲台Ａ群発射
            { "EZ702_00_FORM2_CANNON_CANNONL", Reason.LargeShellExtra }, // カタストロプス（第２形態）小型砲台発射・左砲台
            { "EZ702_00_FORM3_CANNON", Reason.LargeShellExtra }, // カタストロプス（第３形態）小型砲台発射
            { "EZ702_00_FORM3_CANNON2", Reason.LargeShellExtra }, // カタストロプス（第３形態）小型砲台ＡＢ群発射_発射数半分
            { "EZ702_00_FORM3_CANNON_CANNONL", Reason.LargeShellExtra }, // カタストロプス（第３形態）小型砲台発射・左砲台
            { "EZ702_00_FORM4_CANNON", Reason.LargeShellExtra }, // カタストロプス（第４形態）小型砲台発射
            { "EZ702_00_FORM4_CANNON2", Reason.LargeShellExtra }, // カタストロプス（第４形態）小型砲台ＡＢ群発射
            { "EZ702_00_FORM4_CANNON_CANNONL", Reason.LargeShellExtra }, // カタストロプス（第４形態）小型砲台発射・左砲台
            { "EZ702_00_FORM4_DEAD", Reason.LargeShellExtra }, // カタストロプス第４形態から死亡へ
            { "EZ702_00_FORM4_FUSILLADE", Reason.LargeShellExtra }, // カタストロプス（第４形態）全門発射
            { "EZ702_00_FORM4_FUSILLADE_CANNON", Reason.LargeShellExtra }, // カタストロプス（第４形態）全門発射・小型砲台発射
            { "EZ704A_00_CANNON_C", Reason.LargeShellExtra }, // 補給基地ボス（正面砲台）単砲
            { "EZ704B_00_CANNON3_L", Reason.LargeShellExtra }, // 補給基地ボス（左砲台）3連砲
            { "EZ704C_00_CANNON3_R", Reason.LargeShellExtra }, // 補給基地ボス（右砲台）3連砲
            { "EZ704_00_CANNON_R", Reason.LargeShellExtra }, // 補給基地ボス（本体）右下砲台
            { "EZ704_00_HEADCANNON", Reason.LargeShellExtra }, // 補給基地ボス（本体）砲撃
            { "EZ705_00_CANNON", Reason.LargeShellExtra }, // Z5砲台ボスL砲台
            { "EZ705_00_MISSILE", Reason.LargeShellExtra }, // Z5砲台ボスLミサイル
            { "EZ706_00_CANNON", Reason.LargeShellExtra }, // Z5砲台ボスS砲台
            { "EZ708_00_CANNON", Reason.LargeShellExtra }, // マン・ザッパーグレネード
            { "EZ709_00_CANNON", Reason.LargeShellExtra }, // ジャック・ザッパーグレネード
            { "EZ807_00_CANNON", Reason.LargeShellExtra }, // ダイダロス砲撃
            { "EZ807_00_CANNON3", Reason.LargeShellExtra }, // ダイダロス3連砲
            { "EZ807_00_FUSILLADE", Reason.LargeShellExtra }, // ダイダロス全門発射
            { "EZ812_00_CANNON", Reason.LargeShellExtra }, // ロンメルゴースト砲撃
            { "EZ812_00_FUSILLADE", Reason.LargeShellExtra }, // ロンメルゴーストキャノンラッシュ
            { "EZ812_00_FUSILLADE_CANNON", Reason.LargeShellExtra }, // ロンメルゴーストキャノンラッシュ・砲撃
            { "EZ829_00_SUISIDE", Reason.LargeShellExtra }, // ダイコンデロガもぐって逃走
            { "EZ841_00_CANNON", Reason.LargeShellExtra }, // パトロールタンク砲撃
            { "アメーバ殴り", Reason.LargeShellExtra }, // アメーバ殴り
            { "ガス中(カラバリ)", Reason.LargeShellExtra }, // 花粉触手
            { "クモ糸", Reason.LargeShellExtra }, // 尻クモ糸
            { "ゴミ中", Reason.LargeShellExtra }, // 投擲
            { "ゴミ大", Reason.LargeShellExtra }, // ゴミ吐き大
            { "ゴミ小", Reason.LargeShellExtra }, // ゴミ吐き小
            { "スミ", Reason.LargeShellExtra }, // イカスミ
            { "ドレイン", Reason.LargeShellExtra }, // 吸血
            { "ハープーン", Reason.LargeShellExtra }, // ハープーン（アホドナルド）
            { "ヘドロ殴り", Reason.LargeShellExtra }, // ヘドロ殴り
            { "ホーミングミサイル", Reason.LargeShellExtra }, // ホーミング
            { "ミサイル", Reason.LargeShellExtra }, // ミサイル
            { "ロケット", Reason.LargeShellExtra }, // ロケット
            { "体燃えてる", Reason.LargeShellExtra }, // 歩き(エル・フエゴ)
            { "側面大砲", Reason.LargeShellExtra }, // 側面大砲
            { "回復", Reason.LargeShellExtra }, // 回復
            { "帯電", Reason.LargeShellExtra }, // 充電
            { "帯電→砲撃", Reason.LargeShellExtra }, // レールガン
            { "常時目が光る", Reason.LargeShellExtra }, // 歩き(甲羅ドーラ)
            { "斬撃", Reason.LargeShellExtra }, // 斬撃
            { "波動砲？", Reason.LargeShellExtra }, // 主砲
            { "火炎大、体燃えてる", Reason.LargeShellExtra }, // 吐く
            { "爆撃", Reason.LargeShellExtra }, // 爆撃
            { "爆撃、粉末をまとう", Reason.LargeShellExtra }, // タンポポ爆弾
            { "物理ヒット", Reason.LargeShellExtra }, // かじる
            { "物理ヒット、体燃えてる", Reason.LargeShellExtra }, // 圧殺(エル・フエゴ)
            { "物理ヒット、帯電", Reason.LargeShellExtra }, // 突撃(帯電)
            { "物理ヒット、目が光る、砂に潜る", Reason.LargeShellExtra }, // 突撃(眼光)
            { "物理ヒット、砂に潜る、砂から出る", Reason.LargeShellExtra }, // かみつき(メカジキ)
            { "物理ヒット中", Reason.LargeShellExtra }, // 殴り中
            { "物理ヒット大", Reason.LargeShellExtra }, // 殴り大
            { "物理ヒット小", Reason.LargeShellExtra }, // 殴り小
            { "砂から出る", Reason.LargeShellExtra }, // 砂から出る
            { "砂に潜る", Reason.LargeShellExtra }, // 砂に潜る
            { "砂煙", Reason.LargeShellExtra }, // 移動(アホドナルド)
            { "砲撃、常時目が光る、砂に潜る", Reason.LargeShellExtra }, // 長距離砲(甲羅ドーラ)
            { "砲撃中", Reason.LargeShellExtra }, // 大砲中
            { "砲撃大", Reason.LargeShellExtra }, // 大砲大
            { "砲撃大、常に足元に砂煙をまとってる", Reason.LargeShellExtra }, // 大砲大(ダイダロス)
            { "砲撃小", Reason.LargeShellExtra }, // 大砲小(連続)
            { "砲撃特大", Reason.LargeShellExtra }, // 大砲特大
            { "砲撃超特大", Reason.LargeShellExtra }, // ２連砲
            { "破壊光線", Reason.LargeShellExtra }, // 破壊光線
            { "骨ブーメラン", Reason.LargeShellExtra }, // 骨ブーメラン
            { "魚雷", Reason.LargeShellExtra }, // 魚雷
            { "？", Reason.LargeShellExtra }, // 照準

        };

        internal static BulletKind Of(string effectId)
        {
            Reason r;
            if (effectId == null || !Map.TryGetValue(effectId, out r))
            {
                return BulletKind.Normal;
            }
            return r == Reason.LargeShell ? BulletKind.Normal : BulletKind.Deny;
        }

        /// <summary>给日志用：这一发为什么按这个口径处理。</summary>
        internal static string ReasonOf(string effectId)
        {
            Reason r;
            if (effectId == null || !Map.TryGetValue(effectId, out r))
            {
                return "未登记";
            }
            switch (r)
            {
                case Reason.SmallBullet: return "小弾(无截面)";
                case Reason.Beam: return "BEAM(无弹体)";
                case Reason.NoBody: return "非実体弾(无实体)";
                case Reason.NonAttack: return "非攻击动作";
                case Reason.Variant: return "同招变体(无实体)";
                case Reason.Ambiguous: return "弹型冲突(保守排除)";
                case Reason.LargeShell: return "大弾(原版可迎击)";
                case Reason.LargeShellExtra: return "大弾(原版不拦)";
                default: return "未登记";
            }
        }

        internal static int Count
        {
            get { return Map.Count; }
        }
    }
}
