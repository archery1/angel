#!/usr/bin/env bash
set -Eeuo pipefail

export PATH="$HOME/.local/bin:$HOME/.codex/bin:$PATH"
mkdir -p "$HOME/.local/bin"

if ! command -v unity >/dev/null 2>&1; then
  curl -fsSL https://unity.com/install.sh | bash
fi

if ! command -v codex >/dev/null 2>&1; then
  curl -fsSL https://chatgpt.com/codex/install.sh | sh
fi

export PATH="$HOME/.local/bin:$HOME/.codex/bin:$PATH"
grep -Fqx 'export PATH="$HOME/.local/bin:$HOME/.codex/bin:$PATH"' "$HOME/.bashrc" 2>/dev/null || \
  printf '\nexport PATH="$HOME/.local/bin:$HOME/.codex/bin:$PATH"\n' >> "$HOME/.bashrc"

echo "=== Installed tools ==="
unity --version
codex --version

echo "=== Installing Unity skills/plugin for Codex ==="
unity setup codex --yes

echo "=== Cloud workspace setup complete ==="
echo "Next: run 'codex' and sign in with your ChatGPT account."
echo "This workspace does not install the full Unity Editor automatically."
