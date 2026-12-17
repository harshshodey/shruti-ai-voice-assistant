# Connect Shruti to Google Calendar on Windows

This optional helper copies **all future Shruti calendar event titles and times** into a separate Google calendar called Shruti. It skips notes, lists, alarms, reminders and past events. It only adds events. Changes and cancellations on either side do not carry across. Delete unwanted copies in Google Calendar yourself. No attendees are invited. Local events use your laptop's time zone.

## One-time Google setup

1. Sign in to [Google Cloud Console](https://console.cloud.google.com/) with the Google account you use on your phone. Select the project menu at the top, then **New Project**. Name it Shruti and select **Create**. Select that project. Stop if asked to activate billing or enter a card.
2. Open [Google Calendar API](https://console.cloud.google.com/apis/library/calendar-json.googleapis.com) and click **Enable**.
3. Open [Google Auth Platform](https://console.cloud.google.com/auth/overview). If prompted, click **Get started**. Enter Shruti, choose your support email, choose **External** for a personal account, enter your contact email, and finish the wizard. Leave the app in testing.
4. In **Audience**, find **Test users**, click **Add users**, add your own Google account and save. In **Data Access**, choose **Add or remove scopes** and add only `https://www.googleapis.com/auth/calendar.app.created`. Update and save.
5. In **Clients**, click **Create client**. Select **Desktop app**, name it Shruti Windows, and click **Create**. Download the JSON file. Keep it private.
6. Press Windows + R, enter `%LOCALAPPDATA%\Shruti` and press Enter. Move the downloaded file into that folder. In Explorer select **View → Show → File name extensions** and rename the file to `google-desktop.json`. Avoid a double .json extension. Never paste it into chat or Git.
7. Double-click **Start-Calendar-Sync.cmd** in the Shruti project folder. Sign in with your test account. Check the project identity and requested permissions before continuing. Stop if the app is unfamiliar, the permissions cover unrelated calendars, or Google blocks access. Leave the window open. Close it to stop further checks. Run it again after a restart if needed.
8. Say “Hey Shruti, add study group to my calendar tomorrow at 3 PM.” Wait one minute and check [Google Calendar](https://calendar.google.com/) with the Shruti calendar visible. On your phone, check the same account and enable the Shruti calendar in the calendar menu. Check the event time.

## Troubleshooting

The helper keeps its Google refresh token encrypted for your Windows user in `%LOCALAPPDATA%\Shruti\google-calendar.bin`. Do not share that file. A test app may require renewed sign-in. If access expires, close the window, check the project's test users and reconnect as needed. Removing local state can create a second calendar on the next connection. Revoke access in your [Google account connections](https://myaccount.google.com/connections) to disconnect. Previously uploaded events remain.

[Google setup guide](https://developers.google.com/workspace/calendar/api/quickstart/python) · [Calendar scopes](https://developers.google.com/workspace/calendar/api/auth) · [Desktop OAuth](https://developers.google.com/identity/protocols/oauth2/native-app)
