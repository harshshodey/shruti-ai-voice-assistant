# Security

Never post a credential in an issue. Use GitHub's private vulnerability-reporting feature if enabled; otherwise report the issue without secrets and request a private channel. Do not assume a public issue is private.

Provider credentials belong in Windows User environment variables. The launcher gives them to the companion server and removes them from the desktop process. They are not sent to a browser, stored in localStorage, written into JSON settings or included in release files. Environment variables are not an encrypted secret vault; software running under your Windows account may be able to access them. Do not run Shruti alongside untrusted local software.

The companion binds only to `127.0.0.1`. It rejects browser origins, checks the loopback Host and desktop headers, limits input and concurrency, and sanitizes errors. Follow the local-session authentication requirements described in the architecture guide. Do not expose this service through a tunnel or reverse proxy.

Recognized text and included active history leave the device when a cloud brain is explicitly selected. Heart runs locally. Selecting Inworld sends generated reply text to that service even with local Qwen. Review provider terms before sending sensitive information. This project does not promise zero retention, unlimited availability or free hosted service.

Desktop actions are fixed and validated. No arbitrary model text is executed as shell code. Requests and speech must be cancellable; malformed/incomplete answers are rejected before playback.

Before publication, run the source/history/artifact scan in `tools/check_release.py` and inspect the staged files and archives. A clean scan reduces risk but cannot prove the absence of every secret. If a key is accidentally committed, stop publication, revoke/rotate it through its provider and remediate history with a backup before pushing. Merely deleting it in a later commit is insufficient.

The project is experimental and has not undergone an independent security audit. Supported release: the latest published prerelease. Security fixes should preserve existing user work and avoid silently changing paid-service or privacy settings.

