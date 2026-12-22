// Protocol tests of the relay. Usage:  node test-relay.js [ws://127.0.0.1:8787]
// (start the server first: node server-node.js). Works against the Cloudflare URL too.
const BASE = process.argv[2] || "ws://127.0.0.1:8787";
let failures = 0;
const check = (ok, what) => { console.log((ok ? "  ok   " : "  FAIL ") + what); if (!ok) failures++; };
const sleep = ms => new Promise(r => setTimeout(r, ms));

function client(path) {
  const ws = new WebSocket(BASE + path);
  const c = { ws, msgs: [], closed: false };
  ws.onmessage = ev => c.msgs.push(JSON.parse(ev.data));
  ws.onclose = () => { c.closed = true; };
  c.open = new Promise((res, rej) => { ws.onopen = res; ws.onerror = rej; });
  c.send = o => ws.send(JSON.stringify(o));
  c.wait = async (pred, ms = 3000) => {
    const t0 = Date.now();
    while (Date.now() - t0 < ms) { const m = c.msgs.find(pred); if (m) return m; await sleep(20); }
    return null;
  };
  c.last = t => [...c.msgs].reverse().find(m => m.t === t);
  return c;
}

async function hello(path, name, char, token, lastSeq, content) {
  const c = client(path);
  await c.open;
  c.send({ t: "hello", v: 1, name, char, elo: 1000, token, lastSeq, content });
  c.welcome = await c.wait(m => m.t === "welcome" || (m.t === "error" && m.fatal));
  return c;
}

(async () => {
  console.log("Relay tests on " + BASE);
  const code = "T" + Math.random().toString(36).slice(2, 7).toUpperCase().replace(/[^A-Z0-9]/g, "X");
  const a = await hello("/create?code=" + code, "Alice", "Knight");
  check(a.welcome && a.welcome.t === "welcome" && a.welcome.code === code, "create room " + code);
  const b = await hello("/room/" + code, "Bob", "Knight");
  check(b.welcome && b.welcome.t === "welcome", "join room");
  const room = await b.wait(m => m.t === "room" && m.players.length === 2);
  const bob = room && room.players.find(p => p.name === "Bob");
  check(bob && bob.char !== "Knight", "same character refused, Bob got " + (bob && bob.char));
  const same = await hello("/room/" + code, "alice", "Witch");
  const sameRoom = await same.wait(m => m.t === "room" && m.players.length === 3);
  check(sameRoom && sameRoom.players.some(p => p.name === "alice 2"), "duplicate name renamed");
  same.send({ t: "leave" });
  await sleep(200);
  const other = await hello("/room/" + code, "Newer", "Witch", undefined, undefined, 2);
  check(other.welcome && other.welcome.code === "version", "player with another game content refused");
  const nf = await hello("/room/ZZZZZZ", "X", "Witch");
  check(nf.welcome && nf.welcome.code === "notfound", "unknown room refused");
  const dup = await hello("/create?code=" + code, "X", "Witch");
  check(dup.welcome && dup.welcome.code === "exists", "create on a used code refused");

  // Chat in the lobby: everybody gets it (sender included), cleaned, and a newcomer gets the history.
  b.send({ t: "chat", text: "  salut\n\u202e \u0007les amis 🌋 " });
  const chatA = await a.wait(m => m.t === "chat"), chatB = await b.wait(m => m.t === "chat");
  check(chatA && chatB && chatA.text === "salut les amis 🌋" && chatA.from === b.welcome.you && chatA.name === bob.name, "lobby chat relayed and cleaned (" + (chatA && chatA.text) + ")");
  a.send({ t: "chat", text: "   " });
  a.send({ t: "chat", text: { x: 1 } });
  a.send({ t: "chat", text: "🌋".repeat(500) });
  const long = await b.wait(m => m.t === "chat" && m.from === a.welcome.you);
  check(long && [...long.text].length === 200 && long.id === chatA.id + 1, "empty chat ignored, long chat cut to 200 characters");
  for (let i = 0; i < 8; i++) b.send({ t: "chat", text: "spam " + i });
  await b.wait(m => m.t === "error" && m.code === "chat_fast");
  await sleep(200);
  check(a.msgs.filter(m => m.t === "chat" && m.from === b.welcome.you).length === 5 && b.msgs.some(m => m.code === "chat_fast") && !a.msgs.some(m => m.code === "chat_fast"), "chat limited to 5 messages per 5 s");
  const visitor = await hello("/room/" + code, "Visitor", "Jester");
  const hist = await visitor.wait(m => m.t === "chatlog");
  check(hist && hist.items.length === 6 && hist.items[0].text === chatA.text, "chat history sent to a newcomer");
  visitor.send({ t: "leave" });
  await sleep(200);

  b.send({ t: "start" });
  await sleep(200);
  check(!a.msgs.some(m => m.t === "start"), "only the host can start");
  a.send({ t: "setmode", mode: 1 });
  a.send({ t: "start" });
  const st = await b.wait(m => m.t === "start");
  check(st && st.mode === 1 && st.order.length === 2 && Number.isInteger(st.seed), "game started (mode, order, seed)");
  const late = await hello("/room/" + code, "Late", "Witch");
  check(late.welcome && late.welcome.code === "started", "new player refused after start");

  for (let i = 0; i < 5; i++) a.send({ t: "act", d: { k: "x", i } });
  b.send({ t: "act", d: { k: "y" } });
  await sleep(400);
  const seqA = a.msgs.filter(m => m.t === "act").map(m => m.seq + ":" + m.d.k);
  const seqB = b.msgs.filter(m => m.t === "act").map(m => m.seq + ":" + m.d.k);
  check(seqA.length === 6 && seqA.join() === seqB.join(), "every player gets the same ordered actions, sender included (" + seqA.join(" ") + ")");

  // Bob loses the connection: he is marked absent and Alice stays host.
  const bobToken = b.welcome.token;
  b.ws.close();
  const absent = await a.wait(m => m.t === "room" && m.players.some(p => p.name !== "Alice" && !p.present));
  check(!!absent, "disconnection seen by the others");
  a.send({ t: "act", d: { k: "z" } });
  await sleep(200);
  a.send({ t: "chat", text: "Bob?" });
  await sleep(200);
  // Bob comes back with his token and the last action he saw (seq 3): he gets 4..7 again.
  const b2 = await hello("/room/" + code, "Bob", "Witch", bobToken, 3);
  check(b2.welcome && b2.welcome.t === "welcome" && b2.welcome.started, "reconnection with token accepted");
  await sleep(300);
  const replay = b2.msgs.filter(m => m.t === "act").map(m => m.seq);
  check(replay.join() === "4,5,6,7", "missed actions replayed (" + replay.join() + ")");
  check(b2.last("chatlog")?.items.at(-1).text === "Bob?", "chat missed during the disconnection received, no effect on the action numbers");
  const back = await a.wait(m => m.t === "room" && m.players.every(p => p.present));
  check(!!back, "player shown as connected again");

  // Host leaves: Bob becomes host.
  a.ws.close();
  const newHost = await b2.wait(m => m.t === "room" && m.hostId === b2.welcome.you);
  check(!!newHost, "host migration when the host leaves");

  b2.send({ t: "ping", time: 42 });
  const pong = await b2.wait(m => m.t === "pong");
  check(pong && pong.time === 42, "ping / pong");
  b2.ws.close(); late.ws.close(); nf.ws.close(); dup.ws.close();
  await sleep(200);
  console.log(failures ? `${failures} test(s) FAILED` : "All relay tests passed");
  process.exit(failures ? 1 : 0);
})().catch(e => { console.error(e); process.exit(2); });
