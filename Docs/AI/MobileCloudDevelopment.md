# AR STRIKE — Mobile cloud development

This branch adds a GitHub Codespaces configuration for working on AR STRIKE from a phone browser.

## What it prepares

- Ubuntu 24.04 remote development container
- Node.js 22
- Unity CLI
- Codex CLI
- Unity's Codex plugin and Unity skills, including the Unity project onboarding/new-project workflows

## Start from a phone

1. Open this branch in GitHub:
   https://github.com/archery1/angel/tree/feature/mobile-cloud-unity
2. Choose **Code → Codespaces → Create codespace on feature/mobile-cloud-unity**.
3. Wait for the browser-based VS Code workspace to finish creating.
4. Open **Terminal → New Terminal** and run:
   `codex`
5. Choose **Sign in with ChatGPT** and complete the browser sign-in.
6. In Codex, ask it to inspect the existing AR STRIKE project. Do not ask it to create a new project from scratch.

## Important limits

- This installs the CLIs and agent skills; it does not install the full Unity Editor or Android build modules automatically.
- The project currently targets Unity `6000.7.1f1`. Installing the Editor and Android modules later requires substantial remote storage and compute.
- The Codespace is a remote cloud machine and can consume the GitHub account's included Codespaces quota. Stop the Codespace when finished.
- The existing Android build workflow still needs a valid Unity Personal license secret before it can produce an APK.
- This branch is separate from the gameplay branch. Do not merge it into the gameplay branch until the mobile setup has been tested.

## Validation

After setup, verify:

```bash
unity --version
codex --version
unity skill show --skill new-unity-project
```
