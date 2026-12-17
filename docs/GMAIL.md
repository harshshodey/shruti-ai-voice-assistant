# Gmail previews and review-only replies

## Connect on Windows

1. Select the same project as Shruti's desktop client in [Google Cloud](https://console.cloud.google.com/). Enable the [Gmail API](https://console.cloud.google.com/apis/library/gmail.googleapis.com). Stop if asked to pay.
2. In [Data Access](https://console.cloud.google.com/auth/scopes), add and save `https://www.googleapis.com/auth/gmail.readonly`. Keep existing calendar settings. For a testing project make sure your Google account is a test user under Audience.
3. If you already have %LOCALAPPDATA%\Shruti\google-desktop.bin, skip this step. Otherwise create a Desktop app under Clients and run `powershell.exe -NoProfile -File .\Sync-Calendar.ps1 -ImportClient` from the project folder. Enter the desktop client details only in the local form. Keep credentials private.
4. Double-click Connect-Gmail.cmd. Sign in to your own account and review the read permission. Stop if you don't recognize the project or see send, modify or delete permissions. Wait for the connected message. If access expires, repeat this step.

## Try it in private

Say “Hey Shruti, check my unread emails.” Then wake Shruti again and say “Read the first email.” Try “Summarize my important emails” for unread mail marked important by Gmail, or “Find emails from Alex.” These are up to five short previews with Gmail snippets. Shruti does not download attachments or read whole threads.

“Hey Shruti, draft a reply to the first email saying thank you” opens Gmail compose with the sender and a reply subject. This is a new message and may appear outside the original thread. Check the sending account, recipient and wording. Only you click Send. A different Reply-To address or multiple recipients block automatic addressing. Treat mail as untrusted. Never rely on display names alone.

## Privacy

Read-only access allows reading the mailbox. Shruti requests inbox search results, headers and snippets on demand. Google receives the search. The local Heart voice reads results aloud, so people nearby can hear them. Email results are excluded from AI history and cloud speech. The latest results are available for five minutes or until another search or exit. Browser history may retain compose URLs including recipient, subject and text.

Google tokens are encrypted for your Windows account. To disconnect locally, close Shruti and remove only %LOCALAPPDATA%\Shruti\google-inbox.bin. For full revocation use [Google account connections](https://myaccount.google.com/connections). Revoking the shared project's access may require signing in again for Calendar too.
