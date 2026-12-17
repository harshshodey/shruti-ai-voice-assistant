# Testing

## Family memory and hands-free acceptance

Run these from the built application folder in Windows PowerShell. Each check uses a temporary family profile and stops before WhatsApp navigation. The second check uses synthesized speech and requires the local recognition models.

```powershell
foreach ($mode in 'conversation-family', 'conversation-family-voice') {
    $report = Join-Path $env:TEMP ("shruti-" + [guid]::NewGuid() + ".txt")
    $check = Start-Process .\Shruti.exe -ArgumentList "--$mode-test", ('"' + $report + '"') -Wait -PassThru
    if ($check.ExitCode -ne 0) { throw "Check failed. See $report" }
    Get-Content -LiteralPath $report
}
```

For a real microphone check, start Shruti normally. Use a relationship you want Shruti to remember. Skip saving if the current information is already correct.

1. Say “Hey Shruti, what is my father's name?” If unknown, answer “His name is …” with the actual name. Wait for the spoken response.
2. Say “Hello Shruti, my father's WhatsApp contact is …” with the exact saved contact label. This saves a separate calling name.
3. Restart Shruti. Say “Okay Shruti, what is my father's name?” Then press Left Alt and ask “What is my father's WhatsApp contact?” Verify each answer separately without calling anyone.
4. Ask for a long explanation. Interrupt with “Stop.” Check that playback stops, the orb settles, and normal conversation nearby does not wake Shruti.
5. If anything fails, use Ctrl+Shift+F12 to compare what Shruti heard with what it did. Remove personal information before sharing any report.

Run \`--conversation-research-test\` for offline safety and routing checks, \`--conversation-research-voice-test\` for synthetic transcription and \`--conversation-research-live-test\` for three public questions through web search and local Qwen. Pass a private report path after each flag. Live results change with the search index and website availability. Inspect the answers and links for relevance. These checks do not certify every claim, open links, or test audible playback.

## Unreleased action routing checks

After a Windows build, run `--conversation-actions-test` with a private report path. It checks wake-prefix/polite timer forms, an actual Vosk synthetic timer utterance, encrypted fact persistence/recall/deletion, unknown-fact handling, fixed music destinations, URL escaping and preservation of ordinary Google search. It uses temporary public fixture names, never real personal memory, microphone capture or provider requests.

`--conversation-timer-live-test` through the secure launcher exercises the actual form, a real three-second countdown, zero AI requests, fresh Chloe confirmation, complete Windows PCM delivery and one timer-expiry callback. It does not prove visible Windows notification delivery or subjective audibility. `--conversation-music-launch-test` opens the YouTube Music home page via the real desktop action and checks only Windows launch acceptance; it does not prove page load or song playback.

## Credential-free checks

Use Node.js 22+ from the repository root:

```powershell
node --test server/server.test.mjs server/openrouter.test.mjs server/security.test.mjs server/heart.test.mjs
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

## Unreleased wake feature

See [wake diagnostics and human acceptance](WAKE_WORD.md#checks-and-evidence). The wake branch adds `--wake-policy-test`, `--wake-recognition-test`, `--wake-controls-test`, `--wake-standby-rearm-test`, `--wake-microphone-test` and `--wake-pipeline-live-test`. Background wake capture is disabled by default in unrelated diagnostic modes; only the explicit wake tests enable it. Their on/off checks do not change the user’s saved privacy preference. Do not relabel synthetic wake audio as physical human speech.

## Unreleased conversation regressions

`--conversation-regression-test` checks rejected/empty/stale/duplicate hypotheses, word confidence, final-only interruption, actual-PCM echo controls, local completion validation, general duration conversions and a longer Vosk fixture with a one-second pause. It uses installed Windows speech synthesis only to make test input in memory; assistant output remains Chloe.

`--conversation-failure-test` drives the real form with simulated model timeout, late cancellation-ignoring generation, a newer listening turn, and a local HTTP TTS failure. These are simulated failure checks, not live provider evidence.

`--conversation-brain-live-test` sends five fixed public prompts to the selected real brain: weather forecast, Windows, 32 seconds, RAM and a contextual RAM follow-up. It writes actual answers and elapsed times to the requested private report. Inspect the text; passing keyword checks alone cannot establish factual quality.

Run `--conversation-audio-live-test` through the secure launcher for the same five prompts in one form, with exact generated-text-to-TTS checks, fresh audio, full decoded/device-delivered byte equality and final silence. `--conversation-echo-live-test` feeds actual freshly generated Chloe PCM back as a controlled microphone echo; it must yield exactly one answer, zero interruptions and no phantom follow-up. `--real-mic-playback-test` separately captures the actual microphone during fresh playback and the follow-up window. Neither injected input nor device completion establishes human speech accuracy or subjective audibility. Also run the existing `--voice-interruption-live-test` so echo rejection cannot silently disable interruptions.

See [diagnosis and limits](CONVERSATION_FIXES.md). After automated checks, repeat the three reported questions with your own voice, remain silent after Chloe, then test a real interruption and a new wake phrase. Do not publish these changes as verified for a person's room until that acceptance check succeeds.

`--conversation-ambient-test` captures ten seconds from the actual microphone with no Shruti generation or playback. It reports only levels, accepted word/segment counts and confidence, without saving speech text or recordings. Use it to distinguish ambient input from a playback-only problem. The room test now stops on the first extra AI request instead of letting unexpected input consume repeated TTS requests.

## 2026-11-21 source publication checks

The isolated Windows build and 16 desktop diagnostic modes passed: action routing, conversation regression/failure, timer, self-test, orb, turn policy, completion regression, playback drain, Gemini/OpenRouter mocked contracts, model action policy, wake policy/controls/recognition and empty-wake-turn recovery. Both installed English recognition engines loaded their appropriate grammar. All 38 mocked-backend tests passed. These tests do not resolve the observed human wake/room failures. No new live cloud-model comparison or stable binary release is claimed.

Local reminder checks use --conversation-reminder-test with a diagnostic report path. They verify encrypted persistence, missing times, overdue delivery and duplicate prevention using an injected clock.

The strict wake verification experiment passed the ordinary-speech negative corpus and the Hey Shruti handoff, but the full positive test failed at Hello Shruti because unrestricted decoding produced hello sweetie. This is an unresolved sensitivity issue. Physical mouse activation of WhatsApp Voice call has geometry checks; an actual connected call has not been verified. Build success is not end-to-end call success.

Wake recovery removed the experimental independent Vosk check after real logs showed repeated high-confidence Windows wake results rejected by that check. The startup-hidden change stays in place. The earlier strict-verification experiment is historical and is no longer used by the running detector.

Local final transcription checks use --conversation-whisper-comparison-test. The protected companion launcher can run --conversation-whisper-timer-live-test for synthesized audio through Vosk endpointing, Whisper, real countdown, fresh Chloe and complete Windows playback. --conversation-whisper-call-navigation-test exercises the same recognition path through actual WhatsApp contact/button verification and fresh Chloe, while deliberately disabling the final call click. These do not establish microphone accuracy or a connected call. The surname Taylor remained misspelled in the synthesized comparison; first-name Daniel worked with local contact vocabulary hints.

Recovery on 2026-11-26 found repeated microphone queue saturation in real application logs with the larger Vosk model. A 7.65-second synthetic sample decoded in 1.06 seconds on the small model and 5.87 seconds on the larger model on this laptop. The small model is again the real-time default. A ten-second actual microphone observation read 105 frames with no accepted speech. A subsequent synthesized call test passed Vosk endpointing, Whisper final text, actual contact/button verification and fresh complete Chloe output with zero AI requests. The phone-position check now handles Chromium returning the verified document rather than the child button from hit testing. That test still did not click the final call button.

On 2026-11-26 the user authorized one live audio call to the configured test contact. The actual WhatsAppCalling.Run handler activated the voice-call button, WhatsApp displayed Calling followed by an in-call timer, and the call was ended using its visible hang-up control. The call history recorded 17 seconds. The initial browser microphone permission prompt cleared before connection. This verifies the final browser call action and a connected call. It does not verify recognition of the user's microphone speech. The temporary one-call diagnostic entry was removed afterward to avoid leaving a hardcoded calling test in the application.

Recovery for disappearing turns found IOException during local speech refinement before command routing. The local recognizer now runs from its runtime directory, records only exit/category/input-completion metadata for broken pipes, accepts a successful result only if all PCM was written, and retries one incomplete pipe attempt. Original microphone failure was not reproduced by synthesized comparisons. Failure UI remains visible in RECOVERY briefly and avoids repeated TTS retries after a TTS failure. The local HTTP failure lifecycle test passed. The shortcut and executable use shruti.ico rendered from AssistantOrb, preserving the launcher arguments.
On 2026-11-28, actual disappearing-turn logs showed a nonempty Vosk partial followed by an empty final; local Whisper refinement was incorrectly gated on an accepted Vosk final. CaptureTurn now allows independent local refinement of buffered speech with voice activity and a recognition hypothesis before submission. --conversation-whisper-rejected-call-test deliberately rejects the Vosk final and checks one Whisper recovery, direct WhatsApp routing (zero AI requests), actual contact/audio-button verification, fresh Chloe synthesis and complete Windows device delivery. It passed on the updated build. It disables the final call click; physical microphone accuracy and a new connected call are not verified by this test.

Chrome discovery now enumerates Chrome windows instead of relying on one MainWindowHandle per process, with a bounded foreground retry for lazily exposed WhatsApp tabs. Contact selection uses native window ownership and visible control bounds rather than Chromium's unreliable UIA child hit-test. Exact official URL, unique contact, selected composer and Voice call button checks remain required. Forced contact search/navigation passed without placing a call. Search/prepare diagnostics now return a failing process exit code on errors instead of swallowing exceptions into a successful report. Build, command contracts, conversation regression and simulated failure lifecycle passed. No claim of physical-microphone or human-audibility validation is made.
Follow-up verification on 2026-11-28: polite command parsing now accepts wake-word commas, trailing please, and explicit I want you to requests. Contract tests preserve negation/question rejection and test bounded stale-UI selection recovery, cancellation, and no retry after the final call stage. Local Whisper transcribed the longer synthetic request as "Hey Shruti, could you please call him Anshu on WhatsApp?". Alias resolution now tolerates whitespace splitting only for a uniquely matching configured contact; ambiguous mappings fail. The --conversation-whisper-polite-call-test passed through actual Vosk/Whisper, WhatsApp chat/button verification, fresh Chloe and complete device delivery (490752 PCM bytes), with zero AI requests and final call clicking disabled. The shorter request, timer and reminder comparison routes passed; Taylor was still transcribed as chavela, an unresolved surname-recognition limitation. Physical microphone recognition and a new connected call were not verified in this follow-up.

Ctrl+Shift+F12 now opens the local Last heard dialog independently of the tray menu. Registration is limited to the normal app, uses no-repeat, and is released on disposal. Opening it stops the current conversation and pauses wake listening until dismissed. The real shortcut and dialog were verified through Windows UI on 2026-11-28; build and conversation regression passed. Recognized words remain in memory only and clear when the app restarts.

Wake investigation on 2026-11-28 found the running microphone healthy but candidate scores around 0.75 rejected by the configured 0.80 threshold. Configuration now uses 0.72 aggregate confidence while retaining 0.65 per-word confidence and exact phrase matching. A one-millionth tolerance avoids rejecting a float representation of exactly 0.65 against the double setting. Policy, configured-sensitivity synthetic ordinary-speech rejection, and form wake controls passed. This does not establish human wake accuracy or real-room false-positive rates.

Other-contact follow-up: exact row matching now accepts WhatsApp's View status accessibility prefix while rejecting longer distinct contact names. Contract tests and build passed; no call to another contact was placed. Ctrl+Shift+F12 retains the most recent call request and outcome in memory separately from later conversation. The user confirmed a real Daniel call succeeded; other-contact speech recognition and calling remain unverified.

Ma recognition investigation: local speech-vocabulary.json supports validated name hints independently of contact mappings. It remains in the user's local application data and is ignored by Git. Two synthesized Ma call phrases decoded correctly with local Whisper and routed to the call handler; the reported garbled sentence is covered by a negative calling regression. Build and calling contracts passed. No actual Ma call or human-microphone accuracy was verified.
Speech model comparison on 2026-11-28 downloaded upstream whisper.cpp small.en (487614201 bytes), SHA256 c6138d6d58ecc8322097e0f987c32f1be8bb0a18532a3f88f734d1bbf9c41e5d. Six synthesized prompts were transcribed by both real local models: base.en took 1.73-2.48s; small.en took 5.57-8.19s. Small corrected Taylor, but rendered Call Ma as kalma and joined Priya Sharma. Therefore base.en remains selected. These are synthetic results, not human accent/microphone acceptance. speech-settings.json selects the installed model explicitly; downloaded weights remain ignored.

Import-ShrutiContacts.ps1 supports a bulk Google Contacts CSV export using Name, Full Name, or First/Given and Last/Family Name headers. Example: .\Import-ShrutiContacts.ps1 -CsvPath C:\path\contacts.csv. Keep the export outside the repository. The importer retains names only in the local application-data contact map, preserves existing aliases, backs up the old map, and skips unsupported/decorated names without stripping them. It does not import phone numbers, place calls, or guarantee that Google names equal WhatsApp names. An isolated 1000-name fixture passed initial import, duplicate import and phone-field exclusion. The user's real contacts have not been imported. Bulk matching does not feed all 1000 names into every speech prompt; recognition hints remain bounded and errors still require clarification.

GPU transcription verification on 2026-11-28: RTX 2050, 4096 MiB. The CUDA 12.4 runtime archive SHA256 was 34f872ce724ca1ff0a4afca481853e5ee74250f8cb22153e499f953562846039; quantized large-v3-turbo model SHA256 was 394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2. Both downloads matched upstream metadata. NVIDIA's compute-process query showed whisper-cli during inference. Six synthesized requests decoded correctly, ignoring casing and punctuation: Ma, Daniel Taylor, Priya Sharma, Rahul, a five-minute timer and a weekly reminder. Cold first request was 5.34 seconds; subsequent requests 1.23-1.34 seconds. Base.en took 0.97-1.42 seconds and misspelled Taylor. No human microphone accuracy is established by this comparison. Internal recognition timeout now reports an error instead of being mistaken for user cancellation. Timeout/cancellation, conversation regression and WhatsApp contract tests passed. Existing CPU runtime and models remain available for explicit rollback.

Final GPU pipeline test recovered deliberately rejected Vosk text, routed to WhatsApp and reached the navigation-only confirmation. Fresh Chloe synthesis then failed with upstream HTTP 402; no final call click occurred. Therefore this run does not pass end-to-end audible playback. No billing changes or alternate voice were introduced. Recognizer remains configured to GPU turbo; check real microphone transcription using Ctrl+Shift+F12 after a harmless spoken request.
# Scheduling increment — 2026-12-11

## Spoken confirmations and wake investigation — 2026-12-11

Actual user actions produced answer text, but the companion Inworld stream repeatedly returned HTTP 402 with zero audio chunks. Action and invalid-request results now request a short local Windows notification before TTS, and Ctrl+Shift+F12 still shows the most recent result. This does not restore Chloe speech. The exact Chloe voice remains selected and no replacement voice or billing change was introduced.

The wake detector recognizes Hey, Hello, Okay and OK Shruti in synthetic Windows SAPI/Vosk tests. The false-activation fixture (ordinary speech and Hey Shirley) also passed. A real-room failure is still reported by the user: Hey/Hello often miss, and unrelated conversation sometimes activates. A competing dictation grammar rejected the clear Hey synthetic fixture, so that experiment was removed. Wake candidate diagnostics now log only a fixed configured phrase label and numerical confidence, not the surrounding speech. A separate synthetic offline Whisper phrase probe transcribed Hey Shruti, Hello Shruti and Okay Shruti (rendered OkShruti), and rejected Hey Shirley/Hello there; it is diagnostic only and is not used as a production wake filter. No real microphone calibration has established new thresholds.

`--conversation-scheduling-test` passed: encrypted alarm persistence/reload, one-shot expiry, daily/weekly commands, overdue coalescing, cancellation, duplicates, invalid/past times, negated action guards, calendar ICS escaping and UTF-8 folding, unsupported recurrence and missing-app error handling. Clock and calendar-launch callback were simulated; no online event was created. Temporary test files were removed.

Existing `--conversation-reminder-test`, `--timer-test`, `--conversation-regression-test` and `--conversation-whatsapp-contract-test` passed. `--conversation-timer-alarm-test` exercised actual Windows SoundPlayer start, stop and timeout; human audibility and physical dismissal were not confirmed. Microphone recognition of the new alarm/calendar commands and actual calendar app import remain manual acceptance checks. Inworld speech remains separately subject to the observed HTTP 402 account response.

### Personal memory checks

Run Shruti.exe with one switch and a writable report path per test. Use the same installation as the local models. All three tests use isolated temporary profiles.

- `--conversation-profile-test` checks encrypted persistence, deletion, legacy names, city and music selection, and cloud prompt exclusion.
- `--conversation-profile-voice-test` uses synthetic audio with local Whisper.
- `--conversation-profile-live-test` asks real local Qwen for a preference after reloading the test profile. It does not use cloud AI or play audio.

### Local intent checks

Run `Shruti.exe --conversation-intent-test report.txt` for cancellation, invalid output and scope guards. Use `--conversation-intent-live-test` for real local Qwen classification and `--conversation-intent-voice-test` to add generated speech through local transcription. Use a fresh report path per run. Both integration checks exercise alarm cancellation in a temporary encrypted store and check routing for other tasks. They do not use the microphone, play a reply or modify personal alarms.
