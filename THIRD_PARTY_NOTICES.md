# Third-party notices

The online setup downloads private [Node.js 24.24.0](https://nodejs.org/dist/v24.24.0/) and [Astral Python Build Standalone CPython 3.12.16](https://github.com/astral-sh/python-build-standalone/releases/tag/20261215) archives. These retain upstream license files and third-party terms. Speech, PDF and Office tools download separate wheels from PyPI, listed with SHA-256 hashes in tools/speech.lock and tools/documents.lock. Retain the upstream licenses in each installed distribution. The setup executable contains the Shruti source archive only and does not redistribute these downloads.

Large textbook extraction uses [pypdfium2](https://pypi.org/project/pypdfium2/5.15.2/) 5.15.2 with PDFium, installed separately. Retain the distribution's bundled licenses and third-party notices. The application source license does not cover this runtime or the user's textbooks.

Optional PDF study uses [pypdf](https://pypi.org/project/pypdf/7.3.1/) 7.3.1 (BSD-3-Clause), installed separately. Keep the LICENSE in the installed distribution's licenses folder.

Shruti's original source is MIT licensed. This source distribution does not
redistribute model weights or downloaded dependency binaries. Setup obtains
unmodified upstream components under the licenses below. Retain the supplied
licenses and notices if creating a distribution containing those components.
The GCC runtime exception and Winpthreads terms are distinct from Shruti's MIT
license; they must not be relabeled as MIT. No hosted voice model or recording
is included. The orb is rendered by the project's original C# drawing code,
without downloaded artwork or a proprietary logo asset.

## Local AI components

- Optional local vision uses [Qwen3.5-0.8B](https://huggingface.co/Qwen/Qwen3.5-0.8B) under Apache 2.0, via [Unsloth GGUF files](https://huggingface.co/unsloth/Qwen3.5-0.8B-GGUF/tree/6ab461498e2023f6e3c1baea90a8f0fe38ab64d0). `Setup-Vision.ps1` downloads the Q4_K_M model and F16 image projector separately. Neither is included in this source distribution.

- **llama.cpp b11510**, official Windows CPU build, MIT license: https://github.com/ggml-org/llama.cpp/releases/tag/b11510
  - Archive: llama-b11510-bin-win-cpu-x64.zip
  - SHA-256: e56a5c6713751e5b5943271558a8abe46e83e0602232ba32a71d2dea789d8fe9
  - License: licenses/llama.cpp-LICENSE.txt; OpenMP notice included in runtime/LICENSE-LLVM-OpenMP.
- **Qwen2.5-1.5B-Instruct-GGUF**, official Qwen model, Apache 2.0: https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF
  - File: qwen2.5-1.5b-instruct-q4_k_m.gguf
  - Size: 1,117,320,736 bytes
  - SHA-256: 6a1a2eb6d15622bf3c96857206351ba97e1af16c30d7a74ee38970e434e9407e
  - License: licenses/Qwen-LICENSE.txt.

Both checksums were verified after downloading from the official release/model repository. These are third-party components, not models trained by the Shruti project. Windows speech and UI components are supplied by the operating system.

## Offline speech

- **Vosk 0.3.45**, Apache 2.0, official Windows build: https://github.com/alphacep/vosk-api/releases/tag/v0.3.45
  - vosk-win64-0.3.45.zip: SHA-256 F1DCC9CCA460630F81EA8F71794F69C80BED6556D2A4E6237B5785E1D2DFF34B
  - License: licenses/Vosk-LICENSE.txt. The archive also supplies GCC/MinGW runtime DLLs; see licenses/GCC-GPL-3.0.txt, licenses/GCC-Runtime-Exception.txt, and licenses/Winpthreads-COPYING.txt. Corresponding runtime sources are maintained at https://gcc.gnu.org/ and https://www.mingw-w64.org/.
- **vosk-model-small-en-us-0.15**, Apache 2.0, Alpha Cephei English model: https://alphacephei.com/vosk/models
  - Model archive: https://alphacephei.com/vosk/models/vosk-model-small-en-us-0.15.zip
  - SHA-256 30F26242C4EB449F948E42CB302DD7A686CB29A3423A8367F99FF41780942498
  - Original copyright and model notes are retained in models/vosk-model-small-en-us-0.15/README.

Vosk checksums were recorded from the HTTPS downloads for reproducible setup; no independent upstream checksum was supplied by the release metadata. The original models and native binaries are unmodified.

## Streaming audio

- NAudio 2.2.1 (Core, WinMM, Wasapi), MIT: https://github.com/naudio/NAudio/tree/v2.2.1. License: licenses/NAudio-LICENSE.txt. Pinned NuGet archive hashes are recorded in setup.ps1. Core/WinMM provide playback; Wasapi supports diagnostic fixture encoding.
- Inworld TTS-2 is an external hosted service, not bundled open-source model weights. Account terms apply.
- Node.js 22+ runs the local companion; use your installed distribution and its license.

## Unreleased local wake recognition

System.Speech/SAPI and the installed Windows English recognition engine are operating-system components used for the custom wake grammar; they are not redistributed or licensed as Shruti code. No third-party wake model/library is bundled. Vosk remains the question recognizer. See [Microsoft’s audio-stream recognition API](https://learn.microsoft.com/en-us/dotnet/api/system.speech.recognition.speechrecognitionengine.setinputtoaudiostream) and [Vosk vocabulary adaptation](https://alphacephei.com/vosk/lm).

## Weather data service

The optional weather action uses Open-Meteo hosted geocoding and forecast APIs. No weather dataset or service implementation is bundled. Forecast data are supplied under CC BY 4.0; spoken forecasts identify Open-Meteo as their source. Free hosted API access is limited to eligible non-commercial use and rate limits. Commercial users must review the provider terms separately. Documentation and attribution: https://open-meteo.com/en/docs and https://open-meteo.com/en/terms . These data/service terms do not change the MIT license of Shruti original code.

Optional whisper.cpp and Whisper model weights use the MIT license. Obtain whisper.cpp Windows binaries from https://github.com/ggml-org/whisper.cpp/releases/tag/b5907 and the base.en model from https://huggingface.co/ggerganov/whisper.cpp. The project does not bundle these downloaded files in source releases. Preserve the upstream license when packaging a runtime. Whisper recognizes speech locally.

The optional GPU transcription runtime is the upstream b5907 whisper-bin-win-cuda-12.4.0-x64.zip release from https://github.com/ggml-org/whisper.cpp/releases/tag/b5907. CUDA/cuBLAS components remain subject to NVIDIA's terms and must not be relabeled as MIT. The local runtime is excluded from the source repository and no binary redistribution is made by this change. The quantized Whisper large-v3-turbo model is from https://huggingface.co/ggerganov/whisper.cpp/blob/main/ggml-large-v3-turbo-q5_0.bin. Retain upstream notices when distributing components.

## Local Heart speech

See [Kokoro provenance and hashes](docs/LOCAL_VOICE_AUDITION.md). Kokoro ONNX, models, voice files, ONNX Runtime, SoundFile, eSpeak NG and Python dependencies are installed separately. Their own licenses and terms apply. No runtime, model, sample or voice pack is redistributed.
