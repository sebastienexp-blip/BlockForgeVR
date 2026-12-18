#!/usr/bin/env node
// BlockForge VR — pont TikTok LIVE pour Termux.
//
// Rôle unique : lire ton live TikTok (commentaires, cadeaux, likes, abonnements, partages, arrivées) et le relayer
// au casque Quest par le Wi-Fi. AUCUN réglage ici : toutes les règles se règlent dans le jeu (montre → onglet Live).
//
// Le casque trouve le pont tout seul (annonce UDP sur le réseau local + recherche du port 8790).
// Utilisation :  bfl                (pseudo demandé la première fois, puis mémorisé)
//                bfl autre_pseudo   (change de compte)
//                bfl --test         (faux commentaires et cadeaux, pour essayer sans être en live)

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import http from 'node:http';
import dgram from 'node:dgram';
import readline from 'node:readline';
import { WebSocketServer } from 'ws';
import { normalizeChat, normalizeGift, normalizeLike, normalizeSimple, dedupKey } from './normalize.mjs';
import { handlePhotoRequest, isAllowedPhotoUrl, photoStats } from './photos.mjs';

export const VERSION = '1.0.0';
export const WS_PORT = 8790;
export const UDP_PORT = 8791;
const CONFIG_PATH = path.join(os.homedir(), '.bf-live.json');
const log = (...m) => console.log(new Date().toLocaleTimeString('fr-FR'), ...m);

/** Convertit un événement normalisé en message compact pour le jeu (null = ne rien envoyer). */
export function toGame(ev) {
  const msg = baseGame(ev);
  if (!msg) return null;
  // Photo de profil : le casque la télécharge sur le pont (WebP converti en PNG), chemin relatif au pont
  const url = ev.user?.avatarUrl || '';
  if (isAllowedPhotoUrl(url)) msg.av = `/photo?u=${encodeURIComponent(url)}`;
  return msg;
}

function baseGame(ev) {
  const n = ev.user?.nickname || ev.user?.uniqueId || '';
  const u = ev.user?.uniqueId || ev.user?.userId || '';
  switch (ev.type) {
    case 'chat': return ev.comment ? { t: 'chat', n, u, m: ev.comment.slice(0, 200) } : null;
    case 'gift':
      // Un cadeau en série (combo) est envoyé une seule fois, à la fin de la série, avec le total.
      if (ev.streakable && !ev.repeatEnd) return null;
      return { t: 'gift', n, u, g: ev.giftName || 'Cadeau', c: ev.repeatCount || 1, d: ev.diamondCount || 0 };
    case 'like': return { t: 'like', n, u, c: ev.likeCount || 1, total: ev.totalLikes || 0 };
    case 'follow': return { t: 'follow', n, u };
    case 'share': return { t: 'share', n, u };
    case 'member': return { t: 'join', n, u };
    case 'subscribe': return { t: 'sub', n, u };
    default: return null;
  }
}

/** Adresses de diffusion du réseau local (Termux peut refuser la lecture des interfaces : repli sur 255.255.255.255). */
export function broadcastTargets() {
  const out = new Set(['255.255.255.255']);
  try {
    for (const list of Object.values(os.networkInterfaces())) {
      for (const a of list || []) {
        if (a.family !== 'IPv4' || a.internal) continue;
        const ip = a.address.split('.').map(Number);
        const mask = (a.netmask || '255.255.255.0').split('.').map(Number);
        out.add(ip.map((b, i) => (b & mask[i]) | (~mask[i] & 255)).join('.'));
      }
    }
  } catch { /* Android : lecture des interfaces interdite */ }
  return [...out];
}

export function localIPs() {
  const ips = [];
  try {
    for (const list of Object.values(os.networkInterfaces())) for (const a of list || []) if (a.family === 'IPv4' && !a.internal) ips.push(a.address);
  } catch { /* ignoré */ }
  return ips;
}

async function ask(q) {
  const rl = readline.createInterface({ input: process.stdin, output: process.stdout });
  return new Promise((res) => rl.question(q, (a) => { rl.close(); res(a.trim()); }));
}

async function main() {
  const args = process.argv.slice(2);
  const testMode = args.includes('--test');
  let config = { username: '', signApiKey: '' };
  try { config = { ...config, ...JSON.parse(fs.readFileSync(CONFIG_PATH, 'utf8')) }; } catch { /* première fois */ }
  const cliUser = args.find((a) => !a.startsWith('--'));
  if (cliUser) config.username = cliUser.replace(/^@/, '');
  if (!testMode && !config.username) config.username = (await ask('Ton pseudo TikTok (sans @) : ')).replace(/^@/, '');
  try { fs.writeFileSync(CONFIG_PATH, JSON.stringify(config, null, 2)); } catch { /* ignoré */ }

  // ── serveur pour le casque ──
  const server = http.createServer(async (req, res) => {
    if (await handlePhotoRequest(req, res)) return;
    res.writeHead(200, { 'Content-Type': 'text/plain; charset=utf-8' });
    res.end(`BlockForge VR — pont live v${VERSION}`);
  });
  const wss = new WebSocketServer({ server });
  let tiktok = { s: 'démarrage', x: '' };
  const stats = { chat: 0, gift: 0, like: 0, follow: 0, share: 0, member: 0, doublons: 0 };
  const send = (msg) => { const j = JSON.stringify(msg); for (const c of wss.clients) if (c.readyState === 1) c.send(j); };
  const status = (s, x = '') => { tiktok = { s, x }; send({ t: 'status', s, x }); };

  wss.on('connection', (ws, req) => {
    log(`🥽 Casque connecté (${req.socket.remoteAddress?.replace('::ffff:', '')})`);
    ws.send(JSON.stringify({ t: 'status', s: tiktok.s, x: tiktok.x }));
    ws.on('message', (data) => {
      try {
        const m = JSON.parse(String(data));
        if (m.t === 'hello') log(`🥽 ${m.x}`);
        else if (m.t === 'log') log(`🎮 ${m.x}`);
      } catch { /* ignoré */ }
    });
    ws.on('close', () => log('🥽 Casque déconnecté'));
  });
  server.on('error', (e) => { console.error(`Port ${WS_PORT} occupé (${e.message}). Le pont tourne déjà ? Ferme l'autre session Termux.`); process.exit(1); });
  server.listen(WS_PORT, '0.0.0.0');

  // ── annonce sur le Wi-Fi pour que le casque trouve le pont ──
  const udp = dgram.createSocket('udp4');
  udp.on('error', () => { /* réseau indisponible : le casque cherchera le port 8790 */ });
  udp.bind(() => { try { udp.setBroadcast(true); } catch { /* ignoré */ } });
  const announce = Buffer.from(`BFLIVE ${WS_PORT} ${VERSION}`);
  setInterval(() => { for (const t of broadcastTargets()) udp.send(announce, UDP_PORT, t, () => {}); }, 2000);

  // ── anti-doublons + envoi ──
  const seen = new Set(); const order = [];
  const relay = (ev) => {
    if (!ev || !ev.user) return;
    const k = dedupKey(ev);
    if (k) { if (seen.has(k)) { stats.doublons++; return; } seen.add(k); order.push(k); if (order.length > 5000) seen.delete(order.shift()); }
    stats[ev.type] = (stats[ev.type] || 0) + 1;
    const msg = toGame(ev);
    if (!msg) return;
    if (msg.t === 'chat') log(`💬 ${msg.n} : ${msg.m}`);
    else if (msg.t === 'gift') log(`🎁 ${msg.n} : ${msg.g} x${msg.c}`);
    else if (msg.t === 'follow') log(`➕ ${msg.n} s'abonne`);
    send(msg);
  };

  const ips = localIPs();
  log(`BlockForge VR — pont live v${VERSION}`);
  log(`📡 En attente du casque sur le Wi-Fi${ips.length ? ' (' + ips.join(', ') + ':' + WS_PORT + ')' : ''} — le casque et ce téléphone doivent être sur le même réseau.`);
  log('⚙️  Tous les réglages se font dans le jeu : montre → onglet Live.');

  if (testMode) {
    status('test', 'événements simulés');
    log('🧪 Mode test : faux commentaires et cadeaux toutes les 2 secondes');
    const names = ['Lucie', 'Max', 'Inès', 'Tom', 'Sarah', 'Nico'];
    const words = ['salut !', '!zombie', 'trop fort', '!vache', '!boom', 'GG', '!nuit', '!saut'];
    const gifts = ['Rose', 'Rose', 'TikTok', 'Finger Heart', 'Doughnut', 'Perfume'];
    let i = 0;
    setInterval(() => {
      i++;
      const user = { userId: `t${i % 6}`, uniqueId: `test_${i % 6}`, nickname: names[i % 6], avatarUrl: '' };   // en test : avatar généré par le jeu
      relay({ type: 'chat', msgId: `c${i}`, user, comment: words[i % words.length] });
      if (i % 3 === 0) relay({ type: 'gift', msgId: `g${i}`, user, giftName: gifts[i % gifts.length], diamondCount: 1, repeatCount: 1 + (i % 4), repeatEnd: true, streakable: true });
      if (i % 4 === 0) relay({ type: 'like', msgId: `l${i}`, user, likeCount: 15 });
      if (i % 9 === 0) relay({ type: 'follow', msgId: `f${i}`, user });
    }, 2000);
  } else {
    await startTikTok(config, relay, status);
  }

  setInterval(() => log(`📊 com. ${stats.chat} · cadeaux ${stats.gift} · likes ${stats.like} · abonnés ${stats.follow} · casques ${wss.clients.size} · photos ${photoStats.servies}/${photoStats.echecs} échecs · TikTok : ${tiktok.s}`), 60000);
  process.on('SIGINT', () => { log('Arrêt du pont'); process.exit(0); });
}

async function startTikTok(config, relay, status) {
  let lib;
  try { lib = await import('tiktok-live-connector'); }
  catch { console.error('Bibliothèque absente : relance l\'installation (install-termux.sh).'); process.exit(1); }
  const m = lib.default ?? lib;
  const Conn = m.TikTokLiveConnection ?? lib.TikTokLiveConnection ?? m.WebcastPushConnection ?? lib.WebcastPushConnection;
  const E = m.WebcastEvent ?? lib.WebcastEvent ?? {};
  const C = m.ControlEvent ?? lib.ControlEvent ?? {};
  const ev = (name, legacy) => E[name] ?? legacy;
  const options = { processInitialData: false, enableExtendedGiftInfo: false, fetchRoomInfoOnConnect: true };
  if (config.signApiKey) options.signApiKey = config.signApiKey;
  log(`🔴 Live TikTok : @${config.username}`);
  let delay = 3000, conn = null, connecting = false, timer = null;
  const retry = (ms) => { if (timer) return; const w = ms ?? delay; delay = Math.min(delay * 2, 60000); timer = setTimeout(() => { timer = null; connect(); }, w); };
  const connect = async () => {
    if (connecting) return;
    connecting = true;
    try { conn?.removeAllListeners?.(); conn?.disconnect?.(); } catch { /* ignoré */ }
    conn = new Conn(config.username, options);
    conn.on(ev('CHAT', 'chat'), (d) => relay(normalizeChat(d)));
    conn.on(ev('GIFT', 'gift'), (d) => relay(normalizeGift(d)));
    conn.on(ev('LIKE', 'like'), (d) => { const l = normalizeLike(d); l.totalLikes = Number(d?.totalLikeCount ?? d?.totalLikes ?? 0) || 0; relay(l); });
    conn.on(ev('FOLLOW', 'follow'), (d) => relay(normalizeSimple('follow', d)));
    conn.on(ev('SHARE', 'share'), (d) => relay(normalizeSimple('share', d)));
    conn.on(ev('MEMBER', 'member'), (d) => relay(normalizeSimple('member', d)));
    if (E.SUBSCRIBE || !E.CHAT) conn.on(ev('SUBSCRIBE', 'subscribe'), (d) => relay(normalizeSimple('subscribe', d)));
    conn.on(ev('STREAM_END', 'streamEnd'), () => { status('terminé', 'live terminé'); log('⏹ Live terminé'); retry(30000); });
    conn.on(C.DISCONNECTED ?? 'disconnected', () => { status('déconnecté'); log('⚠️ Déconnecté de TikTok, reconnexion…'); retry(); });
    conn.on(C.ERROR ?? 'error', () => { /* incidents de décodage : sans effet */ });
    try {
      await conn.connect();
      delay = 3000;
      status('connecté', '@' + config.username);
      log('✅ Connecté au live');
    } catch (e) {
      const msg = String(e?.message || e);
      const offline = /offline|not.?live|isn'?t online|LIVE has ended|user_not_found|19881007|room ?id/i.test(msg);
      status(offline ? 'pas de live' : 'erreur', offline ? 'lance ton live TikTok' : msg.slice(0, 100));
      log(offline ? '⏳ Pas de live en cours, nouvel essai dans 20 s…' : `❌ ${msg}`);
      retry(offline ? 20000 : undefined);
    } finally { connecting = false; }
  };
  connect();
}

if (process.argv[1] && path.resolve(process.argv[1]) === path.resolve(new URL(import.meta.url).pathname)) main();
