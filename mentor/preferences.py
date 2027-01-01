"""Local parent controls. Credentials never go through the game client."""
import ctypes as c
import json
import os
from pathlib import Path
import re

SETTINGS = Path(os.environ["LOCALAPPDATA"]) / "EvolutionKids" / "mentor.bin"


class Blob(c.Structure):
    _fields_ = [("length", c.c_uint32), ("data", c.c_void_p)]


def protect(data, decode=False):
    buf = c.create_string_buffer(data)
    raw = Blob(len(data), c.cast(buf, c.c_void_p))
    out = Blob()
    api = c.windll.crypt32
    fn = api.CryptUnprotectData if decode else api.CryptProtectData
    if not fn(c.byref(raw), None, None, None, None, 1, c.byref(out)):
        raise c.WinError()
    try:
        return c.string_at(out.data, out.length)
    finally:
        c.windll.kernel32.LocalFree(c.c_void_p(out.data))


def read_settings():
    try:
        prefs = json.loads(protect(SETTINGS.read_bytes(), True))
        if isinstance(prefs, dict) and prefs["provider"] in ("offline", "deepseek", "qwen"):
            return prefs
    except (OSError, KeyError, ValueError, TypeError):
        pass
    return dict(provider="offline", key="", workspace="", narrate=True)


def configure():
    import tkinter as tk
    from tkinter import ttk, messagebox
    old = read_settings()
    root = tk.Tk()
    root.title("一滴水里的生命  ·  家长设置")
    root.resizable(False, False)
    root.option_add("*Font", ("Microsoft YaHei UI", 11))
    main = ttk.Frame(root, padding=24)
    main.pack()
    ttk.Label(main, text="谁来回答孩子的问题？", font=("Microsoft YaHei UI", 16, "bold")).pack(anchor="w")
    mode = tk.StringVar(value=old["provider"])
    for name, text in [("offline", "本地科普卡  ·  无需联网"), ("deepseek", "DeepSeek  ·  deepseek-flash"),
                       ("qwen", "阿里云百炼北京  ·  qwen3-vl-plus 看图 / qwen-plus 文字")]:
        ttk.Radiobutton(main, text=text, variable=mode, value=name).pack(anchor="w", pady=4)
    ttk.Label(main, text="API Key（同一服务留空可沿用原密钥）").pack(anchor="w", pady=(12, 2))
    key = ttk.Entry(main, width=50, show="*")
    key.pack(fill="x")
    ttk.Label(main, text="百炼业务空间 ID（仅千问需要）").pack(anchor="w", pady=(10, 2))
    workspace = ttk.Entry(main)
    workspace.insert(0, old["workspace"])
    workspace.pack(fill="x")
    narrate = tk.BooleanVar(value=old["narrate"])
    ttk.Checkbutton(main, text="自动朗读开场、发现和回答", variable=narrate).pack(anchor="w", pady=12)
    ttk.Label(main, text="F8 使用系统输入法，语音由输入法按其设置处理，可能联网。\n"
              "选「离线识别」才由游戏调用本地麦克风和 Vosk。\n"
              "联网提问会发游戏截图、问题、游戏状态和科普资料。可在提问框取消附图。\n"
              "可能产生费用。请提醒孩子别说姓名、住址或联系方式。\n"
              "密钥由当前 Windows 账户加密保存。切回本地并保存可清除密钥。",
              justify="left").pack(anchor="w")

    def save():
        choice = mode.get()
        secret = key.get().strip() or (old["key"] if old["provider"] == choice else "")
        space = workspace.get().strip() if choice == "qwen" else ""
        if choice != "offline" and not re.fullmatch(r"[!-~]{8,512}", secret):
            return messagebox.showwarning("无法保存", "请填写所选服务的 API Key。")
        if choice == "qwen" and not re.fullmatch("[A-Za-z0-9-]{1,63}", space):
            return messagebox.showwarning("无法保存", "请填写百炼北京的业务空间 ID。")
        data = dict(provider=choice, key=secret if choice != "offline" else "",
                    workspace=space, narrate=narrate.get())
        try:
            SETTINGS.parent.mkdir(parents=True, exist_ok=True)
            temp = SETTINGS.with_suffix(".tmp")
            temp.write_bytes(protect(json.dumps(data).encode()))
            temp.replace(SETTINGS)
        except OSError:
            return messagebox.showerror("保存失败", "请检查 Windows 用户目录能否写入。")
        messagebox.showinfo("已保存", "下次提问时生效。")
        root.destroy()

    ttk.Button(main, text="保存选择", command=save).pack(fill="x", pady=(16, 0))
    root.mainloop()


if __name__ == "__main__":
    configure()
