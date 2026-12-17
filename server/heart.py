import os
for key in ('INWORLD_API_KEY','GEMINI_API_KEY','OPENROUTER_API_KEY','SHRUTI_SESSION_TOKEN'):
    os.environ.pop(key, None)
import asyncio, io, json, sys
from pathlib import Path
import onnxruntime as ort
import soundfile as sf
from kokoro_onnx import Kokoro

async def main():
    root = Path(__file__).resolve().parent.parent
    text = json.loads(sys.stdin.read())['text']
    if not isinstance(text, str) or not text.strip() or len(text)>20000:
        raise ValueError('Invalid speech input')
    options = ort.SessionOptions()
    options.intra_op_num_threads = 4
    session = ort.InferenceSession(str(root/'models/kokoro/kokoro-v1.0.onnx'), sess_options=options, providers=['CPUExecutionProvider'])
    engine = Kokoro.from_session(session, str(root/'models/kokoro/voices-v1.0.bin'))
    async for samples, rate in engine.create_stream(text, voice='af_heart', speed=0.96, lang='en-us'):
        buffer = io.BytesIO()
        sf.write(buffer, samples, rate, format='MP3')
        sys.stdout.buffer.write(buffer.getvalue())
        sys.stdout.buffer.flush()

if __name__ == '__main__':
    try: asyncio.run(main())
    except Exception:
        sys.stderr.write('Local Heart synthesis failed.\n')
        sys.exit(1)
