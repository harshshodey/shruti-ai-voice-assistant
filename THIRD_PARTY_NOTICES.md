# Third-party notices

Shruti's original source is MIT licensed. This source distribution does not
redistribute model weights or downloaded dependency binaries. Setup obtains
unmodified upstream components under the licenses below. Retain the supplied
licenses and notices if creating a distribution containing those components.
The GCC runtime exception and Winpthreads terms are distinct from Shruti's MIT
license; they must not be relabeled as MIT. No hosted voice model or recording
is included. The orb is rendered by the project's original C# drawing code,
without downloaded artwork or a proprietary logo asset.

## Local AI components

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
