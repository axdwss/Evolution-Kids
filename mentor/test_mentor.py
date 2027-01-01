import json
import os
import unittest
from unittest.mock import patch

import mentor as m


class MentorChecks(unittest.TestCase):
    def test_context(self):
        for name, expected in (("food", "葡萄糖"), ("growth", "磷酸盐"), ("swim", "鞭毛")):
            packet, answer = m.prepare(m.SCENES[name], "这是什么？")
            self.assertEqual(packet["游戏状态"]["指向"], expected)
            self.assertIn(expected, answer)

    def test_ambiguous(self):
        for name in ("mixed", "empty"):
            self.assertIsNone(m.prepare(m.SCENES[name], "这是什么？")[0])
        self.assertIsNone(m.prepare({"stage": "微生物", "hover": ["iron"]}, "这个是啥")[0])

    def test_card_data(self):
        for key in m.CARDS:
            self.assertIsInstance(m.facts(key), dict)
        self.assertEqual(m.facts("glucose")["游戏过程产生"], ["ATP"])
        self.assertIn("阳光", m.facts("chromatophore")["游戏过程需要"])
        self.assertIn("没有光", m.prepare(m.SCENES["dark"], "光合作用怎么了")[1])
        self.assertIn("科学家还在研究", m.prepare(m.SCENES["empty"], "第一个细胞怎么来的")[1])

    def test_privacy(self):
        state = dict(m.SCENES["food"], save_path="TEST_PRIVATE", species="TEST_PRIVATE",
                     light="TEST_PRIVATE", atp=12345, screenshot="TEST_PRIVATE")
        packet, _ = m.prepare(state, "TEST_PRIVATE，为什么没力气？")
        self.assertIsNotNone(packet)
        for provider in ("qwen", "deepseek"):
            body = json.dumps(m.payload(provider, packet))
            self.assertNotIn("TEST_PRIVATE", body)
            self.assertNotIn("12345", body)

    def test_compare(self):
        packet, _ = m.prepare(m.SCENES["food"], "葡萄糖和能量有什么关系？")
        self.assertIn("关系", packet["规范问题"])
        self.assertIn("可能", m.prepare(m.SCENES["food"], "为什么游不动？")[1])
        self.assertIn("撤销", m.prepare(m.SCENES["swim"], "鞭毛耗能量吗？")[1])

    @patch.dict(os.environ, {}, clear=True)
    @patch("urllib.request.build_opener")
    def test_no_credentials(self, build):
        for provider in ("qwen", "deepseek"):
            with self.assertRaises(ValueError):
                m.ask(provider, {})
        build.assert_not_called()

    @patch.dict(os.environ, {"DASHSCOPE_WORKSPACE_ID": "demo", "DASHSCOPE_API_KEY": "stub",
                             "DEEPSEEK_API_KEY": "stub"}, clear=True)
    @patch("urllib.request.build_opener")
    def test_api_mock(self, build):
        send = build.return_value.open
        stream = send.return_value.__enter__.return_value
        stream.read.return_value = json.dumps({"choices": [{"message": {"content": "观察一下。"}}]}).encode()
        for name, expected in (("qwen", "qwen-plus"), ("deepseek", "deepseek-flash")):
            self.assertEqual(m.ask(name, {}), "观察一下。")
            self.assertEqual(json.loads(send.call_args.args[0].data)["model"], expected)
        stream.read.return_value = b'{"choices":[{"message":{"content":"https://example.com"}}]}'
        with self.assertRaises(ValueError):
            m.ask("qwen", {})
        send.side_effect = TimeoutError()
        with self.assertRaises(TimeoutError):
            m.ask("deepseek", {})


if __name__ == "__main__":
    unittest.main()
