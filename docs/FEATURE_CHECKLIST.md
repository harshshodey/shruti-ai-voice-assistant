# Shruti capability checklist

Last updated 2026-12-17. These checks track Shruti's own features. Automated tests do not prove live voice recognition or cloud-service availability.

| Order | Capability | Current evidence | Next acceptance check |
| --- | --- | --- | --- |
| 1 | Timers | User confirmed ten-second timer rings. Automated checks cover named timers, compound durations, pause/resume, status and cancellation. | User verifies two named timers, status, cancellation and key dismissal. |
| 2 | Alarms | User confirmed real alarm ringing. Date/weekday/relative-day parsing, persistence and silent missed-alarm behavior pass simulated-clock tests. | Voice acceptance of future-date commands and targeted cancellation. |
| 3 | Recurring reminders | Automated scheduling, monthly rollover and deletion tests pass. | Voice creation/deletion and real notification delivery. |
| 4 | Calendar | Local add, list, rename, move, conflict detection, next event, targeted cancellation and draft export tested. Synthetic move and availability speech passed. | Real voice editing and separate cloud sync verification. |
| 5 | Calling | User confirmed WhatsApp calling. | More contact names and safe handling of multiple matches. Other call services not integrated. |
| 6 | Messaging | User confirmed WhatsApp messaging and the email draft workflow on 2026-12-13. Email requires manual review and sending. Gmail previews passed simulated tests. | Connect read-only Gmail and verify real previews. |
| 7 | Music | Live Chrome YouTube Music selection and Windows pause, resume, next, previous and title checks exercised with parsed text. A sponsored segment required manual interaction. | Test real microphone commands over music and other players. Spotify search needs manual selection. |
| 8 | Weather | City-based forecast handler exists. | Live named-city answer, ambiguous place and network failure. |
| 9 | News | Live India, technology, Nashik and cricket results and numbered follow-ups passed. Synthetic speech input passed. | Verify microphone, spoken delivery and opening a story in the browser. |
| 10 | Navigation | Chrome showed the Nashik to Pune route and restaurants in Nashik. Synthetic nearby and directions speech tests passed. | Check real microphone input and local positioning. Travel times are displayed in Maps only. |
| 11 | Lists/notes | Encrypted storage, read and removal tested. | Voice acceptance. |
| 12 | Smart home | Not connected; no compatible hardware inspected. | Choose actual devices/integration before promising control. |
| 13 | Routines | Morning, study, night and encrypted custom routines. Live Nashik weather and India news, synthetic speech input, simulated timer and isolated storage tests passed. | Verify real microphone, complete playback and optional music handoff with interruption. |
| 14 | Wake and transcription | Implemented; history of misrecognition. | Quiet/noisy room, false activations, varied accents and names. |
| 15 | Conversation and memory | Encrypted profile reload, update, deletion, synthetic voice recall and live local Qwen preference recall passed with isolated data. | Test spoken recall across real sessions and personalized morning playback. |
| 16 | Proactive alerts | Windows confirmed a test notification and reported live power status. Simulated calendar, reminder, battery, restart and idle checks passed. | Confirm normal use and optional spoken delivery. |
| 17 | Stopwatch | Real elapsed clock, simulated laps, pause, reset and five synthetic voice commands passed. | Verify live microphone and spoken lap times. |
| 18 | File search | Live Downloads PDF lookup, synthetic voice routing and isolated selection tests passed. | Check spoken selection with real microphone. |
| 19 | PDF study | Generated two-page PDF, real extraction, Qwen selection, Heart synthesis and Windows playback completion tested. | Verify real voice and a trusted study PDF. |
| 20 | Spoken PDF quiz | Synthetic commands, scoring, hints, answer isolation, session expiry, actual Windows form and local Heart playback with injected start and stop passed. | Verify microphone responses and question quality on personal notes. |
| 21 | Adaptive PDF review | Two isolated processes tested encrypted progress, repeat selection, simulated time, retirement and confirmed clearing. | Verify personal study sessions over several days. |
| 22 | Study planner | BCA and NIMCET commands, encrypted reload, topic rotation, 26 time budgets, synthetic recognition and sample local Heart playback passed. | Verify dates and microphone recognition in personal use. |
| 23 | Study coach | Real one-minute focus and local Heart break announcement, synthetic voice commands and simulated calendar checks. | Verify personal reminders and microphone controls. |
| 24 | Desktop productivity | Real PNG pixels and window state checks on a disposable form, isolated file moves and undo, six synthetic voice routes. | Check microphone commands and placement on the user's apps. |
| 25 | Browser controls | Domain parsing, synthetic commands, Chrome tab selection, count, confirmed close and new tab on disposable pages. | Check live microphone, Edge, page navigation, shortcut focus, restore, scrolling and Find. |
| 26 | Local screen reading | English OCR, region selection and Qwen questions on a sample window. | Check dense pages and unusual fonts. |
| 27 | Local vision | Synthetic speech, chart, flowchart, sample landscape and foreground chart capture. | Check microphone, spoken answer and complex images. |
| 28 | PDF study | Numbered chapters, revision notes, two and three PDFs, local Qwen, synthetic speech, stale file and expiry guards. | Try a real textbook and check the spoken response. |
| 29 | Study workspace | Five synthetic commands, site choices, two real temporary windows, restored bounds and skipped closed windows. | Check live microphone, installed apps, site loading and multiple monitors. |
| 30 | File management | Six synthetic phrases, assignment search, duplicate scan, safe folder names, expired previews, PDF moves and undo in temporary storage. | Test microphone with a disposable folder. Check the preview and cancel before moving personal files. |
| 31 | Document creation | Local Qwen drafts, four synthetic commands, Word, PowerPoint and Excel generation, file readback and repeated names. | Check live speech, rendering in Office and draft accuracy. |
| 32 | Document follow-ups | Four synthetic commands and five local files with matching section text. Checked expiry, topic changes and PDF routing. | Check live voice and Excel recalculation. |
| 33 | Editing recent drafts | Four synthetic edit requests and local Qwen output. Verified five deck versions, two Word files and an Excel tracker. | Check microphone, visual layout and factual accuracy. |
| 34 | Research assignments | Live web searches and local Word drafts for binary search and computer networks, three linked references each. Three synthetic voice requests. | Test microphone and Office layout. Review claims against the pages. |
| 35 | Textbook tutoring | Local 260-page textbook, two chapter lessons, concept retrieval, short-answer prompts and five-question mock review. Synthetic speech and separate grading checks. | Check real voice and verify extracted math against the page. |
| 36 | Past-paper analysis | Two public BCA papers, three synthetic NIMCET PDFs, three synthetic commands, counts, plan priorities, duplicates, stale selection and Word readback. | Check live voice and additional subjects. |
| 37 | Timed exam simulator | BCA and NIMCET mini exams, simulated deadlines, penalties, review, synthetic speech and injected WinForms Heart playback. | Verify microphone answers and real-time section notices. |
| 38 | Exam progress | Encrypted history, drill isolation, seven-day reports, readiness, synthetic commands and corruption protection. | Check personal study recommendations over time. |
| 39 | Full NIMCET practice | 120 distinct questions per paper, scoring extremes, section transitions, simulated timeout, history, retries and synthetic start commands. | Check microphone use over a full sitting and calibrate difficulty. |
| 40 | Maths tutor | Linear and quadratic equations, formula prompts, targeted practice, grading, synthetic speech and mock isolation. | Check live microphone recognition of spoken equations. |
| 41 | Visual maths lessons | Equation plots, worked calculations, labelled geometry examples, practice layout, rendered samples and synthetic voice commands. | Check spoken equations on the laptop microphone. |
| 42 | Handwritten equation reader | Local Qwen on synthetic strokes and handwriting-style text, input validation, review window, linear and quadratic solutions, synthetic voice routes. | Check a real notebook photo and microphone input. |
| 43 | Textbook maths | Local two-page PDF, direct selection, page reference, worked calculations, ambiguous inputs and synthetic voice commands. | Check a real textbook and the laptop microphone. |
| 44 | Coding tutor | Twelve exercise types, local answer checks, hints, score and review window. | Check microphone answers and review suggestions on BCA coursework. |
| 45 | Family contacts | Encrypted recall, separate WhatsApp names, updates, forgetting, synthetic speech and call target checks. | Verify microphone recognition and a user-initiated call. |

Google calendar sync requires separate application authorization. Heart is the local voice option. The earlier Inworld billing error remains separate.

Use Ctrl+Shift+F12 to inspect the recognized command and result.

Wake diagnostics log only fixed configured phrase labels and confidence, with no surrounding conversation text or recordings. Clear synthetic Hey/Hello/Okay/OK fixtures and unrelated-speech fixtures passed. Real human microphone recognition remains unresolved: synthetic pass does not establish that Hey and Hello work reliably or that nearby conversation never falsely activates. An attempted competing dictation grammar made the Hey fixture fail, so it was removed before deployment.

Checkpoint 1 manual sequence:

1. Say "Set a tea timer for two minutes."
2. Say "Set a study timer for three minutes."
3. Say "How much time is left on my tea timer?" Check the notification or Ctrl+Shift+F12 if Chloe cannot speak.
4. Say "Pause my tea timer," wait, and ask for its remaining time; it should not decrease while paused.
5. Say "Resume my tea timer," then "Cancel my study timer."
6. Let tea expire; its notification should name tea. Press a physical key to silence the beep. Study must not ring.

Do not mark this checkpoint fully voice-accepted until the user reports the results.
