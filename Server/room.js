// Volcano Rush online relay: the logic of one room (shared by the Node server and the Cloudflare Worker).
//
// The server does not know the game rules. It only:
//   * keeps the list of players of a room (max 4), their character, who is the host and who is connected;
//   * starts the game (random seed shared by everybody);
//   * numbers every game action ("act") and sends it to every player, the sender included.
//     All the games apply the actions in this order, so they stay identical;
//   * keeps the list of actions, so a player who lost the connection (or restarted the game)
//     can get the actions he missed and catch up;
//   * relays the chat of the room (short text, limited rate). The last messages are kept in memory only, with the room.
//
// A "connection" given to this class is any object with send(text), close(code, reason)
// and a field "create" (true when the client asked to create the room).

export const PROTOCOL = 1;
export const MAX_PLAYERS = 4;
export const CHARACTERS = ["Knight", "Witch", "Jester", "Werewolf"];
export const CODE_ALPHABET = "ABCDEFGHJKMNPQRSTUVWXYZ23456789"; // no 0/O, 1/I/L: easy to read aloud
const MAX_LOG = 50000;          // actions kept per game
const MAX_MESSAGE = 16 * 1024;  // bytes
const MAX_CHAT = 200;           // characters per chat message
const CHAT_HISTORY = 30;        // chat messages kept for players who join or come back
const CHAT_BURST = 5;           // at most 5 chat messages ...
const CHAT_WINDOW = 5000;       // ... every 5 s for each player
const SILENT_TIMEOUT = 25000;   // ms without any message -> the player is marked as disconnected

export function randomCode(length = 6) {
  let s = "";
  const bytes = new Uint8Array(length);
  crypto.getRandomValues(bytes);
  for (let i = 0; i < length; i++) s += CODE_ALPHABET[bytes[i] % CODE_ALPHABET.length];
  return s;
}

export function cleanCode(code) {
  if (typeof code !== "string") return null;
  code = code.trim().toUpperCase();
  return /^[A-Z0-9]{4,8}$/.test(code) ? code : null;
}

function cleanName(name) {
  if (typeof name !== "string") return "Player";
  name = name.replace(/[^\p{L}\p{N} _\-.]/gu, "").trim().slice(0, 16);
  return name || "Player";
}

// One line of plain text: no control or invisible formatting characters, at most MAX_CHAT characters.
function cleanChat(text) {
  if (typeof text !== "string") return "";
  text = text.replace(/\s/gu, " ").replace(/\p{C}/gu, "").replace(/ +/g, " ").trim();
  return [...text].slice(0, MAX_CHAT).join("");   // by code point: never cuts an emoji in two
}

export class Room {
  constructor(code, now = () => Date.now()) {
    this.code = code;
    this.now = now;
    this.players = [];     // {id, token, name, char, elo, slot, conn, present, status, lastSeen}
    this.hostId = 0;
    this.started = false;
    this.seed = 0;
    this.content = 1;      // game content (question bank...) of the room, set by its first player
    this.mode = 0;         // 0 Classic, 1 Rush, 2 Nightmare
    this.order = [];       // player ids in turn order (set at start)
    this.log = [];         // {seq, from, d}
    this.seq = 0;
    this.nextId = 1;
    this.chatLog = [];     // {id, from, name, text}
    this.chatId = 0;
    this.lastActivity = now();
  }

  get presentCount() { return this.players.filter(p => p.present).length; }
  isDead() { return this.presentCount === 0; }

  // ---- connection events -------------------------------------------------------------

  onMessage(conn, raw) {
    if (typeof raw !== "string") raw = new TextDecoder().decode(raw);
    if (raw.length > MAX_MESSAGE) return this.error(conn, "too_big");
    let m;
    try { m = JSON.parse(raw); } catch { return this.error(conn, "bad_json"); }
    if (!m || typeof m.t !== "string") return;
    this.lastActivity = this.now();
    const p = conn.player;
    if (p) p.lastSeen = this.now();
    this.dropSilentPlayers();

    if (m.t === "hello") return this.hello(conn, m);
    if (!p) return this.error(conn, "not_joined");
    switch (m.t) {
      case "ping": return this.send(conn, { t: "pong", time: m.time ?? 0 });
      case "setchar": return this.setChar(p, m.char);
      case "setmode": return this.setMode(p, m.mode);
      case "start": return this.start(p);
      case "status": return this.setStatus(p, m.s);
      case "act": return this.act(p, m.d);
      case "chat": return this.chat(p, m.text);
      case "leave": return this.leave(p);
      default: return this.error(conn, "unknown_type");
    }
  }

  onClose(conn) {
    const p = conn.player;
    if (!p || p.conn !== conn) return;   // an old connection of a player who already came back
    p.conn = null;
    if (!this.started) {
      this.players = this.players.filter(x => x !== p);   // in the lobby, a lost player leaves the room
    } else {
      p.present = false;
    }
    this.fixHost();
    this.broadcastRoom();
  }

  // ---- messages ----------------------------------------------------------------------

  hello(conn, m) {
    if (conn.player) return;
    if (m.v !== PROTOCOL) return this.fatal(conn, "version", "Different game version: update Volcano Rush.");
    // 1) A player of this room coming back (same secret token).
    const back = typeof m.token === "string" && m.token.length >= 16 ? this.players.find(x => x.token === m.token) : null;
    if (back) {
      if (back.conn && back.conn !== conn) {
        back.conn.player = null;
        back.conn.close(4000, "replaced");
      }
      back.conn = conn;
      back.present = true;
      back.status = this.started ? "sync" : "live";
      back.lastSeen = this.now();
      conn.player = back;
      this.welcome(conn, back);
      this.sendChatLog(conn);
      this.replay(conn, Number.isInteger(m.lastSeq) ? m.lastSeq : 0);
      this.fixHost();
      this.broadcastRoom();
      return;
    }
    // 2) A new player.
    if (conn.create && this.players.length > 0) return this.fatal(conn, "exists", "This room code is already used.");
    if (!conn.create && this.players.length === 0) return this.fatal(conn, "notfound", "No room with this code.");
    if (this.started) return this.fatal(conn, "started", "The game of this room has already started.");
    if (this.players.length >= MAX_PLAYERS) return this.fatal(conn, "full", "The room is full (4 players).");

    // Everybody must have the same questions, else the shared random numbers pick different ones.
    const content = Number.isInteger(m.content) ? m.content : 1;   // v4.1 and older do not send it
    if (this.players.length === 0) this.content = content;
    else if (content !== this.content) return this.fatal(conn, "version", "The players of this room have another game version. Everybody needs the same one.");

    let name = cleanName(m.name);
    const base = name;
    for (let i = 2; this.players.some(x => x.name.toLowerCase() === name.toLowerCase()); i++) name = (base.slice(0, 13) + " " + i);
    let char = CHARACTERS.includes(m.char) ? m.char : CHARACTERS[0];
    if (this.players.some(x => x.char === char)) char = CHARACTERS.find(c => !this.players.some(x => x.char === c));
    let slot = 0;
    while (this.players.some(x => x.slot === slot)) slot++;
    const p = {
      id: this.nextId++,
      token: crypto.randomUUID().replace(/-/g, ""),
      name, char,
      elo: Number.isFinite(m.elo) ? Math.max(0, Math.min(5000, Math.round(m.elo))) : 1000,
      slot, conn, present: true, status: "live", lastSeen: this.now(),
    };
    conn.player = p;
    this.players.push(p);
    this.players.sort((a, b) => a.slot - b.slot);
    this.fixHost();
    this.welcome(conn, p);
    this.sendChatLog(conn);
    this.broadcastRoom();
  }

  setChar(p, char) {
    if (this.started || !CHARACTERS.includes(char)) return;
    if (this.players.some(x => x !== p && x.char === char)) return this.error(p.conn, "char_taken");
    p.char = char;
    this.broadcastRoom();
  }

  setMode(p, mode) {
    if (this.started || p.id !== this.hostId || ![0, 1, 2].includes(mode)) return;
    this.mode = mode;
    this.broadcastRoom();
  }

  start(p) {
    if (this.started || p.id !== this.hostId) return;
    if (this.players.length < 2) return this.error(p.conn, "need_two");
    this.started = true;
    const r = new Uint32Array(1);
    crypto.getRandomValues(r);
    this.seed = r[0] & 0x7fffffff;
    this.order = this.players.map(x => x.id);
    this.broadcast({ t: "start", seed: this.seed, mode: this.mode, order: this.order, players: this.publicPlayers() });
    this.broadcastRoom();
  }

  setStatus(p, s) {
    if (s !== "live" && s !== "sync") return;
    if (p.status === s) return;
    p.status = s;
    this.broadcastRoom();
  }

  act(p, d) {
    if (!this.started || d === null || typeof d !== "object") return;
    const entry = { t: "act", seq: ++this.seq, from: p.id, d };
    this.log.push(entry);
    if (this.log.length > MAX_LOG) this.log.shift();
    this.broadcast(entry);
  }

  // Chat is separate from the game actions: it has no "seq" and can never desync a game.
  chat(p, text) {
    text = cleanChat(text);
    if (!text) return;
    const t = this.now();
    p.chatTimes = (p.chatTimes || []).filter(x => t - x < CHAT_WINDOW);
    if (p.chatTimes.length >= CHAT_BURST) return this.error(p.conn, "chat_fast");
    p.chatTimes.push(t);
    const entry = { id: ++this.chatId, from: p.id, name: p.name, text };
    this.chatLog.push(entry);
    if (this.chatLog.length > CHAT_HISTORY) this.chatLog.shift();
    this.broadcast({ t: "chat", ...entry });
  }

  leave(p) {
    if (p.conn) {
      const c = p.conn;
      this.onClose(c);
      c.player = null;
      c.close(1000, "left");
    }
  }

  // ---- helpers -----------------------------------------------------------------------

  dropSilentPlayers() {
    const limit = this.now() - SILENT_TIMEOUT;
    for (const p of [...this.players]) {
      if (p.present && p.conn && p.lastSeen < limit) {
        const c = p.conn;
        this.onClose(c);
        c.player = null;
        c.close(4001, "timeout");
      }
    }
  }

  fixHost() {
    const host = this.players.find(x => x.id === this.hostId);
    if (host && host.present) return;
    const next = this.players.find(x => x.present);
    this.hostId = next ? next.id : 0;
  }

  publicPlayers() {
    return this.players.map(x => ({ id: x.id, name: x.name, char: x.char, elo: x.elo, slot: x.slot, present: x.present, status: x.status }));
  }

  roomState() {
    return { t: "room", code: this.code, hostId: this.hostId, started: this.started, mode: this.mode, seq: this.seq, players: this.publicPlayers() };
  }

  welcome(conn, p) {
    this.send(conn, {
      t: "welcome", v: PROTOCOL, you: p.id, token: p.token, code: this.code,
      started: this.started, seed: this.seed, mode: this.mode, order: this.order, seq: this.seq,
      room: this.roomState(),
    });
  }

  replay(conn, lastSeq) {
    if (!this.started) return;
    for (const e of this.log) if (e.seq > lastSeq) this.send(conn, e);
  }

  sendChatLog(conn) {
    if (this.chatLog.length > 0) this.send(conn, { t: "chatlog", items: this.chatLog });
  }

  broadcastRoom() { this.broadcast(this.roomState()); }

  broadcast(obj) {
    const s = JSON.stringify(obj);
    for (const p of this.players) if (p.conn) p.conn.send(s);
  }

  send(conn, obj) { if (conn) conn.send(JSON.stringify(obj)); }
  error(conn, code) { this.send(conn, { t: "error", code }); }
  fatal(conn, code, text) {
    this.send(conn, { t: "error", code, text, fatal: true });
    conn.close(4002, code);
  }
}
