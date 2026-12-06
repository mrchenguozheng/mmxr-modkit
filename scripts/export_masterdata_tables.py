# -*- coding: utf-8 -*-
"""把 out/masterdata 里的装备/道具/技能/敌人数据导出成一份多表工作簿。"""
import json
import os
import sys

from openpyxl import Workbook
from openpyxl.styles import Alignment, Font, PatternFill, Border, Side
from openpyxl.utils import get_column_letter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MD = os.path.join(ROOT, "out", "masterdata")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "out", "MMXR-装备数据总表.xlsx")

VEH_TYPE = {"CANNON": "主炮", "MACHINE_GUN": "机枪", "SE": "特殊装备SE"}
VEH_CUSTOM = {
    "NORMAL_CANNON": "通常炮", "LONG_CANNON": "长炮身炮", "SPARK_CANNON": "电击炮",
    "BURST_CANNON": "连发炮", "SINGLE_MACHINE_GUN": "单装机枪",
    "RAPID_FIRE_MACHINE_GUN": "速射机枪", "ALL_ATTACK_MACHINE_GUN": "全向机枪",
    "OTHER": "其他",
}
RANGE = {
    "SINGLE": "单体", "CIRCLE_AREA": "圆形范围", "SECTOR_AREA": "扇形范围",
    "BELTLIKE_AREA": "带状范围", "INTERCEPT": "迎击", "NOT_WEAPON": "非武器",
}
ATTR = {"PHYSICAL": "物理", "FIRE": "火", "BEAM": "光", "LIGHTNING": "电", "SONIC": "音", "COLD": "冷"}
BULLET = {"小弾": "小弹", "大弾": "大弹", "ミサイル": "导弹", "非実体弾": "非实体弹"}

HUMAN_TYPE = {
    "0_ナイフ": "短刀", "1_刀": "刀", "2_長物": "长兵器", "3_大きい銃": "大型枪",
    "4_ミニガン": "机枪", "5_バズーカ": "火箭筒", "6_ブーメラン": "回旋镖",
    "7_小銃": "步枪", "8_サブマシンガン": "冲锋枪", "9_槍/巨大注射器": "长枪/巨大注射器",
    "10_パンチ": "拳", "11_キック": "踢技", "12_犬": "犬用",
}
PROT = {"HEAD": "头", "BODY": "身体", "ARM": "手臂", "FOOT": "脚", "ACCE": "饰品"}
ITEM_TYPE = {
    "RECOVER": "恢复道具", "BATTLE": "战斗道具", "MATERIAL": "素材",
    "VALUABLES": "贵重品", "OTHER": "其他", "SALE_ONLY": "仅出售",
}
PROCESS = {
    "DAMAGE": "直接伤害", "KAIHI_UP": "闪避提升", "KOUGEKI_UP": "攻击提升",
    "SYUBI_UP": "命中提升", "SUBAYASA_UP": "敏捷提升", "KAIFUKU": "回复生命",
    "FUKKATU": "复活", "DANYAKU_KAIFUKU": "弹药补给", "SE_DANYAKU_KAIFUKU": "SE弹药补给",
    "HASON_SYUURI": "破损修理", "TAIHA_SYUURI": "大破修理", "KURUMA_KAIFUKU": "车辆修理",
    "DOKU_KAIFUKU": "解毒", "MAHI_KAIFUKU": "解麻痹", "NEMURI_KAIFUKU": "解睡眠",
    "HIE_KAIFUKU": "解冰冻", "MOE_KAIFUKU": "解燃烧", "GRENADE": "手雷",
    "MANTAN": "满弹补给", "TEKIYOSE": "吸引敌人", "TEKIYOKE": "驱散敌人",
    "NEFUTEKU_RADAR": "探测雷达", "NEFUTEKURI_SETTA": "探测组件", "INGOT": "铸锭",
    "KINZOKU_TANCHIKI": "金属探测器", "KAIZOU_GOUKIN": "改造合金", "LV_METAFIN": "经验值",
    "SKILL_RESET": "技能重置", "KAIHI_IMPLANT": "闪避植入", "MEICYUU_IMPLANT": "命中植入",
    "MEICYUU_KAIFUKU": "修理命中", "MEICYUU_UP": "命中提升", "KAIHI_KAIFUKU": "修理闪避",
    "NEFIRIMU_HENNI": "Nephilim变异", "FLAG_ITEM": "剧情道具", "INUNOESA": "犬用食物",
    "WANWAN_GURUME": "犬用美食", "NONE": "无",
}
CHIP = {
    "GEIGEKI": "迎击", "ANTIAIRCRAFT": "对空", "BEAM_BARRIER": "光束屏障",
    "DENKI_BARRIER": "电击屏障", "NETU_BARRIER": "火焰屏障", "OTO_BARRIER": "音波屏障",
    "REIKI_BARRIER": "冷气屏障", "CANNON_SUPPORT": "主炮辅助", "CANNON_RASH": "主炮连击",
    "RASH": "连击", "SE_RASH": "SE连击", "SE_SUPPORT": "SE辅助",
    "VULCAN_SUPPORT": "机枪辅助", "VULCAN_RASH": "机枪连击", "ENGINE_HOJYO": "引擎辅助",
    "HASON_RENZOKU": "破损连锁", "OVER_BLAST": "超载爆破", "HEADER": "多目标射击",
    "W_ENGINE": "双引擎", "RENZOKU_HASSYA": "连击", "KOKETU": "会心连击",
    "KAISIN": "会心一击",
}
TIMING = {"PASSIVE": "被动常驻", "ACTIVE_ALWAYS": "始终生效"}
ENGINE_TRAIT = {"ノーマル": "普通", "ツイン": "双发", "シンクロ": "同步", "アシスト": "辅助", "無双": "无双"}
SKILL_TYPE = {
    "ACTIVE_ALWAYS": "随时主动", "ACTIVE_ONLY_IN_BATTLE": "仅战斗中",
    "ACTIVE_ONLY_OUT_BATTLE": "仅战斗外", "PASSIVE": "被动",
}
SKILL_COND = {
    "HUMAN": "人类", "HUMAN_VEHICLE": "人/车", "VEHICLE": "车辆", "WALKING": "步行",
    "RECOVERY": "恢复", "REPAIR": "修理", "NONE": "无",
}
SPECIES = {"機械": "机械", "サイバ": "电子", "バイオ": "生物"}

RARITY_COEF = [0, 1, 2, 3, 4]  # VW_RARITY_{n}_INTERCEPT_COEFFICIENT，n=1..5


def load(name):
    with open(os.path.join(MD, name + ".json"), "r", encoding="utf-8") as f:
        return json.load(f)["_list"]


PLACEHOLDER = "アイテムの説明を入力してください"


def nm(row, i):
    """名称：优先取指定语种，缺失时退回日文原名。"""
    arr = row.get("_publicNames") or []
    if i < len(arr) and arr[i]:
        return arr[i]
    return arr[0] if arr and arr[0] else ""


def desc(row):
    arr = row.get("_descriptions") or []
    for i in (2, 0, 1):
        if i < len(arr) and arr[i] and arr[i] != PLACEHOLDER:
            return arr[i]
    return ""


def py(v):
    """把 json 里的数字/布尔转成单元格值。"""
    if isinstance(v, bool):
        return "是" if v else "否"
    if isinstance(v, float):
        return round(v, 3)
    if isinstance(v, int):
        return v
    if isinstance(v, list):
        out = []
        for x in v:
            if isinstance(x, float):
                x = round(x, 3)
            out.append(str(x))
        return " / ".join(x for x in out if x != "")
    if v is None:
        return ""
    return str(v)


HEAD_FILL = PatternFill("solid", fgColor="1F3864")
HEAD_FONT = Font(color="FFFFFF", bold=True, size=10)
THIN = Side(style="thin", color="D9D9D9")


def write_sheet(wb, title, headers, rows, widths=None, first=False):
    ws = wb.active if first else wb.create_sheet()
    ws.title = title
    ws.append(headers)
    for c in range(1, len(headers) + 1):
        cell = ws.cell(row=1, column=c)
        cell.fill = HEAD_FILL
        cell.font = HEAD_FONT
        cell.alignment = Alignment(horizontal="center", vertical="center")
    for r in rows:
        ws.append(r)
    for c in range(1, len(headers) + 1):
        w = (widths or {}).get(headers[c - 1], 12)
        ws.column_dimensions[get_column_letter(c)].width = w
    ws.freeze_panes = "A2"
    ws.auto_filter.ref = ws.dimensions
    ws.row_dimensions[1].height = 22
    for row in ws.iter_rows(min_row=2, max_row=ws.max_row, max_col=len(headers)):
        for cell in row:
            cell.border = Border(bottom=THIN)
            if isinstance(cell.value, (int, float)) and not isinstance(cell.value, bool):
                cell.alignment = Alignment(horizontal="right")
    return ws


def main():
    wb = Workbook()

    # ---------- 说明 ----------
    readme = [
        ["数据来源", "游戏安装目录下 Addressables 解包出的 MasterData（out\\masterdata\\*.json）"],
        ["生成时间", "2026-12-01"],
        ["适用版本", "Metal Max Xeno Reborn（Steam/GOG 同一套 MasterData）"],
        ["名称列", "「名称」取繁中（publicNames[2]）；日文/英文原文另列，便于对照 Wiki 与改造"],
        ["数值说明", "攻击力为单发伤害参考；齐射数=aimCount×fireCount；射程为 rangeDistance（单位约等于米）"],
        ["稀有度", "0 基改为 1 基显示；车辆武器稀有度会加命中（迎击型）或加攻击（攻击型）系数"],
        ["迎击成功率", "仅迎击型 SE 有值：命中值 + 稀有度系数（0~4），即每次拦截的百分比骰"],
        ["迎击标记", "敌方攻击动作上的「可被迎击」才是真的能拦；玩家武器上的同名字段没人用（敌人无迎击实现）"],
        ["耐性", "正值为抗性、负值为弱点，数值直接来自 MasterData"],
        ["空白格", "MasterData 中该字段本来为空，未做补 0 或猜测"],
        ["调试条目", "ID 带 DEBUG / 名为「除錯用」的武器、以及 EC999xx 的敌人是开发遗留数据，已排在各自表末"],
    ]
    ws = write_sheet(wb, "说明", ["项目", "内容"], readme, {"项目": 18, "内容": 110}, first=True)

    # ---------- 车辆武器 ----------
    hdr = ["ID", "名称", "日文名", "英文名", "类别", "子类", "攻击力", "命中", "弹数", "齐射数",
           "射程", "属性", "弹种", "范围", "对空", "迎击标记", "迎击成功率%", "重量", "耐久",
           "耐久上限", "稀有度", "价格", "说明"]
    rows = []
    for it in load("itemVehicleWeapon"):
        rar = it.get("_rarity", 0)
        intercept = it.get("_rangeShapeType") == "INTERCEPT"
        acc = it.get("_accuracy", 0)
        rows.append([
            it["_itemId"], nm(it, 2), nm(it, 0), nm(it, 1).strip(),
            VEH_TYPE.get(it.get("_type", ""), it.get("_type", "")),
            VEH_CUSTOM.get(it.get("_customType", ""), it.get("_customType", "")),
            it.get("_attack", 0), acc, it.get("_magazine", 0),
            (it.get("_aimCount") or 1) * (it.get("_fireCount") or 1),
            it.get("_rangeDistance", 0),
            ATTR.get(it.get("_attackAttribute", ""), it.get("_attackAttribute", "")),
            BULLET.get(it.get("_bulletType", ""), it.get("_bulletType", "")),
            RANGE.get(it.get("_rangeShapeType", ""), it.get("_rangeShapeType", "")),
            py(it.get("_antiaircraft")), py(it.get("_interceptable")),
            (acc + RARITY_COEF[min(rar, 4)]) if intercept else "",
            it.get("_weight", 0), it.get("_defence", 0), it.get("_defenceMax", 0),
            rar + 1, it.get("_price", 0), desc(it),
        ])
    rows.sort(key=lambda r: ("DEBUG" not in r[0], r[4], -r[6]))
    write_sheet(wb, "车辆武器", hdr, rows, {
        "ID": 30, "名称": 24, "日文名": 24, "英文名": 22, "类别": 12, "子类": 18,
        "说明": 60, "弹种": 9, "范围": 10, "属性": 7,
    })

    # ---------- 人类武器 ----------
    hdr = ["ID", "名称", "日文名", "英文名", "类别", "职业限定", "攻击力", "命中", "会心",
           "齐射数", "射程", "属性", "弹种", "范围", "对空", "犬用", "价格", "说明"]
    rows = []
    for it in load("itemHumanWeapon"):
        rows.append([
            it["_itemId"], nm(it, 2), nm(it, 0), nm(it, 1).strip(),
            HUMAN_TYPE.get(it.get("_type", ""), it.get("_type", "")),
            it.get("_profession", ""), it.get("_attack", 0), it.get("_accuracy", 0),
            it.get("_criticalRate", 0),
            (it.get("_aimCount") or 1) * (it.get("_fireCount") or 1),
            it.get("_rangeDistance", 0),
            ATTR.get(it.get("_attackAttribute", ""), it.get("_attackAttribute", "")),
            BULLET.get(it.get("_bulletType", ""), it.get("_bulletType", "")),
            RANGE.get(it.get("_rangeShapeType", ""), it.get("_rangeShapeType", "")),
            py(it.get("_antiaircraft")), py(it.get("_forDogsOnly")),
            it.get("_price", 0), desc(it),
        ])
    rows.sort(key=lambda r: (r[4], -r[6]))
    write_sheet(wb, "人类武器", hdr, rows, {"ID": 28, "名称": 22, "日文名": 22, "英文名": 20, "说明": 55})

    # ---------- 人类防具 ----------
    hdr = ["ID", "名称", "日文名", "英文名", "部位", "防御", "闪避", "物理耐性", "火耐性",
           "光耐性", "电耐性", "音耐性", "冷耐性", "即死耐性", "力量成长", "耐力成长",
           "敏捷成长", "命中成长", "会心成长", "犬用", "价格", "说明"]
    rows = []
    for it in load("itemHumanProtector"):
        rows.append([
            it["_itemId"], nm(it, 2), nm(it, 0), nm(it, 1).strip(),
            PROT.get(it.get("_type", ""), it.get("_type", "")),
            it.get("_defence", 0), it.get("_dodge", 0),
            it.get("_physicalResistance", 0), it.get("_fireResistance", 0),
            it.get("_beamResistance", 0), it.get("_lightningResistance", 0),
            it.get("_sonicResistance", 0), it.get("_coldResistance", 0),
            it.get("_instadeathResistance", 0),
            it.get("_strengthGrowth", 0), it.get("_staminaGrowth", 0),
            it.get("_agilityGrowth", 0), it.get("_accuracyGrowth", 0),
            it.get("_criticalRateGrowth", 0),
            py(it.get("_forDogsOnly")), it.get("_price", 0), desc(it),
        ])
    rows.sort(key=lambda r: (r[4], -r[5]))
    write_sheet(wb, "人类防具", hdr, rows, {"ID": 30, "名称": 24, "日文名": 24, "英文名": 22, "说明": 55})

    # ---------- 车辆引擎 ----------
    hdr = ["ID", "名称", "日文名", "英文名", "特性", "重量", "耐久", "耐久上限", "载重", "稀有度", "价格", "说明"]
    rows = []
    for it in load("itemVehicleEngine"):
        rows.append([
            it["_itemId"], nm(it, 2), nm(it, 0), nm(it, 1).strip(),
            ENGINE_TRAIT.get(it.get("_engineTrait", ""), it.get("_engineTrait", "")),
            it.get("_weight", 0), it.get("_defence", 0), it.get("_defenceMax", 0),
            it.get("_loadCapability", 0), it.get("_rarity", 0) + 1, it.get("_price", 0), desc(it),
        ])
    rows.sort(key=lambda r: -r[8])
    write_sheet(wb, "车辆引擎", hdr, rows, {"ID": 32, "名称": 24, "日文名": 24, "英文名": 22, "说明": 55})

    # ---------- 底盘 ----------
    hdr = ["ID", "名称", "日文名", "英文名", "重量", "基础HP", "防御", "防御上限", "敏捷",
           "闪避", "速度", "初始引擎", "初始武器", "初始芯片", "默认配色号", "说明"]
    rows = []
    for it in load("chassis"):
        rows.append([
            it["_chassisId"], nm(it, 2), nm(it, 0), nm(it, 1).strip(),
            it.get("_weight", 0), it.get("_baseHp", 0), it.get("_defence", 0),
            it.get("_defenceMax", 0), it.get("_agility", 0), it.get("_dodge", 0),
            it.get("_speed", 0), py(it.get("_baseEngine")), py(it.get("_baseWeapon")),
            py(it.get("_baseTraitChip")), it.get("_defaultColor", 0), desc(it),
        ])
    write_sheet(wb, "底盘", hdr, rows,
               {"ID": 26, "名称": 18, "日文名": 18, "英文名": 16, "初始武器": 40, "说明": 40})

    # ---------- 特性芯片 ----------
    hdr = ["ID", "名称", "日文名", "英文名", "使用时机", "效果类型", "参数", "价格", "说明"]
    rows = []
    for it in load("itemVehicleTraitChip"):
        rows.append([
            it["_itemId"], nm(it, 2), nm(it, 0), nm(it, 1).strip(),
            TIMING.get(it.get("_useTiming", ""), it.get("_useTiming", "")),
            CHIP.get(it.get("_processType", ""), it.get("_processType", "")),
            py(it.get("_params")), it.get("_price", 0), desc(it),
        ])
    rows.sort(key=lambda r: r[5])
    write_sheet(wb, "特性芯片", hdr, rows, {"ID": 30, "名称": 20, "日文名": 20, "英文名": 18, "说明": 60})

    # ---------- 人类道具 ----------
    hdr = ["ID", "名称", "日文名", "英文名", "类别", "效果", "参数", "价格", "说明"]
    rows = []
    for it in load("itemHumanOther"):
        rows.append([
            it["_itemId"], nm(it, 2), nm(it, 0), nm(it, 1).strip(),
            ITEM_TYPE.get(it.get("_type", ""), it.get("_type", "")),
            PROCESS.get(it.get("_processType", ""), it.get("_processType", "")),
            py(it.get("_params")), it.get("_price", 0), desc(it),
        ])
    rows.sort(key=lambda r: (r[4], r[5]))
    write_sheet(wb, "人类道具", hdr, rows, {"ID": 30, "名称": 24, "日文名": 24, "英文名": 20, "说明": 60})

    # ---------- 技能 ----------
    hdr = ["ID", "名称", "日文名", "英文名", "类型", "条件", "目标", "自身Buff", "参数",
           "次数", "装备/道具需求", "说明"]
    rows = []
    for it in load("skill"):
        rows.append([
            it["_skillId"], nm(it, 2), nm(it, 0), nm(it, 1).strip(),
            SKILL_TYPE.get(it.get("_skillType", ""), it.get("_skillType", "")),
            SKILL_COND.get(it.get("_condition", ""), it.get("_condition", "")),
            it.get("_targetType", ""), it.get("_selfBuff", ""), py(it.get("_params")),
            py(it.get("_counts")), py(it.get("_selectItem")), desc(it),
        ])
    write_sheet(wb, "技能", hdr, rows, {"ID": 26, "名称": 22, "日文名": 22, "英文名": 22, "说明": 70})

    # ---------- 敌人 ----------
    hdr = ["ID", "名称", "日文名", "英文名", "种族", "HP", "攻击", "防御", "敏捷", "命中",
           "会心", "闪避", "经验", "金币", "物理耐性", "火耐性", "光耐性", "电耐性",
           "音耐性", "冷耐性", "即死耐性", "战斗攻击类型", "迎击削弱阈值"]
    rows = []
    for it in load("enemy"):
        rows.append([
            it["_enemyId"], nm(it, 2), nm(it, 0), nm(it, 1).strip(),
            SPECIES.get(it.get("_species", ""), it.get("_species", "")),
            it.get("_hpMax", 0), it.get("_attack", 0), it.get("_defend", 0),
            it.get("_agility", 0), it.get("_accuracy", 0), it.get("_criticalRate", 0),
            it.get("_dodge", 0), it.get("_exp", 0), it.get("_gold", 0),
            it.get("_physicalResistance", 0), it.get("_fireResistance", 0),
            it.get("_beamResistance", 0), it.get("_lightningResistance", 0),
            it.get("_sonicResistance", 0), it.get("_coldResistance", 0),
            it.get("_instadeathResistance", 0), it.get("_battleInAttackType", ""),
            it.get("_neutralizeAttackThreshold", 0),
        ])
    rows.sort(key=lambda r: ("EC999" in r[0], -(r[5] or 0)))
    write_sheet(wb, "敌人", hdr, rows, {"ID": 14, "名称": 22, "日文名": 22, "英文名": 22, "战斗攻击类型": 18})

    # ---------- 敌人攻击动作 ----------
    hdr = ["ID", "攻击力", "属性", "弹种", "范围", "齐射数", "射程", "命中", "可被迎击", "对空", "特效ID"]
    rows = []
    for it in load("enemyAct"):
        rows.append([
            it["_itemId"], it.get("_attack", 0),
            ATTR.get(it.get("_attackAttribute", ""), it.get("_attackAttribute", "")),
            BULLET.get(it.get("_bulletType", ""), it.get("_bulletType", "")),
            RANGE.get(it.get("_rangeShapeType", ""), it.get("_rangeShapeType", "")),
            (it.get("_aimCount") or 1) * (it.get("_fireCount") or 1),
            it.get("_rangeDistance", 0), it.get("_accuracy", 0),
            py(it.get("_interceptable")), py(it.get("_antiaircraft")), it.get("_effectId", ""),
        ])
    rows.sort(key=lambda r: (r[8] != "是", -r[1]))
    write_sheet(wb, "敌方攻击动作", hdr, rows, {"ID": 34, "特效ID": 28})

    out_dir = os.path.dirname(OUT)
    if out_dir:
        os.makedirs(out_dir, exist_ok=True)
    wb.save(OUT)
    print("OK", OUT)
    print("sheets:", ", ".join(ws.title for ws in wb.worksheets))


if __name__ == "__main__":
    main()
