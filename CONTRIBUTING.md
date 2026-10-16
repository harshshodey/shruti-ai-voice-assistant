# Contributing

Keep Shruti focused on its floating orb interaction. Preserve the orb design, physical Left Alt behavior, Vosk recognition, three-second speech endpoint, interruption, follow-up context and exact configured Chloe voice. Avoid introducing a dashboard or automatic model/voice fallback.

Use small changes with an explanation of the user-visible problem. Never commit API keys, `.env` files, model weights, audio, logs, downloaded dependencies or build outputs. Use placeholders in examples.

Run the checks in [docs/TESTING.md](docs/TESTING.md). Explain whether evidence comes from live services/hardware, a recording, simulated time or mocks. Do not represent mocked model output as an actual provider answer. Cloud and TTS tests require your own account and can consume its allowance; ask before using another person's quota.

Test desktop actions through the fixed allowlist. Do not add unrestricted shell execution or claim a task finished just because an API accepted it. Sensitive/destructive actions require a separate confirmation design and tests.

Submit changes under the repository's MIT license for original code, retain third-party notices, and disclose the source/license of contributed assets. Do not publish private user logs or service-provider benchmark material without reviewing its terms.

