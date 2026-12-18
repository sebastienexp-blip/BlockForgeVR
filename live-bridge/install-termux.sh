#!/data/data/com.termux/files/usr/bin/bash
# Installation du pont live BlockForge VR dans Termux (une seule fois) :
#   curl -sL https://raw.githubusercontent.com/sebastienexp-blip/BlockForgeVR/main/live-bridge/install-termux.sh | bash
set -e
DEST="$HOME/bf-live"
RAW="https://raw.githubusercontent.com/sebastienexp-blip/BlockForgeVR/main/live-bridge"
command -v node >/dev/null 2>&1 || pkg install -y nodejs
mkdir -p "$DEST"
cd "$DEST"
for f in bf-live.mjs normalize.mjs photos.mjs package.json; do curl -sfL "$RAW/$f" -o "$f"; done
npm install --omit=dev --no-audit --no-fund
cat > "$PREFIX/bin/bfl" <<'EOS'
#!/data/data/com.termux/files/usr/bin/bash
# bfl : lance le pont live BlockForge VR (garde le téléphone éveillé pendant le live).
termux-wake-lock 2>/dev/null || true
if [ "$1" = "maj" ]; then curl -sL https://raw.githubusercontent.com/sebastienexp-blip/BlockForgeVR/main/live-bridge/install-termux.sh | bash; exit; fi
cd "$HOME/bf-live" && exec node bf-live.mjs "$@"
EOS
chmod +x "$PREFIX/bin/bfl"
echo ""
echo "✅ Pont installé."
echo "   Lance-le avec :  bfl"
echo "   (pseudo TikTok demandé la 1re fois ; « bfl --test » pour essayer sans live ; « bfl maj » pour mettre à jour)"
echo "   Tous les réglages se font dans le jeu : montre → onglet Live."
