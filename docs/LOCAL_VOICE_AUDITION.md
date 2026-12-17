# Local English voice audition

Three fixed public samples were generated on this laptop with Kokoro ONNX 0.4.9, CPU inference, speed 0.96: af_heart, af_bella and af_nicole. No microphone recording, API credential or paid service was used. Output files were checked for nonempty finite audio and written as 16-bit WAV. Human preference and listening quality remain to be assessed.

Historical audition. The current default is [Heart](HEART_VOICE.md).

Upstream model and voices: https://github.com/thewh1teagle/kokoro-onnx/releases/tag/model-files-v1.0

Downloaded artifact hashes (SHA-256; recorded locally, not asserted as an upstream signature):

- kokoro-v1.0.onnx: 7d5df8ecf7d4b1878015a32686053fd0eebe2bc377234608764cc0ef3636a6c5
- voices-v1.0.bin: bca610b8308e8d99f32e6fe4197e7ec01679264efed0cac9140fe9c29f1fbf7d

Model license: Apache-2.0, https://huggingface.co/hexgrad/Kokoro-82M
Inference wrapper: MIT, https://github.com/thewh1teagle/kokoro-onnx
The optional environment also includes eSpeak NG phonemization and other dependencies with their own licenses. Runtime/model folders stay ignored by Git; do not bundle them in a public binary release without reviewing and including applicable notices and license obligations.

Samples live outside this repository in the workspace's work/voice-samples directory. The isolated Python environment is under runtime/kokoro-python, and model files are under models/kokoro. These shared dependency directories may resolve through existing workspace junctions; original application source was not changed for this audition.
