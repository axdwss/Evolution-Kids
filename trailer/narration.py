"""Build the short film's Chinese narration with the installed Windows voice."""
import asyncio
import io
import json
from pathlib import Path
import wave
from winrt.windows.media.speechsynthesis import SpeechSynthesizer
from winrt.windows.storage.streams import DataReader

root = Path(__file__).resolve().parent

async def record():
    synth = SpeechSynthesizer()
    voices = [v for v in SpeechSynthesizer.all_voices if v.language.lower() == "zh-cn"]
    synth.voice = next((v for v in voices if "Xiaoxiao" in v.display_name or "Huihui" in v.display_name), voices[0])
    print(synth.voice.display_name)
    story = json.loads((root / "story.json").read_text(encoding="utf8"))
    cues = []
    for i, (_, first, second) in enumerate(story):
        for offset, words in [(1.07, first), (7.9, second)]:
            speed = 1.04
            for attempt in range(4):
                synth.options.speaking_rate = speed
                stream = await synth.synthesize_text_to_stream_async(words)
                reader = DataReader(stream)
                await reader.load_async(stream.size)
                data = bytearray(stream.size)
                reader.read_bytes(data)
                with wave.open(io.BytesIO(data)) as w:
                    rate = w.getframerate()
                    assert w.getnchannels() == 1 and w.getsampwidth() == 2
                    raw = w.readframes(w.getnframes())
                    duration = len(raw) / rate / 2
                if duration <= 6.1:
                    break
                speed *= duration / 5.96
            cues.append((15*i+offset, rate, duration))
            (root.parent/'logs'/f'line-{len(cues)}.pcm').write_bytes(raw)
    (root.parent/'logs'/'cues.json').write_text(json.dumps(cues))
    print(len(cues), max(d for _, _, d in cues))

asyncio.run(record())
