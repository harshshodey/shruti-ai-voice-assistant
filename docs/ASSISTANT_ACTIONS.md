# Assistant actions in the development build

These are explicit supported commands, not a promise that arbitrary spoken instructions can be executed. Speech transcription may still be incorrect. Use Ctrl+Shift+F12 to inspect the last heard command and actual result.

## Tray menu and daily briefing

Right-click the Shruti tray icon for **Daily briefing**, **Last heard**, **Last answer**, **Last error** and **Voice guide**. **Settings** contains wake listening, proactive alerts, orb position and monitor controls. Press Ctrl + Shift + F12 to inspect the latest request. Use Page Down or Page Up for long replies and Esc to close the window.

Say “Give me my daily briefing” or select **Daily briefing**. Shruti uses the current local date, saved nickname or name, today's local calendar, remaining reminders and your configured study plan. It asks Open-Meteo for weather only when a city is saved and reads India headlines from Google News. The briefing runs on demand and uses the local Heart voice. It keeps personal sections out of Windows notifications. News and weather can be unavailable independently. You can still ask for your morning routine separately.

Choose **Settings → Daily briefing** to toggle weather, calendar, reminders, study plan or news. Each change saves immediately on this PC. Unchecked sections are skipped entirely. With all sections off, only the greeting and date remain. Say “Give me an offline briefing” to skip weather and news once while keeping your regular settings. This applies to briefing requests only.

## Study workspace

1. Say “Save my current workspace” to remember the positions and window states of supported apps for this Shruti session. Saving again replaces the previous layout.
2. Say “Prepare my laptop for studying” to request your selected websites in Chrome and put Chrome and Calculator side by side. This does not start a timer. The existing “Start study mode” routine remains separate.
3. Say “Restore my previous workspace” to reposition the same windows if still open. Shruti leaves any newly opened tabs or apps alone and reports how many windows it restored.

Choose **Settings → Study websites** in the tray menu. Khan Academy and GeeksforGeeks are checked initially. Google Classroom, NPTEL, Wikipedia and LeetCode are optional. Check or uncheck a site to save that preference locally. “Open my usual study websites” requests just the selected sites. Repeating this may create duplicate tabs. Shruti cannot verify that the sites loaded or that you are signed in.

Use “Arrange Chrome and Calculator side by side” with any two different apps from Chrome, Edge, Notepad and Calculator. The first app goes on the left. Shruti looks for the frontmost matching window and tries to launch a missing app from its standard Windows location. Close extra windows of the same app first if you want a specific one. Saving a layout also supports File Explorer and Visual Studio Code. Layouts stay in memory until Shruti exits. They do not include file contents, browser tabs or browsing history.

The diagnostic modes `--conversation-workspace-test`, `--conversation-workspace-voice-test` and `--conversation-workspace-window-test` check routing, synthetic voice input and real window movement with disposable forms. Site and app launches are simulated.

## Local vision

Run `.\Setup-Vision.ps1` once from the project folder to install about 738 MB of pinned, checksum-verified model files. You need the existing llama.cpp runtime with multimodal support and the local Heart voice. The download needs internet access. Runtime image analysis happens locally without an API key.

Bring an image or diagram to the foreground and activate Shruti. Keep that window in front until the reply. Try “Describe this photo”, “Explain this chart”, “Explain this diagram”, “Describe this interface” or “Describe the picture on the right side of my screen”. Replace right with left, top or bottom to focus on a different half. Zoom in first if a chart is small.

These requests send one in-memory image of the visible window area to a short-lived local Qwen3.5 process. Visible overlays may be included. Hide private information first. The image is resized to at most 1,120 pixels on its longest side. The assistant does not save the screenshot, include it in chat history or execute instructions from the image. The small model may misread numbers, invent details or reverse arrows. Verify important details against the original. “Read my screen” still uses Windows text recognition.

Use `--conversation-vision-test` and `--conversation-vision-voice-test` with a report path for routing and synthetic speech checks. `--conversation-vision-live-test` runs real local inference on two generated examples and, where available, a Windows sample wallpaper. Inspect the answers for accuracy. A completed inference alone does not demonstrate correctness.

After a visual description, wait for Shruti to listen and ask “Which bar is highest?”, “What about the blue one?” or “Explain it in simple words.” These questions reuse the original image in memory, even after scrolling. To analyze new content, say “Explain this chart” again. Keep the same window in front. Say “Forget this image” to clear the reference. Starting another task or ending the conversation also clears it. The text reader continues to use fresh captures.

The additional `--conversation-vision-window-test` shows a temporary bar chart, checks the peak, blanks the chart and asks about the original blue bar. Keep the test window in front while it runs.

## Screen understanding

Bring the window you want to read to the front, then activate Shruti. Keep the same window in front until the answer arrives. Each command takes one fresh look at the visible client area on its main monitor. Shruti does not scroll through hidden content.

| Voice command | What it does |
| --- | --- |
| Read my screen | Reads up to 700 characters of visible English text |
| Read the bottom half of my screen | Captures only the lower half of the visible window |
| Explain the right side of my screen | Focuses on one side of a split view |
| Summarize the left half of this window | Summarizes the selected half |
| Based on my screen, when does the study group meet? | Answers a question using visible text |
| Summarize this webpage | Summarizes the visible portion |
| Explain what's on my screen | Explains visible text in plain English |
| What does this error mean? | Looks for an error and suggests a check |
| Explain this code | Explains the visible code without executing it |
| Help me solve this math problem | Reads the equation and explains the steps |

Windows English OCR runs locally. Explanations use up to 2,400 characters with local Qwen only. Spoken replies require local Heart. The screen feature does not save a screenshot, append OCR to chat history, or give the model action tools. It can read overlapping notifications aloud. Hide private content first, since the sensitive-line filter is incomplete. For a clearer result, zoom in on the relevant text. Check symbols and numbers yourself, especially in equations and code. This feature cannot interpret pictures or graphs without readable text.

Use top, bottom, left or right with read, explain or summarize. For questions, start with “Based on my screen” followed by what, when, where, why, who, how or which. On long screens Shruti prioritizes matching lines for questions, code, math and errors. It can miss details outside the selected excerpts.

The diagnostic modes `--conversation-screen-test`, `--conversation-screen-voice-test` and `--conversation-screen-live-test` check English OCR, synthetic voice commands, and a sample foreground window with local Qwen respectively. The last test needs an unlocked desktop and local model files.

## Browser controls

Say “Open example dot com” or “Open Wikipedia” to request an HTTPS site in your default browser. Use a domain without a path or port. The browser handles navigation and any sign-in.

Keep a regular Chrome or Edge window in front for the following commands. English browser labels are needed for some controls. No extension or remote debugging is required.

| Say | Expected action |
| --- | --- |
| Open a new tab / How many tabs are open? | Open or count tabs in this window |
| Next tab / Previous tab / Switch to tab two / Switch to the Gmail tab | Select by order or unique title fragment |
| Scroll down / Scroll up / Go to the bottom / Go to the top | Send a page navigation shortcut |
| Find exam dates on this page / Find next / Find previous / Close Find | Enter literal text in the browser Find box or navigate matches |
| Go back / Go forward / Refresh this page | Request page navigation |
| Close this tab | Request confirmation. Activate Shruti again and say “Confirm close tab” within 30 seconds, or “Cancel close tab”. |
| Reopen last closed tab | Request browser session restore |

Try two disposable tabs first. Check the selected title, scroll position and highlighted matches yourself. A shortcut acknowledgement only means Windows accepted the input. Browser dialogs, keyboard focus and pages that intercept keys can change the outcome. Close Find before switching tabs. Shruti refuses ambiguous title matches and leaves the last tab open.

Run the diagnostic modes `--conversation-browser-test` and `--conversation-browser-voice-test` with a report path for parser and synthetic speech checks. They leave your tabs alone.

## Desktop productivity

Wake Shruti for each instruction. The desktop actions use the local Heart voice and show a Windows notification.

- “Take a screenshot” saves a PNG of the display containing the foreground window under %LOCALAPPDATA%\Shruti\Screenshots. “Open screenshots” opens that folder. The capture can include private information on screen. Shruti does not upload it or replace your clipboard.
- “Maximize this window,” “Restore this window,” “Snap the window to the left,” and “Move the window to the right” target the foreground window when the command runs. Keep it in front. Apps with fixed minimum sizes may refuse placement. After “Minimize this window,” say “Restore last window” to bring it back.
- “Open Downloads,” “Open my Documents folder,” “Open Pictures,” “Open my Desktop folder” and “Open sorted downloads” open local folders.

## Create documents by voice

Run `./Setup-Documents.ps1` once from PowerShell in the project folder. It uses the Heart Python installation or Python on PATH to install python-docx, python-pptx and openpyxl in a separate environment. Python 3.12 was tested. The first installation needs internet. Keep `tools/documents.py` beside the app in its tools folder.

| Say | Result |
| --- | --- |
| Create a Word document about databases | A short editable introduction |
| Generate study notes on binary search | A Word study sheet with an example and review question |
| Prepare a presentation on computer networks | Four editable PowerPoint slides |
| Create an Excel spreadsheet for monthly expenses | An expense tracker with 30 entry rows and a total in rupees |
| Create an Excel spreadsheet for study hours | A study tracker with an hours total |
| Open Shruti documents | Opens the output folder |

Word and slide drafts require local Qwen. Check the content before sharing. Excel uses empty templates with a total formula. Other topics use a general tracker. Files go into Documents → Shruti. Windows may sync Documents if configured. Repeating a title adds a number. File names may appear in notifications. Document generation uses local speech output.

Run `--conversation-author-test` with an absolute report path for local generation and file checks. It leaves samples beside the report. Use `--conversation-author-voice-test` for synthetic speech routing.

### Research an assignment online

Say “Create a BCA assignment on binary search with references” or “Research databases and create an assignment.” The document tools and local Qwen must be available. Use public topics only. Shruti sends the topic to DuckDuckGo and requests pages from selected educational and technical websites. Those sites can see the requests. Personal-detail filters are limited.

Shruti requires readable excerpts from at least two different hosts. It skips search snippets, filters unsupported numbers and long matching passages, and asks Qwen to draft short sections locally. These checks cannot guarantee accuracy, originality or full coverage. Broad topics, blocked pages or limited search results can prevent creation.

Find the editable Word draft in Documents → Shruti. Numbered references include the page titles, links and access date. Say “Show sources” or “Open source two” within five minutes, or use the Research sources tray menu. Read the pages, correct errors and complete the exercise in your own words. Assignments stay separate from recent-draft editing so rewrites cannot silently lose their citations.

Use `--conversation-assignment-test` for offline checks and `--conversation-assignment-voice-test` for synthetic speech. The `--conversation-assignment-live-test` and `--conversation-networks-live-test` checks make real web requests and save samples beside the supplied report.

### Reuse a recent draft

After creating a Word document, study notes or a presentation, wake Shruti again within two minutes and say “Turn that into slides”, “Make study notes from that”, “Convert that into a Word document” or “Turn it into an Excel spreadsheet”. Excel gets a revision tracker with editable progress dropdowns and a count of mastered sections.

Each successful conversion saves a new file and renews the two-minute window. Shruti reuses the generated text in memory. Later manual edits and ordinary spreadsheet templates are outside this workflow. Switching tasks or restarting clears the reference.

Run `--conversation-convert-test` with an absolute report path for a local conversion chain or `--conversation-convert-voice-test` for synthetic speech.

### Edit a recent draft

Wake Shruti again within two minutes of saving a draft or conversion. Each successful edit saves a separate, numbered copy when needed and becomes the current draft. Edits use local Qwen and the generated text held in memory. Changes made by hand in Office and arbitrary existing files are outside this workflow.

- “Add more examples” inserts two examples before the review question.
- “Make it easier to understand” simplifies the wording.
- “Rewrite this professionally” changes the tone. Both rewrites preserve the final review question and answer.
- “Expand this presentation to ten slides” creates a larger deck. Choose a count above the current section count, up to twelve.

Check AI-generated claims and calculations before sharing. Converting a revision tracker reuses the draft text only. Existing progress and manual notes stay in the original workbook.

Use `--conversation-edit-test` with an absolute report path for a local Qwen editing chain or `--conversation-edit-voice-test` for synthetic speech.

## Manage files in Downloads

- “Find my latest BCA assignment” looks for both words in local filenames. Say “Open it” for a single result.
- “Create a folder for NIMCET preparation” creates a new folder in Downloads. Wake Shruti again within two minutes and say “Move my downloaded PDFs into that folder.” Check the count and destination, then say “Confirm move” within one minute or “Cancel move.” Only direct PDF files are eligible, up to 100 moves from the first 3,000 files. An unrelated request clears the target.
- “Undo my last file operation” restores the most recent move batch in this session. Changed or conflicting files are skipped. The folder stays in place. Undo before restarting Shruti.
- “Find duplicate files” compares eligible nonempty files directly in Downloads by size and SHA-256. It checks up to 3,000 entries and hashes up to 256 MiB, reports up to three example pairs and never deletes files. Names can appear in notifications and Last heard.
- “Organize my downloads” previews counts by type. Nothing moves until you wake Shruti again and say “Confirm sort downloads” within 60 seconds. A different request expires the preview. “Cancel downloads sort” discards it.
- Shruti checks the first 3,000 top-level files and offers up to 100 eligible documents, pictures, audio files, videos and archives per batch. They move under Downloads\Shruti Sorted. Existing folders, installers, hidden, linked, offline and read-only items are skipped. New files after preview stay in place. Shruti rechecks file size and timestamps before moving, skips conflicts and never overwrites existing files.
- “Undo downloads sort” moves the last successful batch back while Shruti is still running. Changed files or occupied names are skipped. Undo before another sort or restart. Empty category folders remain.

## Study coach

Say “Remind me to study every day at 6 PM” to opt in. Choose your own time. “Check my study reminder” reads the setting and “Stop reminding me to study” turns it off. A reminder can arrive up to an hour late when Shruti becomes available. A running focus session or break at reminder time counts as already studying.

- “Start a focus session” starts 25 minutes. “Start a focus session for one hour” schedules blocks of 25, 25 and 10 minutes. Choose whole minutes from one minute to eight hours.
- “Pause focus,” “Resume focus,” “Check my focus status” and “Stop focus” control the session. Stopping keeps elapsed time. A five-minute break starts automatically after each block. “Take a break” pauses early. Say “Resume focus” when ready, even after the break ends. This prevents unattended restarts.
- “How long did I study today?” gives tracked focus time. “Show my weekly study report” covers Monday through today. “Show my study report for last week” covers the previous Monday through Sunday. After a week with focus time, the next week's first idle check requests one Windows notification with the totals. Windows may suppress notifications.

Only coaching sessions count. Ordinary timers and the existing study routine remain independent. Timing measures running sessions, not attention or learning. The coach pauses on Windows lock, sleep notification or a gap over one minute. Closing Shruti pauses focus. Checkpoints are saved roughly every 30 seconds, so a crash can lose recent seconds. Break countdowns do not persist. Reminders require Shruti running on an awake laptop. Allow local Heart for spoken announcements. Coaching is stored separately in %LOCALAPPDATA%\Shruti\study-coach.bin with Windows account encryption. It keeps daily totals and completed blocks for about 90 days, the reminder setting, announcement dates and unfinished timer durations.

## Personalized BCA and NIMCET study plans

Wake Shruti for each command. Replace these example dates, times and topics with your own.

1. “My BCA exam is on 18 December 2026.” “My NIMCET exam is on 15 June 2027.” You can use either exam or both. Repeating the command updates the date. Say the year explicitly to avoid rolling a past day and month into next year.
2. “I can study two hours daily.” To override only today, say “I have 45 minutes to study today.”
3. “Add databases to BCA.” “Mark algebra as weak for NIMCET.” “Add probability to NIMCET.” Each exam supports one date and up to twenty topics.
4. “What should I study today?” or “Show my study plan for tomorrow.” The plan splits available minutes among upcoming exams. Nearer exams and weak topics have more weight. Short sessions may cover just one exam. Topics rotate by calendar day. Days of 90 minutes or more can include two topics per exam.
5. “I finished databases for BCA.” Say “Mark databases as pending for BCA” to put it back, or “Remove databases from BCA” to remove the entry. “Show my study settings” reads saved topics, dates and time.

When topics are missing or all are done, Shruti suggests general practice or mixed revision. If quiz reviews are currently due, a session of at least 15 minutes includes a separate review block of up to 15 minutes. Review counts cover all PDFs. Tell Shruti which topics are weak or complete. Today's plan deducts whole minutes logged by the study coach. Tomorrow's plan uses your usual budget. Planning alone does not set reminders or change your calendar.

Your settings are stored in %LOCALAPPDATA%\Shruti\study-plan.bin using Windows account encryption. Local Heart speaks the plan. To clear only the planner, say “Clear my study plan,” then wake Shruti and say “Confirm clear study plan” within 30 seconds.

## Spoken PDF quizzes

Say “Quiz me on my latest downloaded PDF” or “Quiz me on my algebra PDF.” After finding or reading a PDF, say “Quiz me on it.” If several files match, say “Quiz me on the second file.”

Shruti picks up to five English sentences from the text available to the PDF reader and replaces one word in each with a blank. Say the missing word or “Option two.” If no options are available, say “My answer is” followed by your word. A wrong choice or skip gives the original sentence and page number.

With local Qwen selected you can also answer in a sentence. For example, for “A blank is a rectangular array of numbers,” try “A matrix arranges numbers in a rectangular grid.” Shruti compares your explanation to the source sentence locally. Include a key term from that sentence. A vague answer, no shared key terms or unavailable grading leaves your score unchanged. Try again using the missing word. Model grading is approximate and can make mistakes. No cloud grading is used.

Say “Give me a hint,” “Repeat the question,” “Skip,” “My score,” or “Stop quiz.” A skip counts as a missed question. The app listens after each question. If it hides, wake it and say “Resume quiz” within two minutes. During a quiz, other commands are treated as answers. Stop the quiz first to switch tasks. Questions and scores are held in memory for the session. Speech uses local Heart.

### Adaptive review

Wrong answers and skips go into a local review queue immediately. Hints, unclear answers and stopping a quiz leave the queue unchanged. Start another quiz on the same PDF to revisit due questions first. When enough other material exists, up to three of the five questions are reviews. A correct review schedules another check at least 24 hours later. A second correct review removes the question from the queue. A miss resets that sequence. Very short documents can repeat questions early for practice without awarding early mastery.

Say “Check my study progress” to hear how many questions are due across all PDFs. After stopping a quiz, say “Clear my quiz history.” Wake Shruti again and say “Confirm clear quiz history” within 30 seconds to remove all saved reviews. The original PDFs remain unchanged.

Shruti stores identifiers derived from extracted text, review times and whether you passed once in %LOCALAPPDATA%\Shruti\quiz-history.bin, encrypted for the current Windows account. No raw answers, filenames or PDF passages are stored there. Renaming a PDF keeps the same reviews. Changes to the extracted text may start a separate review queue. Reviews occur during quizzes only.

## PDF study

### Family names and WhatsApp calls

Shruti keeps one name and one optional WhatsApp contact per relationship on the current Windows account. Supported relationships are mother, father, sister, brother and best friend. Mom, mum and dad also work.

1. Ask “What is my father's name?” If Shruti doesn't know, reply “His name is David” or “My father's name is David.”
2. If the WhatsApp name is different, say “My father's WhatsApp contact is Papa.” Check with “What is my father's WhatsApp contact?”
3. Say “Call my father” to start a WhatsApp audio call directly. Keep WhatsApp Web signed in on Chrome. Shruti searches for the saved contact first, or the person's name if no contact is saved. Missing or ambiguous results stop the call.

Repeat a save command to update a detail. “Forget my father's WhatsApp contact” removes only the override. “Forget my father's name” removes only the name. Use both to clear both. Teaching a detail never places a call. Contacts are not imported.

### Coding tutor

Choose **Coding tutor** from the tray or say “Teach me Python loops”. Try “Teach me C arrays”, “Teach me C plus plus”, “Teach me Java”, “Teach me SQL” or “Teach me data structures”. The examples are short snippets. Stacks and queues use pseudocode.

Predict the output, then speak the number or type it and press Enter. Ask for “a hint”, “show the solution”, “next exercise” or “next lesson”. Say “Stop coding” to close the tutor. The score counts the first submitted answer per exercise and resets when Shruti restarts. Follow-up commands expire after ten minutes or a topic change.

For feedback on your own code, select the subject, click **Review code**, paste a short example with the goal or error in a comment, and click **Review locally**. Leave out passwords, keys and personal data. Input is limited to 1,800 characters. Python uses the local Python parser for syntax errors. The local Qwen model gives suggestions on other snippets and can make mistakes. No submitted code is run. Test the suggested correction yourself in your editor.

### Solve a textbook question

Say “Solve a question from my PDF” or choose **Solve PDF question** in the tray. Pick a local PDF and use the page number to move through the extracted text. Highlight one complete problem and click **Use selected text**. Check the numbers, exponents and units, then click **Solve question**. The lesson shows the PDF page number for an unedited selection. PDF page numbers count from the first page in the file, including the cover.

Say “Open a word problem” to type or paste a question. You can also speak supported problems directly. Try these examples.

- “Twice a number plus five is seventeen. Find the number.”
- “What is 15 percent of 240?”
- “Divide 80 in the ratio 3 to 2.”
- “A car travels 150 kilometres in 2 hours. Find its average speed.”
- “Find the area of a rectangle with length 12 cm and width 5 cm.”

This local solver matches specific English patterns with whole-number inputs. Select up to 500 characters. Use digits for large numbers, matching length units for rectangles and one distance and time for speed. For equations, use x and x^2 with integer coefficients. If a question is unsupported, edit the wording or enter an equivalent equation. For a scanned equation use **Scan equation**. PDF contents never go through the desktop command parser. The existing PDF reader limits still apply.

### Handwritten equation reader

Choose **Scan equation** in the tray or say “Scan handwritten equation” and choose a JPG, PNG or BMP photo. The photo picker accepts files up to 32 MB and 52 megapixels. Use a straight, well-lit photo with large, clearly separated symbols.

- “Solve the equation on my screen” opens a still preview of the monitor containing the pointer.
- “Read the equation from a screenshot” opens an image from the Windows clipboard. Use Windows + Shift + S to copy a region first.
- Drag around **one equation** or choose **Select all** if the picture already contains only that line. Choose **Read selection**. Review the recognised text, correct any mistakes and choose **Solve equation** to see the working and graph and hear the explanation. Escape cancels. You can type the equation even if recognition fails.

Use one variable x, integer coefficients, plus, minus, equals and x^2. For example, enter `x^2-5x+6=0`. The solver does not support full worksheets, simultaneous equations, fractions as input, or word problems. Check signs, exponents and digits even when the result looks plausible.

Recognition uses the optional local Qwen vision files installed by `Setup-Vision.ps1`. Only the selection is passed to local vision. Shruti does not save a copy of the image during normal use. Windows clipboard contents remain under your control. Image text cannot issue desktop commands. During mock tests and textbook quizzes, finish the active test before scanning.

### Maths tutor

Shruti opens a movable lesson window when you start a maths lesson. Drag its header to reposition it. Click × to hide it, or press Escape with the window focused. The tray's **Maths tutor** entry reopens it. Say “Stop tutoring” during the lesson to end the conversation and hide the board.

- “Solve x squared minus five x plus six equals zero” shows the working and marks the roots on the graph. “Show me another method” switches the quadratic calculation to completing the square.
- “Graph y equals two x plus three” plots a line. For equations with terms on both sides, Shruti plots the left side minus the right side. The marked points show where this difference is zero. The view automatically centres around the roots or vertex. The axes may use different scales.
- “Draw a right triangle”, “Draw a circle”, “Draw an ellipse” and “Show me a parabola” open labelled examples. Shapes use fixed dimensions. “Teach me coordinate geometry” shows slope and distance.
- Practice questions show four options. Ask for a hint or answer by voice. Use “Show steps” to reveal the explanation without grading.

Press Left Alt or wake Shruti. Try these sequences in English.

- “Solve two x plus three equals eleven.” Then “Give me a shortcut” or “Show me another method”.
- “Solve x squared minus five x plus six equals zero.” Then “Show me another method” for completing the square.
- “Teach me probability.” Then “Next question”, “Give me a hint” and “Option two”. You can also say “Show steps” to reveal the answer without recording a grade.
- “Practice my weak maths topics” selects an unresolved maths question from your exam history first, when available. “Next question” varies the selection. Correct attempts clear a missed question. Practice never changes a mock score.

The tray's **Maths tutor** entry shows the problem, method and shortcut. Say “Stop tutoring” to end follow-ups. Tutor context expires after ten minutes or when you switch tasks. Active mock exams and PDF quizzes keep control of answers.

The local solver supports one variable x, integer coefficients up to three digits per term, addition, subtraction and x squared on either side of an equals sign. Write products as 2x. Parentheses, decimal coefficients and arbitrary expressions are outside this solver. Formula cards and practice cover the built-in NIMCET maths bank. Practice explanations use the bank answer key. Local Heart handles speech.

### Timed exam simulator

Say **“Start a full NIMCET mock exam”** for 120 questions in up to two hours, worth 1,000 marks. The section sizes, times and marking follow [section 11 of the 2026 brochure](https://nimcet.admissions.nic.in/document/information-brochure-2026/).

| Questions | Subject | Time | Correct | Wrong |
| --- | --- | --- | --- | --- |
| 1–50 | Mathematics | 70 minutes | +12 | −3 |
| 51–90 | Analytical ability and logical reasoning | 30 minutes | +6 | −1.5 |
| 91–110 | Computer awareness | 20 minutes shared with English | +6 | −1.5 |
| 111–120 | English | Same shared clock | +4 | −1 |

These are original voice practice questions. The 141-question NIMCET pool includes 120 new questions. The full paper varies the introductory selection and retains the more demanding questions, with shuffled order within subjects and shuffled choices. Expect substantial repeats between papers. Difficulty is estimated. This is not an official paper or a replica of the exam interface.

Keep Shruti running and the laptop awake. “Resume exam” repeats the current question if the orb hides. At a section timeout, activate Shruti and say “Resume exam” to hear the next section. Restarting the app ends an unfinished test. Once submitted, **Exam report** shows four subject scores and corrections. **Exam progress** tracks full papers separately from mini papers.

Say “Start a BCA mock exam” for 10 computing questions in 10 minutes. Each correct answer earns one mark. Wrong and blank answers earn zero.

Say “Start a NIMCET mock exam” for a 12-question mini exam worth 100 marks. It uses one tenth of the question counts and times from the [NIMCET 2026 brochure, section 11](https://nimcet.admissions.nic.in/document/information-brochure-2026/).

| Part | Questions | Time | Correct | Wrong |
| --- | --- | --- | --- | --- |
| Mathematics | 5 | 7 min | +12 | −3 |
| Reasoning | 4 | 3 min | +6 | −1.5 |
| Computer awareness and English | 2 and 1 | 2 min shared | +6 and +4 | −1.5 and −1 |

These are original practice questions from a small shuffled bank. Topics can repeat. Blank answers earn zero. The clock includes speech and recognition time. Finishing a part early starts the next part immediately. Unused time does not transfer.

- Say “Option two”, “Repeat question”, “Time left” or “Skip”. Answers and skips are final. During an exam, other task commands are ignored.
- If the orb hides, press Left Alt and say “Resume exam”. The clock keeps running. Watch for section notifications. At the last deadline Shruti scores automatically. Say “Finish exam” to submit early.
- Open **Exam report** from the tray for the current question or completed results. Say “Show my exam score”, “Review my mistakes”, “Next mistake”, “Repeat mistake” or “What should I revise first?”
- The report includes missed questions, your selections, correct answers, explanations and marks. Revision priorities use marks lost. Starting another test or restarting clears the detailed answer sheet. The performance summary remains available.

### Exam progress

Right-click the tray icon and choose **Exam progress**. Completed tests and drills share a history of 200 sessions, encrypted for the current Windows user in `%LOCALAPPDATA%\Shruti\exam-history.bin`. It stores timestamps, duration, marks, subjects, topics, question fingerprints and outcomes. It saves no recordings or transcripts. Earlier unsaved sessions cannot be recovered.

- “How is my preparation going?” gives your latest score. “Compare my last five mock exams” compares the newest and oldest scores within each course in that set.
- “Show my weekly exam report” covers the last seven days on demand. Accuracy excludes blanks. “Which subject am I weakest in?” uses wrong answers divided by attempts across saved mocks. Small samples can be misleading.
- “Test me on my mistakes” retries up to five unresolved wrong or blank questions, prioritizing repeated errors. A correct retry clears that question. Drills never affect mock scores. “What should I study today?” adds up to three priority topics to the planner response.
- “Check my exam readiness” uses the mean percentage of available marks over the last three to five mocks per course. Below 60% suggests reviewing basics, 60–79% suggests more practice and 80% or above indicates strong practice scores. These are practice guidelines only. Repeated questions can make scores look stronger than performance on unfamiliar material.

Exam speech uses local Heart. For a textbook quiz instead, open a chapter and say “Start a mock test”.

### Prepare from past papers

1. Put two or three searchable PDFs for the same subject in Downloads. Say “Find BCA papers in Downloads” or “Find NIMCET papers in Downloads”. These searches match the course name in the filename. To narrow the results, say “Find networks PDFs in Downloads”.
2. Check the announced filenames and order. Wake Shruti within two minutes and say “Analyze the first two BCA papers” or “Analyze the first three NIMCET papers”. Check that the first results are the papers you want.
3. Say “Open Shruti documents”. The new Word file includes up to eight original questions, an answer key, input filenames, topic status and first matching pages. Check it before sharing.

This local tool uses a fixed exercise bank and a limited set of English keywords in computing, mathematics and reasoning. Each topic counts once per paper. Ranking adds one point for weak topics and subtracts one for completed topics. Say “Mark probability as weak for NIMCET” before the file search to personalize revision. Analysis leaves the saved plan untouched. Matches can miss questions or count incidental mentions. This practice format does not reproduce official marking or predict future exams.

Use `--conversation-papers-test` for isolated fixtures, `--conversation-papers-voice-test` for synthetic speech or `--conversation-papers-live-test` with two BCA-named PDFs beside the report for PDF analysis and Word output.

### Textbook tutoring and mock tests

Start with a searchable textbook in Downloads. Use the filename without the extension when asking for it by name.

1. Say “Teach me chapter one of my latest downloaded PDF.”
2. Wake Shruti within two minutes and say “List the chapters”, “Next chapter” or “Previous chapter”.
3. Ask “Explain scalars” or use a term from the selected chapter. Check the cited PDF pages, especially around formulas.
4. Say “Generate exam questions” for spoken practice questions with page references. Local Qwen attempts short-answer questions. If it cannot match enough questions to the text, Shruti uses completion questions. These are practice prompts, not predictions.
5. Say “Start a mock test” or “Start a mock test on chapter two.” Without a selected chapter, questions cover the selected PDF. The mock test asks up to five fill-in-the-blank questions with choices where available. Answer by word, option number or short explanation. Paraphrase grading requires local Qwen and can be uncertain. Say “Repeat question”, “Skip” or “Stop mock test”. Hints are disabled during the test. Missed words and PDF pages are reviewed at the end.

Lessons sample passages. Textbook and quiz content stays in the local PDF, Qwen and Heart workflows. Digital page numbers can differ from printed numbers. Check both the chapter and the text when Shruti reports estimated chapter boundaries. A new task or an expired selection can require selecting the PDF again.

Use `--conversation-tutor-test` and `--conversation-tutor-voice-test` with a report path for isolated files and synthetic commands. The optional local tutor live test is specific to a five-chapter Linear Algebra PDF named LA.pdf in Downloads. It uses no saved quiz history.

### Chapter explanations and revision notes

Say “Explain chapter two of my latest downloaded PDF” or “Make revision notes from my algebra PDF.” Once a PDF is selected, try “Explain chapter three” or “Make revision notes from this PDF.” Notes are spoken, with source pages. No notes file is written. Use “Read the entire PDF” to start at the beginning and “Continue reading” for each next chunk.

Chapter selection looks for a page starting with Chapter or Unit and a number such as Chapter 2. It stops before the next different numbered heading. Running headers, mid-page headings, Roman numerals and scans may prevent reliable detection. Use “Read page five” if necessary. Explanations and notes sample up to eight passages.

### Questions across PDFs

1. Say “Find PDFs in Downloads” and listen to the numbered file names.
2. Say “Compare the first two PDFs” or “Compare the first three PDFs.”
3. Say “Across these PDFs, when is the workshop?” Use words from the files. “Across both PDFs” selects the first two.

Activate Shruti again for each step within two minutes. A new task can clear the selection. The order matches the search results. Shruti checks files again before reading. Comparisons sample up to four passages per file for two PDFs or three passages each for three PDFs. With local Qwen selected, it generates an answer. Otherwise Shruti reads excerpts locally. The cited pages identify the supplied evidence. Check dates, figures and generated examples against the originals.

Use diagnostic modes `--conversation-documents-test`, `--conversation-documents-voice-test` and `--conversation-documents-live-test` with a report path to check sample files, synthetic voice commands and real local Qwen answers respectively.

### Reading and summaries

Say “Summarize my latest downloaded PDF” or “Read my algebra PDF.” After a file search, say “Summarize the first file.” Wake Shruti again within two minutes to ask a question such as “When is the workshop?” Use words from the PDF. Try “Read page two,” “Continue reading” or “Next page.” Other tasks may clear the selection.

Shruti reads up to 550 characters per turn. Summaries are selected excerpts with page numbers. Long documents are sampled across up to 14 passages. Questions use keyword matches, so a relevant excerpt may still leave your question unanswered. Verify details in the original. With local Qwen selected, it ranks passages. Otherwise Shruti returns excerpts without sending text to a cloud model. Use local Heart for speech.

Only use trusted, text-based PDFs. Password-protected and image-only PDFs are unsupported. The standard reader handles up to 32 MiB, 100 pages and 120,000 characters. Larger or longer books use PDFium, limited to 96 MiB, 400 pages and 750,000 characters. Both have a 15-second extraction timeout. Page numbers count from the first PDF page. Layout, equations and tables can extract incorrectly.

On another installation with the Heart Python runtime, run this from the project folder in PowerShell.

    .\runtime\kokoro-python\Scripts\python.exe -I -m pip install --only-binary=:all: --no-deps --target runtime/pdf-reader pypdf==7.3.1 pypdfium2==5.15.2

## Local file search

- “Find my latest downloaded PDF” lists a match. Wake Shruti again and say “Open it” within two minutes. “Open my latest downloaded PDF” requests opening directly.
- “Open my linear algebra notes” looks for the words linear and algebra in document filenames. “Find PDFs about algebra in Downloads” limits the search to one folder. Say “Open the second file” to choose from up to three matches. Changing tasks clears the selection.
- Searches cover local Downloads, Desktop, Documents and Pictures. Downloads searches rank by file creation time, other searches by modification time. This estimates recency without reading browser history. File contents are never searched.
- Supported formats are PDF, TXT, DOCX, XLSX, PPTX, JPG, JPEG and PNG. Hidden, offline and linked entries and common dependency directories are skipped. Searches stop after 50,000 entries or roughly 4.5 seconds. If a search is incomplete, narrow the request or explicitly choose a result.
- Heart reads filenames locally. Opening uses the Windows default app. Only open files you trust. Shruti cannot verify what the viewer displays.

## Stopwatch

Say “Start a stopwatch” and then “Mark a lap” to hear the lap and total time. “Check my stopwatch” reads elapsed time. “List my laps” reads the latest five splits.

“Stop the stopwatch” and “Pause the stopwatch” both retain the time. Say “Resume the stopwatch” to continue. “Reset the stopwatch” clears the time and laps. Closing Shruti clears them too. Countdown timers run independently. Timing starts when Shruti processes the command, so speech recognition adds a delay.

## Web research

- Say “Research the height of Mount Everest in meters” or “Compare Python and Java for beginners online.” “Search Google for …” still opens your browser. Ordinary questions stay with your chosen brain.
- “Show sources” names the results. “Read source two” gives a short excerpt. “Open the first source” launches the link in your default browser. The tray menu **Research sources** also contains clickable results. Results last five minutes or until the next research request.
- Search terms go to DuckDuckGo. Shruti can fetch public HTTPS pages on a limited set of education, science and documentation sites. Other sites contribute search previews only. Your network address is visible to the sites contacted. Use public topics only. Sensitive-query filtering cannot catch every private detail.
- Local Qwen can summarize excerpts. The app checks source numbers, numeric overlap and vocabulary. These checks cannot guarantee accuracy, freshness or agreement between sources. The app may read an excerpt instead, including when a different AI provider is selected. Compare original pages for important decisions. Results can be incomplete if a site denies access, changes its layout, or returns unrelated, outdated or incomplete text.
- Search results never enter the command parser. No additional key is needed. The configured speech provider speaks the answer as usual.

## Windows controls

| Try saying | Behavior |
| --- | --- |
| Check my volume / Set volume to 35 percent / Volume up | Uses the Windows default playback device. Up and down change the level by ten percentage points unless you specify an amount. |
| Mute the speakers / Unmute | Mutes or unmutes system playback. While muted, use the tray result or Ctrl+Shift+F12. The microphone stays available. |
| Check brightness / Lower brightness by 10 percent | Uses the active laptop display when Windows exposes one supported brightness controller. External monitors may need their own controls. |
| Is Wi-Fi on? / Turn on Bluetooth | Reads or requests the radio state. On does not guarantee an internet connection or a paired device. Windows may ask for permission. |
| Turn off Wi-Fi / Confirm Wi-Fi off | Requires the matching confirmation within 30 seconds. Wake Shruti again if needed. The same pattern applies to Bluetooth. Say cancel to keep the current state. |
| Open File Explorer / Launch Task Manager / Open Chrome / Open Edge | Requests launch from known Windows or standard installation paths. Installation and a visible window are separate from launch acceptance. |
| Open settings / Open sound settings / Open Bluetooth settings | Also supports display and Wi-Fi settings. |

## Understanding unfamiliar wording

With Qwen selected, Shruti tries the existing commands first. For selected unfamiliar requests, a local classifier sees only the current request and chooses from labels allowed by the wording. It cannot supply a command line, contact, duration or new action. If classification fails, Shruti asks for a clearer request. This step does not use a cloud API.

- “Give me five minutes on the clock” starts a timer. “Show me my appointments for tomorrow” reads the local calendar.
- “Read out my grocery list” and “Which reminders have I saved?” read local data.
- “Which alarms do I have scheduled?” reads saved alarms. **“Get rid of all my alarms” and “I don't need any alarms anymore” remove all saved Shruti alarms immediately.** Use a list request for testing on your laptop.

Calls, messages and other tasks still use their dedicated handlers. Speech recognition can make mistakes. This feature does not authenticate the speaker.

## Short follow-ups

For two minutes after a supported task, you can refer to the most recent item. If the orb disappears, wake Shruti again. Changing topics clears the previous selection. These references stay in memory and disappear on restart.

| First request | Follow-up | Effect |
| --- | --- | --- |
| Set an alarm for today at 6 PM | Change that to tomorrow | Keeps 6 PM and moves the one-time alarm. |
| Schedule study tomorrow at 4 PM | Move it to 5 PM | Keeps the date and checks for conflicts on the local Shruti calendar. |
| Remind me to study tomorrow at 9 AM | Remind me again in an hour | Adds an extra reminder one hour from now. Also works just after a spoken reminder. |
| Play relaxing music | Play another one | Asks the active Windows player for the next track. The player must support skipping. |
| Weather in Nashik / Show my calendar today | What about tomorrow? | Reuses the city or shows tomorrow's agenda. |
| Add milk to my shopping list | Add bread too / Read it back | Uses the same list. |
| Directions from Pune to Mumbai | What about by train? | Requests public transit directions for the same route in Google Maps. |
| Read the headlines | Tell me more about the second one | Uses the recent headlines. |
| Any spoken answer | Say that again | Repeats the last reply without performing the action again. |

Repeated schedules require explicit instructions. Calls, messages and emails still require their own commands. Use a complete request if the selected item is unclear.

## Commands

| Say | Result and limits |
| --- | --- |
| What's my battery level? | Reads Windows battery percentage and external power status. |
| Set a timer for five minutes | Starts the default unnamed countdown. Timers are lost on app exit. |
| Give me a 15-minute countdown / Remind me when 15 minutes are over | Starts the same countdown. |
| How much longer? / Pause it / Resume it / Cancel it | Refers to the most recently started, checked or edited timer for two minutes. Changing topics, listing timers or losing the selected timer clears that selection. |
| Actually, make it 20 minutes / Change my tea timer to five minutes | Replaces the time remaining. A paused timer stays paused. |
| Set a tea timer for one minute and thirty seconds | Starts a named countdown. Up to twenty timers can coexist with different names. |
| Set a study timer for ten minutes | Adds another countdown without replacing tea. |
| How much time is left on my tea timer | Reports the actual remaining time. List my timers reports all timers. |
| Pause my tea timer / Resume my tea timer | Pauses/resumes only that countdown. |
| Cancel my tea timer / Cancel all my timers | Removes one named timer or all timers. An unnamed cancellation with several timers asks for a name. |
| Set an alarm tomorrow at 7 AM | Saves a clock alarm encrypted for your Windows account. Survives app restarts. |
| Set an alarm every day at 7 AM | Saves a daily alarm. Every Thursday at 6:30 PM also works. |
| List my alarms | Reads saved alarm times. Say “Cancel it” for one listed alarm or “Cancel them all” for an unchanged list within two minutes. |
| Cancel my alarm at 7 AM | Removes the unique matching alarm. If multiple alarms share that time, none is removed. |
| Cancel all my alarms / Cancel each and every alarm | Removes all alarms saved by Shruti. Timers and reminders are separate. |
| Stop the alarm | Silences current ringing. Any physical key or the tray Stop action also silences it. Recurring schedules remain saved. |
| Remind me every Thursday to water my plants | Saves a local recurring reminder. |
| Stop reminding me to water my plants | Deletes matching reminders. |
| Add study group to my calendar tomorrow at 9 AM | Saves a local one-hour event. Use a separate alarm or reminder for alerts. |
| What's on my calendar tomorrow? | Lists that day's ongoing and upcoming events. Say "list my events" for all upcoming and active events. |
| Cancel event study group tomorrow at 9 AM | Removes the matching local event. For unique titles "cancel event study group" works too. |
| What's my next event? | Reads the next upcoming Shruti event. |
| Am I free tomorrow at 4 PM? | Checks the hour starting at 4 PM against the local calendar. |
| Move study group to tomorrow at 4 PM | Reschedules one exact title unless the new hour overlaps an event. "Move study group to 4 PM" keeps its current date. |
| Move study group from tomorrow at 9 AM to Friday at 3 PM | Include the original day and time to distinguish identical titles. |
| Rename event study group to revision | Changes a local event's name. Edits do not change separate alerts, exported drafts or Google Calendar copies. A later sync can create another copy. |
| Play Beethoven Moonlight Sonata on YouTube Music | Opens an online search in your default browser. In English Chrome, keep the tab in front. Shruti tries the first accessible Play button matching the requested words and checks Windows track information. Ads, regional availability, changed controls or a different recording can affect the result. |
| Play a song on Spotify | Opens Spotify search. Select a result manually. |
| Pause music / Resume music / Next song / Previous track / What's playing? | Uses the active Windows media session, which can be a video player. Play music resumes that session. Stop music pauses it. Windows must report a state or track change for confirmation. Say the wake phrase again after starting playback. |
| Take a note that books are due / Read my notes / Delete note books are due | Saves, reads or removes an exact note. |
| Add milk to my shopping list / Read my shopping list / Remove milk from my shopping list | The same commands work with "to-do list". |
| Draft a WhatsApp message saying see you soon | Opens a WhatsApp sharing link. Choose the recipient and send manually. The text goes into the URL and can appear in browser history. |
| Send a message to Jordan on WhatsApp saying I will be there soon | Sends directly without a confirmation prompt. Use one visible WhatsApp Web tab in English Chrome, a unique saved name or local alias and an empty message box. Shruti checks the chat and dictated text, then invokes Send once. Check the chat before retrying an uncertain result. |
| Draft a WhatsApp message to Jordan saying I will be there soon | Leaves the message for review. “Message Jordan saying hello” also prepares a draft. Email always requires manual sending. |
| Remember the email for my professor is alex at example dot org | Saves a local address using Windows account encryption in %LOCALAPPDATA%\Shruti\email-contacts.bin. Use “forget the email for my professor” before changing it. |
| Email my professor with subject Meeting saying Can we meet tomorrow? | Asks the default mail app to open a draft. You can also dictate an address instead of the name. Check the account, address and message before sending. |
| Gmail my professor saying I will be there soon | Opens a Gmail compose link using the browser's current account. The address, subject and body are in the URL and may appear in history. Avoid sensitive content. |
| Send an email on Gmail to my professor with subject Meeting saying Can we meet Wednesday? | Opens a draft for review even when you say “send”. Check the From account, To address, subject and message. Only you press Send. You can also say “email my professor via Gmail” followed by “saying” and your message. |
| Open my unread emails / Show unread emails from my professor | Opens Gmail results in the browser without inbox permission. |
| Check my unread emails / Summarize my important emails | [Connect Gmail](GMAIL.md) first. Reads up to five sender names, subjects and short excerpts locally with Heart. Important uses Gmail's important and unread labels. |
| Find emails from Alex / Search my inbox for exam | Reads up to five matching previews. |
| Read the first email / Draft a reply to the first email saying thank you | Uses the last results for five minutes. Opens a new compose window for manual review. |
| Latest news / Morning briefing | Fetches up to three Google News India English RSS headlines. The briefing starts with today's date and local agenda. |
| Good morning / Good morning in Pune | Date, Open-Meteo weather (Nashik by default), today's local calendar, remaining reminders today and India headlines. The city goes to Open-Meteo. |
| Good morning and play quiet piano | Requests music after uninterrupted speech. The existing music service receives the search. Skip the music phrase to keep listening for follow-ups. |
| Start study mode | Starts a 25-minute timer named study and reads the local to-do list. Say “cancel my study timer” to stop it. |
| Set a timer for 20 minutes, open Calculator and play relaxing music | Combine one timer, Calculator, Notepad and an optional final music request. Start with the timer or an app. Shruti checks the steps before starting, then queues music for after the spoken response. Interrupting does not undo completed steps. |
| Good night | Reads saved alarms and tomorrow's local calendar. Leaves power settings and alarms unchanged. |
| Create a routine called campus with weather in Pune then calendar then news | Save up to six distinct steps separated by “then”. Stored under Windows account encryption in %LOCALAPPDATA%\Shruti\routines.bin. |
| Run routine campus / Show routine campus / List my routines / Forget routine campus | Run, inspect, list or remove saved routines. Forget an existing name before reusing it. |
| What's happening in Nashik today? / Tell me the latest technology news / Give me today's cricket updates | Sends the topic or city to Google News. Reads up to three items published within the last 24 hours in feed order. Cricket updates are headlines, not live scores. |
| Tell me more about the second headline | Uses the latest set in memory for ten minutes. Gives the publication time and related headline when available. A new search replaces the set, even if the search fails. |
| Open the first story | Requests the corresponding Google News article in your default browser. The browser can follow redirects to the publisher. |
| Directions to Nashik | Sends the destination to Google Maps for route planning. |
| Give me driving directions from Nashik to Pune / Walking directions to City Centre Mall / Directions to college by scooter | Opens Google Maps with the requested mode. Bus and train requests select public transport. Availability depends on the route. |
| Check traffic from Nashik to Mumbai / How long will it take to drive from Nashik to Pune? | Check the estimate in Maps. Shruti does not read traffic or travel times aloud. |
| Find nearby restaurants / Find cafes near Nashik Road / Show me Central Park on Google Maps | Opens a place search. Google receives the search or route and your browser may save the URL. If location is unavailable, specify a city or landmark. |
| Export water my plants to my calendar tomorrow at 9 AM | Writes a one-hour .ics draft and asks Windows to open it in the associated calendar app. You must review and save/import it. No Google/Outlook calendar insertion is claimed. |
| Call Ma on WhatsApp | Uses signed-in Chrome, verifies a unique contact and its audio-call button before clicking. Similar or ambiguous names can still fail safely. |
| What's the weather in Nashik tomorrow | Uses the existing online weather handler. |
| Open Calculator | Launches an allowlisted Windows app. |

Routine steps include date, time, weather, weather in a city, calendar, tomorrow's calendar, reminders, alarms, to-do list, shopping list, study timer and news. A final step can say “play” followed by a song or music request. A routine cannot send messages or place calls. Interrupting a spoken result does not undo completed steps such as starting a timer.

Local events, lists and notes use Windows account encryption in `%LOCALAPPDATA%\Shruti\organizer.bin`. Past entries remain on disk. Recognized organizer commands skip AI chat memory. Results can still appear in notifications, the last-request view and configured speech output. Avoid sensitive text. Misrecognized commands can follow normal AI routing.

Run `--conversation-organizer-test` with a report path for isolated checks. The separate `--conversation-daily-live-test` probes media availability and retrieves news without controlling playback.

## Alarm behavior

Alarm confirmations and list results also request Windows notifications. "List my alarm" and "list my alarms" both work. A combined request such as "set alarm for 15:26 p.m. list my alarm" saves and lists the alarm. Consistent redundant 24-hour/PM recognition is accepted (15:26 PM means 3:26 PM); contradictory 15:26 AM is rejected. Arbitrary extra commands are not silently discarded or executed.

Timer confirmations and status also request a short Windows notification, independent of Chloe's service. Notifications can be hidden by Windows notification settings; Ctrl+Shift+F12 still shows the latest result. Timer names are local labels, not contacts. A duplicate name is rejected rather than resetting an existing countdown. At expiry, the notification identifies the named timer; the same local beep/dismissal is used. A paused timer does not expire. Restarting Shruti clears both running and paused timers.

Include AM/PM, or a 24-hour clock such as 18:30. Spoken whole hours such as seven AM work. Without a day, a passed clock time means its next occurrence tomorrow. An explicitly passed time today is rejected. One-time weekday requests mean the next occurrence of that weekday.

Alarms are checked approximately every ten seconds while Shruti is running. Windows must be awake; Shruti does not change power settings or wake a sleeping/off laptop. On reopening, alarms due before startup are skipped silently. Alarms missed by more than thirty seconds (for example during sleep) are also skipped. This short tolerance accommodates the polling loop. Daily/weekly alarms advance to their next occurrence. Times overlapping a daylight-saving clock change are rejected or skipped for recurring alarms.

Dates can come before or after the time: "set alarm for 15:30 for tomorrow", "set alarm for 3:30 PM for day after tomorrow", "set alarm for Monday at 8 PM", or "set alarm for 1st January at 8 PM". Monday means the nearest future Monday occurrence (today if it is Monday and the time is still ahead). A named date without a year means its next valid future occurrence; 29 February can therefore resolve to the next leap year. An explicit year is honored, and past dates, yesterday and impossible dates such as 31 April are rejected. Confirmations include the full year. Numeric ambiguous dates such as 01/02 are not supported: use a month name.

The generated beep uses local Windows audio and needs no paid TTS request. It stops after thirty seconds or dismissal. Windows volume/notification settings still apply. Spoken confirmations continue to use the exact configured Inworld Chloe voice. An Inworld HTTP 402 can block speech even when the action itself succeeded; no alternate voice or billing change is made.

Alarm data is stored in `%LOCALAPPDATA%\Shruti\alarms.bin` using Windows user encryption. Calendar drafts are plain event files under `%LOCALAPPDATA%\Shruti\CalendarDrafts`; keep or delete them as needed. They are excluded from Git. Drafts are not automatically deleted after import because Shruti cannot verify whether import succeeded.

## Validation and remaining gaps

Automated scheduling tests cover actual encrypted persistence, restart recovery, one-shot expiry, silent missed-alarm handling, cancellation, duplicate prevention, invalid times, negated requests, calendar text escaping/UTF-8 folding and calendar-launch failure reporting. The date diagnostic additionally checks relative dates, nearest weekdays, year rollover, leap days and invalid dates. Their clock and calendar launcher are simulated. The user confirmed a real basic alarm rang; future-date microphone recognition and cloud-calendar saving remain unverified.

The calendar format follows [RFC 5545](https://www.rfc-editor.org/rfc/rfc5545). The first version creates one-time one-hour events only; recurring calendar events, arbitrary durations, attendees, account selection and direct cloud synchronization are not connected. No general PC-control extension is installed. Unsupported actions must be implemented and tested individually.

Run the scheduling diagnostic with `Shruti.exe --conversation-scheduling-test C:\path\scheduling-report.txt`. Use a writable local report path. The diagnostic uses temporary isolated files and does not add personal alarms or calendar events.

### Automatic notifications

While Shruti runs, it checks every 15 seconds. Right-click the Shruti tray icon and open **Proactive alerts** to switch each category on or off or send a test notification. Windows may suppress pop-ups. Event and reminder titles can appear in notification history.

- Local calendar alerts start 10 minutes before the event and flag overlapping one-hour events. If Shruti was busy, it can still notify you within two minutes of the start. This does not read Google Calendar.
- Local reminder previews start five minutes before the due time. The last minute is reserved for the existing due-time reminder, which still runs even if previews are disabled.
- Battery alerts trigger at 20% and 10% or below while unplugged. Recharging to 25% resets both alerts.
- The new alerts wait for Shruti to be idle and unlocked. **Speak alerts when idle** also runs the usual reminder voice and follow-up listening. A cloud voice receives spoken text if selected. Shruti does not detect unrelated phone calls.
- Settings and recent notification markers use Windows account encryption in %LOCALAPPDATA%\Shruti\proactive.bin. Closing Shruti stops these checks.
