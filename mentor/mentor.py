"""Thrive 2.0.0 课堂问答验证。默认离线；所有场景为合成数据。Python 3.10+。"""
import argparse
import json
import os
from pathlib import Path
import re
import urllib.request


ROOT = Path(__file__).resolve().parent.parent / "Thrive"
DATA = ROOT / "simulation_parameters" / "microbe_stage"


def load(name):
    return json.loads((DATA / (name + ".json")).read_text(encoding="utf-8-sig"))


COMPOUNDS, PARTS, PROCESSES = map(load, ("compounds", "organelles", "bio_processes"))
ZH = dict(re.findall(r'^msgid "([A-Z_]+)"\nmsgstr "([^"\n]+)"',
                     (ROOT / "locale/zh_CN.po").read_text(encoding="utf-8-sig"), re.M))
SCENES = {
    "food": dict(stage="微生物", hover=["glucose"], sugar=18, atp=42),
    "growth": dict(stage="微生物", hover=["phosphates"], sugar=72, atp=80),
    "mixed": dict(stage="微生物", hover=["ammonia", "glucose"]),
    "swim": dict(stage="细胞编辑器", part="flagellum", speed="上升", moving_cost="上升"),
    "dark": dict(stage="微生物", part="chromatophore", light="无光"),
    "empty": dict(stage="微生物"),
}

CARDS = {
    "glucose": ("葡萄糖", "葡萄糖是糖的一种。这个细胞能用它补充能量。游进这团白雾，看看糖的储量怎么变。"),
    "phosphates": ("磷酸盐", "这是磷酸盐。它能提供磷，细胞生长时用得上。看看收集后，分裂进度有没有变化。"),
    "ammonia": ("氨", "氨能给细胞提供氮，帮助它制造身体需要的物质。看看氨的储量条。"),
    "atp": ("能量|ATP|没力气|游不动", "细胞游动会用掉能量。先停下来，观察能量条，再看看还有多少葡萄糖。"),
    "flagellum": ("鞭毛|尾巴|游得快", "鞭毛像小推进器。试着把它放在身后，再比较速度和游动时的能量消耗。"),
    "chromatophore": ("类囊体|光合作用|阳光", "类囊体能帮助细胞利用光来造糖。找找水里有光的地方，看看造糖速度怎么变。"),
    "origin": ("生命起源|生命.*怎么来|第一个细胞|最早的生命", "最早的细胞怎样出现，科学家还在研究。游戏从一个已经活着的细胞开始。你发现它会做什么？"),
    "evolution": ("进化|演化|想长", "游戏让我们试着改身体。自然界里，后代会有差别，适合环境的特点可能一代代变得更常见。"),
}
SYSTEM = (
    "你是四年级生物观察伙伴。只用给定资料回答规范问题，最多三句、九十个汉字，适合朗读。"
    "先回答，再提一个可以马上观察的小实验。明确模拟与真实生物的差异，不把游戏数值当作自然定律。"
    "不要编造当前状态、死因或按键。不索取个人资料，不使用外链或格式标记。"
)


def facts(topic):
    """从游戏表抽取定性关系，不把游戏平衡系数当成化学计量。"""
    data = {}
    if topic in COMPOUNDS or topic in PARTS:
        row = COMPOUNDS.get(topic) or PARTS[topic]
        data["名称"] = ZH[row["Name"]]
    process = {"atp": "glycolysis_cytoplasm", "glucose": "glycolysis_cytoplasm",
               "chromatophore": "chromatophore_photosynthesis"}.get(topic)
    if process:
        for key, label in (("Inputs", "游戏过程需要"), ("Outputs", "游戏过程产生")):
            data[label] = [ZH[COMPOUNDS[item]["Name"]] for item in PROCESSES[process][key]]
    if topic in ("phosphates", "ammonia"):
        data["游戏实例"] = "构建鞭毛需要这种材料" if topic in PARTS["flagellum"]["InitialComposition"] else ""
    if topic == "flagellum":
        data["编辑器推荐位置"] = {"Back": "后方"}[PARTS[topic]["SuggestionPlacement"]]
    return data


def prepare(state, question):
    # 仅传固定的问题类型和受限字段。未经审核的原话、物种名和存档均不进请求。
    stage = state.get("stage")
    if stage not in ("微生物", "细胞编辑器"):
        return None, "这里还没有观察卡。回到微生物或细胞编辑器试试。"
    hover = state.get("hover", [])
    part = state.get("part")
    context = {"界面": stage}
    for key, label in (("sugar", "糖储量%"), ("atp", "能量储量%")):
        value = state.get(key)
        if type(value) is int and 0 <= value <= 100:
            context[label] = value
    for key, label, allowed in (("light", "光照", ("有光", "无光")),
                                ("moving_cost", "游动耗能", ("上升", "下降", "不变")),
                                ("speed", "速度", ("上升", "下降", "不变"))):
        if state.get(key) in allowed:
            context[label] = state[key]
    matches = [k for k, (pattern, _) in CARDS.items() if re.search(pattern, question, re.I)]
    pointing = bool(re.fullmatch(r"(这|这个|它|那|那个)(是啥|是什么|有什么用|怎么用|叫啥|是干什么的)[呀呢啊吗？?。 ]*", question.strip()))
    if not matches and pointing:
        if stage == "细胞编辑器" and part in PARTS:
            matches = [part]
        elif len(hover) == 1 and hover[0] in COMPOUNDS:
            matches = [hover[0]]
        elif len(hover) > 1:
            return None, "这里有好几种物质。把鼠标移到其中一团的边缘，再问一次吧。"
        else:
            return None, "我还看不出你指的是哪个。把鼠标停在想了解的东西上，再问一次吧。"
    if set(matches) == {"flagellum", "atp"}:
        matches = ["flagellum"]
    if set(matches) == {"glucose", "atp"}:
        matches = ["atp"]
    if len(matches) != 1 or matches[0] not in CARDS:
        return None, "这道题我还没有把握。可以先问一种东西，例如，鞭毛有什么用？"
    topic = matches[0]
    info = facts(topic)
    fallback = CARDS[topic][1]
    intent = "这是什么，有什么用" if pointing else "解释这个主题并给一个观察建议"
    if topic == "atp" and "葡萄糖" in question:
        intent = "葡萄糖和能量有什么关系"
        fallback = "细胞能分解葡萄糖，把一部分能量转到叫作 ATP 的小分子里。看看游动时能量条怎么变化。"
    elif topic == "atp" and re.search("没力气|游不动|下降|变少|不够", question):
        intent = "能量为什么可能不够用，怎样验证"
        if context.get("糖储量%", 100) < 25:
            fallback = "糖的储量不多了，可能会影响能量供应。先收集一点葡萄糖，再看能量条会不会回升。"
    if topic == "glucose" and hover != ["glucose"]:
        fallback = "葡萄糖是一种糖，细胞可以用它补充能量。找一找白色的葡萄糖云。"
    if topic == "chromatophore" and context.get("光照") == "无光":
        intent = "没有光时，光合作用会怎样"
        fallback = "这里没有光，类囊体靠光造糖的过程就停了。去有光的水域，看看它会不会重新开始。"
    if topic == "flagellum" and context.get("速度") == context.get("游动耗能") == "上升":
        fallback = "鞭毛像小推进器。这次细胞游得更快，也用掉更多能量。撤销一次，看看两个数怎么变。"
    if pointing:
        context["指向"] = info["名称"]
    focus = info.get("名称", {"origin": "最早的生命", "evolution": "演化"}.get(topic))
    packet = {"规范问题": intent, "主题": focus, "游戏状态": context, "游戏资料": info, "教学卡": fallback}
    return packet, fallback


def payload(provider, packet, *, picture=None, detailed=False):
    content = json.dumps(packet, ensure_ascii=False)
    if picture:
        content = [{"type": "text", "text": content},
                   {"type": "image_url", "image_url": {"url": "data:image/jpeg;base64," + picture}}]
    body = {"messages": [{"role": "system", "content": SYSTEM},
                         {"role": "user", "content": content}],
            "max_tokens": 460 if detailed else 220}
    if provider == "qwen":
        body.update(model="qwen3-vl-plus" if picture else "qwen-plus", enable_thinking=False)
    elif provider == "deepseek":
        body.update(model="deepseek-flash", thinking={"type": "disabled"})
    else:
        raise ValueError("未知服务")
    return body


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


def ask(provider, packet, *, prefs=None, system=SYSTEM, picture=None, detailed=False):
    if provider == "qwen":
        workspace = prefs["workspace"] if prefs else os.environ.get("DASHSCOPE_WORKSPACE_ID", "")
        if not re.fullmatch("[A-Za-z0-9-]{1,63}", workspace):
            raise ValueError("业务空间未配置")
        url = f"https://{workspace}.cn-beijing.maas.aliyuncs.com/compatible-mode/v1/chat/completions"
        secret = prefs["key"] if prefs else os.environ.get("DASHSCOPE_API_KEY")
    elif provider == "deepseek":
        url = "https://api.deepseek.com/chat/completions"
        secret = prefs["key"] if prefs else os.environ.get("DEEPSEEK_API_KEY")
    else:
        raise ValueError("未知服务")
    if not secret:
        raise ValueError("未配置密钥")
    body = payload(provider, packet, picture=picture, detailed=detailed)
    body["messages"][0]["content"] = system
    req = urllib.request.Request(url, json.dumps(body).encode(),
                                 {"Authorization": "Bearer " + secret, "Content-Type": "application/json"})
    with urllib.request.build_opener(NoRedirect).open(req, timeout=22 if picture else 10) as res:
        reply = json.loads(res.read(65536))["choices"][0]["message"]["content"].strip()
    if not reply or len(reply) > (320 if detailed else 120) or re.search(r"https?://|www\.|电话号码|家庭住址|真实姓名|微信号", reply):
        raise ValueError("回复不符合课堂格式")
    return reply


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("scene", choices=SCENES, nargs="?", default="food")
    parser.add_argument("question", nargs="?", default="这是什么？")
    parser.add_argument("--provider", choices=["qwen", "deepseek"], default="qwen")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--preview", action="store_true")
    mode.add_argument("--send", action="store_true", help="经家长确认后发送合成场景与教学卡，可能计费")
    args = parser.parse_args()
    packet, answer = prepare(SCENES[args.scene], args.question)
    label = "本地教学卡"
    if packet and args.preview:
        print(json.dumps(payload(args.provider, packet), ensure_ascii=False, indent=2))
    if packet and args.send:
        try:
            answer = ask(args.provider, packet)
            label = args.provider
        except (OSError, ValueError, KeyError, TypeError, IndexError, AttributeError):
            label = "接口未成功，回退本地教学卡"
    print(f"模拟场景 {args.scene} · {label}\n{answer}")
