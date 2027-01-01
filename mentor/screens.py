"""Small reference sheets for the classroom UI. Page IDs come from the live scene."""
import re

REPORT = {
    "地区下拉箭头": "换个地方看报告，不会搬家",
    "自动进化": "看这一代哪些生物变多或变少",
    "食物链": "看谁吃谁，谁靠什么生活",
    "时间线": "按时间看发生过的大事",
    "物种列表": "选出要在右边曲线图里比较的生物",
    "物种小图": "打开这个物种的详细资料",
    "查看文字报告": "用文字读详细变化",
    "加减号": "展开或收起右边的图表",
    "下一步": "去地区地图",
}
PAGES = {
    "AutoEvo": "自动进化报告。「这里」只算选中的地区，「整个世界」合计所有地区。绿字带加号表示增加，红字带减号表示减少。外部影响列出繁殖和死亡等原因。物种卡角上的加号标出新物种。",
    "Timeline": "报告的时间线。可以切换全球和本地事件，再按时间看发生了什么。",
    "FoodChain": "报告的食物链。这里能看生物和食物的关系。根据图中连线说明，不猜没画出的关系。",
    "TextReport": "自动进化的文字报告。关闭可回到图表。地区和整个世界的统计范围不同。",
    "PatchMap": "地区地图。点地区查看温度、光照、食物和物种。符合条件时可选择迁移。下一步去编辑身体。",
    "CellEditor": "细胞编辑器。结构里选部件，点相邻的空位放置，花费变异点。撤销退回一步，重做恢复，左右对称能同时放两边。细胞膜影响保护和移动，能量表比较生产和消耗。完成后进入下一代。",
    "Colony": "多细胞阶段。找橙色氨和紫色磷酸盐来长大。点看看还缺什么、十字键上或F4，对比动物和植物两条路。身体实际长到15个细胞且设计满足条件才可进入。",
    "ColonyEditor": "多细胞编辑器。选一种细胞挨着身体放置，编辑细胞类型改变分工。先改设计，确认后回水里长到15个细胞，再选择动物或水草。",
    "Plant": "水草用光制造糖，根吸收矿物质。长到4片叶、3条根，花12糖和4份矿物质伸出匍匐茎繁殖。遮光会停止光合作用，呼吸仍消耗糖。",
    "BodyEditor": "在结构页选部件，点帮我放或帮我放一对。也能自己点身体放置。点看全身恢复视角。外观页换外皮、看动作。",
    "Microbe": "微生物游动。白色葡萄糖供能，橙色氨和紫色磷酸盐帮助生长。右下角两条进度都满后才能繁殖，进入编辑器。",
    "Animal": "动物探索。靠近食物进食，金色富含氮，紫色富含磷，长大后可繁殖。水里上下游，陆地上跳跃。",
    "Intro": "生命起源导览。选择答案后读解释，两条路都能继续。最早的生命如何出现还没有定论。",
    "Album": "动物图鉴。对比身体部件和运动方式，区分真实生物和游戏里的想象设计。",
}
HOTBAR = {
    "g_toggle_engulf": ("吞噬", "X", "包住小食物，再按关闭"),
    "g_eject_engulfed": ("吐出", "B", "吐出已吞下的东西"),
    "g_fire_toxin": ("毒素", "RT", "向前发射毒素"),
    "g_toggle_binding": ("连接", "按下右摇杆", "和同类连在一起"),
    "g_unbind_all": ("分开", "View", "解除所有连接"),
    "g_pack_commands": ("信号", "按住RB", "给同伴发指令"),
    "g_secrete_slime": ("黏液", "按住LT", "喷出黏液"),
    "g_sprint": ("加速", "按住LB", "游得更快，松开恢复"),
    "g_toggle_mucocyst": ("护盾", "十字键左", "开关保护层"),
    "g_fire_siderophore": ("铁载体", "十字键右", "帮助获取铁"),
    "g_germinate_spore": ("萌发", "十字键下", "让孢子开始生长"),
}


def overview(question):
    return bool(re.search(r"每[一个种项]|逐[个一]|分别|所有|全部|挨个|各个|依次|都[是有干做说讲]|介绍.*(页面|界面)|讲解.*(页面|界面)", question))


def reference(state):
    page = state.get("page")
    data = {"页面说明": PAGES.get(page, "")}
    if state.get("growth"):
        data["这一代的游戏条件和进度"] = state["growth"]
        data["走向植物的下一步"] = state.get("nextPlant")
        data["走向动物的下一步"] = state.get("nextAnimal")
        data["现在可以编辑身体"] = state.get("editReady", page == "ColonyEditor")
    if page in ("AutoEvo", "Timeline", "FoodChain", "TextReport"):
        data["报告页按钮用途（只讲当前可见的）"] = REPORT
        data["报告里的地点、时间和变化"] = state.get("report")
    elif page == "PatchMap":
        data["选中地区"] = state.get("patch")
    if state.get("actions"):
        buttons = []
        for action in state["actions"]:
            if action not in HOTBAR:
                continue
            name, key, effect = HOTBAR[action]
            buttons.append(f"{name}（{key}）{effect}" if state.get("pad") else f"{name}，{effect}")
        data["当前底栏从左到右"] = buttons
    if state.get("pad"):
        data["操作"] = ("优先用手柄讲解。菜单里推左摇杆选一项，按住连续选择，A确认，B返回。"
                      "右摇杆始终移动指针，A点击，不需要切换模式。"
                      "游动时Y进化，X吞噬，按下右摇杆连接，十字键上看图鉴，键盘F8提问。"
                      "动物阶段十字键左右转向，RB上浮或跳跃、LB下潜。"
                      "编辑器十字键上下翻页、左撤销、右重做。菜单键可手动存档。")
    if state.get("cursor"):
        data["指针距左、上边缘百分比"] = state["cursor"]
    return data


def local_help(question, state, default):
    page = state.get("page")
    if state.get("growth"):
        if re.search("水草|植物", question):
            return state.get("nextPlant") or default
        if re.search("动物|变成鱼|长成鱼|宏观", question):
            return state.get("nextAnimal") or default
        if re.search("还缺|怎么进化|下一步", question):
            return "按十字键上或 F4，选动物或植物。看看哪一条写着还差，先照下面的提示做。"
    if page == "Plant":
        if re.search("遮|光|糖|气泡", question):
            return "叶子借助光，把水和二氧化碳变成糖，还放出氧气。遮光后气泡会停，呼吸仍要用糖。"
        return PAGES[page]
    if page == "BodyEditor" and re.search("放|球|看不到|外观|结构|尾巴|鳍", question):
        return PAGES[page]
    if state.get("pad") and re.search("菜单怎么选|选择选项|怎么选[择中]?(选项|按钮)|左摇杆怎么选", question):
        return "轻推左摇杆选一项，按住可以连续移动。按 A 确认，按 B 返回。"
    if page in ("AutoEvo", "Timeline", "FoodChain", "TextReport"):
        if overview(question):
            keys = list(REPORT) if page == "AutoEvo" else list(REPORT)[:5] + ["下一步"]
            return "。".join(k + "，" + REPORT[k] for k in keys) + "。"
        for key, tip in REPORT.items():
            if key in question:
                return key + "能帮你" + tip + "。"
        if "整个世界" in question or "这里的变化" in question:
            return "这里的变化只算你选的地区。整个世界的变化把所有地区都算进去了。"
        if "绿色" in question or "绿字" in question:
            return "绿色带加号的数字，表示这一代多了多少生物。"
    if page in ("Microbe", "Colony"):
        bar = reference(state).get("当前底栏从左到右", [])
        if bar and overview(question):
            return "。".join(bar) + "。"
        if state.get("pad") and re.search("移动|游泳|操作|怎么游|怎么转", question):
            return "左摇杆游动，右摇杆移动指针来转向。按住 LB 加速，松开就慢下来。"
        for tip in bar:
            if tip[:2] in question:
                return tip + "。"
    if state.get("pad") and page == "Animal":
        if re.search("移动|游泳|操作|怎么游|怎么转", question):
            return "左摇杆移动，十字键左右转向。按 RB 上浮或跳跃，在水里按 LB 下潜。"
        if re.search("怎么繁殖|怎么进化", question):
            return "先靠近食物，收集氮和磷。长大后按 Y 进入编辑器。"
    if page in PAGES and re.search("页面|界面|按钮|按键|这个图|怎么操作", question):
        return PAGES[page]
    return default
