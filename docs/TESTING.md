# Testing

## Credential-free checks

Use Node.js 22+ from the repository root:

```powershell
node --test server/server.test.mjs server/openrouter.test.mjs server/security.test.mjs
python tools/check_release.py
```

Node tests start temporary local HTTP servers with injected/mock upstream responses. They check authentication/routing, privacy/price restrictions, complete output validation, retries, cancellation, stream ordering and error redaction. They do not prove real external model access or Chloe audio.

After building on Windows, create an output directory outside the source package and run `Shruti.exe` with a diagnostic mode and a report filename. Useful offline modes are `--self-test`, `--gemini-contract-test`, `--openrouter-contract-test`, `--model-action-policy-test`, `--turn-policy-test`, `--playback-drain-test` and `--orb-test`. Some contract/history checks expect the default Qwen selection. These are tests, not a second UI.

## Live service and hardware checks

Live tests use provider accounts and can consume their existing allowance. Never run them in public CI with committed credentials. The secure launcher can pass a diagnostic mode and report path without exposing the per-launch session token:

```powershell
.\Start-Shruti.ps1 -DiagnosticMode --openrouter-quality-live-test -DiagnosticReport "$env:TEMP\shruti-openrouter-result.txt"
```

For a shorter single-answer check, use `--openrouter-connection-live-test` or `--gemini-connection-live-test` with the same launcher arguments. These exercise the real form, fresh voice, output completion, speaking amplitude and final hidden idle without changing the saved provider.

Exit existing Shruti instances first. The five fixed public prompts cover definition, beginner explanation, contextual follow-up, storytelling and a practical plan. The mode explicitly tests OpenRouter while leaving the normal saved provider unchanged. It must produce nonempty real answers, fresh Inworld streams, equal decoded/delivered audio bytes, audio-driven speaking amplitude and final hidden idle. `--qwen-quality-comparison` uses the same prompts for actual local generation without TTS.

`--microphone-test` and `--capture-release-test` use the actual microphone and test capture/release; they do not establish that a human's words were accurately recognized. `--voice-interruption-live-test` injects synthetic speech frames through the production recognition/turn path and uses actual model/TTS/output. It demonstrates deterministic interruption handling, not acoustic performance in every room. `--action-followup-test` can open real Notepad and generate contextual spoken responses; review its preconditions and use a disposable test document.

For a human acceptance check, wear headphones, tap Left Alt, ask a normal question, and stop speaking for three seconds. Confirm one response begins without another keypress. While Chloe speaks, say a different request, then pause. Confirm she stops and answers it. Ask a contextual follow-up without another activation; confirm the orb stays visible throughout and hides only after finished playback and the empty follow-up window. Repeat with a long utterance. Describe exactly which hardware, input and provider were used.

## Evidence limits

The development machine completed five real OpenRouter/Chloe replies with complete Windows output delivery. One final prompt required timeout/provider-error retries. A recording-based Vosk/Qwen/fresh-Chloe pipeline passed separately. During release validation Gemini also passed its own complete fresh-Chloe playback/orb check, despite earlier high-demand failures. The hardened launcher passed real Qwen/Chloe deterministic voice interruption, follow-up and Notepad checks. See [VALIDATION.md](VALIDATION.md); a build or mock cannot substitute for live generation.

Windows audio-device completion is observable, while subjective audibility requires a person to listen. Clean-machine setup, physical keypress/accent/room acceptance and account-specific future availability must not be claimed without the corresponding test. Private comparative outputs/timings are not included in the public package.

Before push, stage only intended source, run `tools/check_release.py` again to inspect reachable Git history, inspect `git diff --cached`, and scan each package with `python tools/check_release.py --archive <zip>`. A separate local exact-value scan should check the actual configured credentials in memory without printing them.
